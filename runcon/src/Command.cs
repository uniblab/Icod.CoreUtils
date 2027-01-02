// Original behavior/reference: GNU coreutils
// Ported to .NET by Timothy J. Bruce <uniblab@hotmail.com>

namespace Icod.CoreUtils.RunCon;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Icod.CommandFramework.CommandLine;
using Icod.CoreUtils.Shared;
using Icod.CommandFramework.Platform;

/// <summary>Runs a command under a selected or computed SELinux process context.</summary>
public static class Command {
	private const int InternalFailure = 125;

	private sealed class Options {
		public bool Compute { get; set; }
		public string? User { get; set; }
		public string? Role { get; set; }
		public string? Type { get; set; }
		public string? Range { get; set; }
		public bool UserSpecified => User is not null;
		public bool RoleSpecified => Role is not null;
		public bool TypeSpecified => Type is not null;
		public bool RangeSpecified => Range is not null;
		public bool ShowHelp { get; set; }
		public bool ShowVersion { get; set; }
		public List<string> Operands { get; } = new();
		public bool HasComponents => UserSpecified || RoleSpecified || TypeSpecified || RangeSpecified;
	}

	/// <summary>Runs <c>runcon</c> synchronously.</summary>
	public static int Run(
		string[] args,
		TextReader? stdin = null,
		TextWriter? stdout = null,
		TextWriter? stderr = null,
		ISelinuxPlatform? platform = null,
		CancellationToken cancellationToken = default
	) {
		return RunAsync(
			args,
			stdin,
			stdout,
			stderr,
			platform,
			cancellationToken
		).GetAwaiter().GetResult();
	}

	/// <summary>Runs <c>runcon</c> through an injectable SELinux/process provider.</summary>
	public static ValueTask<int> RunAsync(
		string[] args,
		TextReader? stdin = null,
		TextWriter? stdout = null,
		TextWriter? stderr = null,
		ISelinuxPlatform? platform = null,
		CancellationToken cancellationToken = default
	) {
		_ = stdin;
		stdout ??= Console.Out;
		stderr ??= Console.Error;

		if ( !TryParse( args, stderr, out var options ) ) {
			return ValueTask.FromResult( InternalFailure );
		}
		if ( options.ShowHelp ) {
			PrintHelp(
				stdout
			);
			return ValueTask.FromResult( 0 );
		}
		if ( options.ShowVersion ) {
			stdout.WriteLine( "runcon (Icod.CoreUtils) 9.11" );
			return ValueTask.FromResult( 0 );
		}
		if ( cancellationToken.IsCancellationRequested ) {
			stderr.WriteLine( "runcon: operation canceled" );
			return ValueTask.FromResult( InternalFailure );
		}

		// GNU runcon diagnoses a bare CONTEXT operand as "no command specified"
		// before consulting SELinux. Preserve that CLI error ordering on unsupported hosts.
		if ( options.Operands.Count == 1 && !options.Compute && !options.HasComponents ) {
			return ValueTask.FromResult(
				ReportError( stderr, "no command specified" )
			);
		}

		platform ??= new NativeSelinuxPlatform();
		if ( !EnsureSelinux( platform, stderr ) ) {
			return ValueTask.FromResult( InternalFailure );
		}

		if ( options.Operands.Count == 0 ) {
			if ( !platform.TryGetCurrentContext( out var current, out var currentError ) ) {
				stderr.WriteLine( $"runcon: failed to get current context: {platform.DescribeError( currentError )}" );
				return ValueTask.FromResult( InternalFailure );
			}
			stdout.WriteLine( current );
			return ValueTask.FromResult( 0 );
		}

		return ValueTask.FromResult( Execute( options, platform, stderr, cancellationToken ) );
	}

	private static int Execute(
		Options options,
		ISelinuxPlatform platform,
		TextWriter stderr,
		CancellationToken cancellationToken
	) {
		string context;
		IReadOnlyList<string> command;

		if ( !options.Compute && !options.HasComponents ) {
			if ( options.Operands.Count < 2 ) {
				return ReportError( stderr, "no command specified" );
			}
			context = options.Operands[ 0 ];
			command = options.Operands.GetRange( 1, options.Operands.Count - 1 );
		} else {
			if ( options.Operands.Count < 1 ) {
				return ReportError( stderr, "missing command operand" );
			}
			command = options.Operands;
			if ( !platform.TryGetCurrentContext( out context, out var currentError ) ) {
				stderr.WriteLine( $"runcon: failed to get current context: {platform.DescribeError( currentError )}" );
				return InternalFailure;
			}

			if ( options.Compute ) {
				if ( !platform.TryGetFileContext( command[ 0 ], true, out var executableContext, out var fileError ) ) {
					stderr.WriteLine( $"runcon: failed to get security context of '{command[ 0 ]}': {platform.DescribeError( fileError )}" );
					return InternalFailure;
				}
				if ( !platform.TryComputeProcessContext( context, executableContext, out var computed, out var computeError ) ) {
					stderr.WriteLine( $"runcon: failed to compute a new context: {platform.DescribeError( computeError )}" );
					return InternalFailure;
				}
				context = computed;
			}

			if ( options.HasComponents ) {
				if ( !SelinuxContext.TryParse( context, out var parsed ) || parsed is null ) {
					stderr.WriteLine( "runcon: failed to parse base security context" );
					return InternalFailure;
				}
				context = new SelinuxContext(
					( options.UserSpecified )
						? options.User!
						: parsed.User,
					( options.RoleSpecified )
						? options.Role!
						: parsed.Role,
					( options.TypeSpecified )
						? options.Type!
						: parsed.Type,
					( options.RangeSpecified )
						? options.Range
						: parsed.Range
				).ToString();
			}
		}

		if ( !platform.TryValidateContext( context, out var validationError ) ) {
			stderr.WriteLine( $"runcon: invalid context '{context}': {platform.DescribeError( validationError )}" );
			return InternalFailure;
		}

		if ( cancellationToken.IsCancellationRequested ) {
			stderr.WriteLine( "runcon: operation canceled" );
			return InternalFailure;
		}

		var execution = platform.ExecuteWithContext(
			context,
			command,
			searchPath: !options.Compute
		);
		if ( execution.Diagnostic is not null ) {
			stderr.WriteLine( $"runcon: {execution.Diagnostic}" );
		}
		return execution.ExitCode;
	}

	private static readonly OptionParser Parser = new(
		[
			new OptionDefinition( "compute", 'c', [ "compute" ] ),
			new OptionDefinition( "user", 'u', [ "user" ], OptionValueArity.Required, allowMultiple: false ),
			new OptionDefinition( "role", 'r', [ "role" ], OptionValueArity.Required, allowMultiple: false ),
			new OptionDefinition( "type", 't', [ "type" ], OptionValueArity.Required, allowMultiple: false ),
			new OptionDefinition( "range", 'l', [ "range" ], OptionValueArity.Required, allowMultiple: false ),
			new OptionDefinition( "help", null, [ "help" ] ),
			new OptionDefinition( "version", null, [ "version" ] )
		],
		new OptionParserSettings { Ordering = OptionOrdering.RequireOrder, AllowLongOptionAbbreviations = true }
	);

	private static bool TryParse(
		string[] args,
		TextWriter stderr,
		out Options options
	) {
		var parsed = Parser.Parse( args );
		var info = SharedUtils.GetInformationalOption( parsed );
		options = new Options {
			ShowHelp = info == "help",
			ShowVersion = info == "version",
			Compute = parsed.HasOption( "compute" ),
			User = parsed.GetLastValue( "user" ),
			Role = parsed.GetLastValue( "role" ),
			Type = parsed.GetLastValue( "type" ),
			Range = parsed.GetLastValue( "range" )
		};
		if ( info is not null ) {
			return true;
		}
		if ( !parsed.IsSuccess ) {
			var error = parsed.Errors[ 0 ];
			if ( error.Kind == OptionParseErrorKind.DuplicateOption ) {
				var duplicate = parsed.Options.First( item => item.ArgumentIndex == error.ArgumentIndex && item.Spelling == error.OptionName );
				var component = duplicate.Definition.Key;
				return Error( stderr, duplicate.Spelling.StartsWith( "--", StringComparison.Ordinal )
					? $"option '--{component}' specified more than once"
					: $"multiple {component}s specified" );
			}
			return Error( stderr, SharedUtils.FormatOptionErrorDetail( "runcon", error ) );
		}
		options.Operands.AddRange( parsed.Operands );
		return true;
	}

	private static bool EnsureSelinux( ISelinuxPlatform platform, TextWriter stderr ) {
		if ( !platform.IsSupported ) {
			stderr.WriteLine( $"runcon: {platform.UnsupportedReason}" );
			return false;
		}
		if ( platform.IsEnabled( out _ ) ) {
			return true;
		}
		stderr.WriteLine( "runcon: runcon may be used only on a SELinux kernel" );
		return false;
	}

	private static bool Error( TextWriter stderr, string message ) {
		stderr.WriteLine( $"runcon: {message}" );
		stderr.WriteLine( "Try 'runcon --help' for more information." );
		return false;
	}

	private static int ReportError( TextWriter stderr, string message ) {
		_ = Error( stderr, message );
		return InternalFailure;
	}

	private static void PrintHelp( TextWriter stdout ) {
		stdout.WriteLine( "Usage: runcon [CONTEXT COMMAND [ARG]...]" );
		stdout.WriteLine( "  or:  runcon [-c] [-u USER] [-r ROLE] [-t TYPE] [-l RANGE] COMMAND [ARG]..." );
		stdout.WriteLine( "Run a program in a different SELinux security context." );
		stdout.WriteLine( "With neither CONTEXT nor COMMAND, print the current security context." );
		stdout.WriteLine();
		stdout.WriteLine( "  -c, --compute          compute process transition context before modifying" );
		stdout.WriteLine( "  -u, --user=USER        set user USER in the target security context" );
		stdout.WriteLine( "  -r, --role=ROLE        set role ROLE in the target security context" );
		stdout.WriteLine( "  -t, --type=TYPE        set type TYPE in the target security context" );
		stdout.WriteLine( "  -l, --range=RANGE      set range RANGE in the target security context" );
		stdout.WriteLine( "      --help             display this help and exit" );
		stdout.WriteLine( "      --version          output version information and exit" );
	}
}
