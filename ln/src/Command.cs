// Original behavior/reference: GNU Coreutils 9.11 ln.c
// Ported to .NET by Timothy J. Bruce <uniblab@hotmail.com>

namespace Icod.CoreUtils.Ln;

using Icod.CommandFramework.CommandLine;
using Icod.CommandFramework.Diagnostics;
using Icod.CommandFramework.FileSystem.Mutation;
using Icod.CommandFramework.FileSystem.TransactionalReplacement;
using Icod.CommandFramework.FileSystem.Traversal;

/// <summary>Implements GNU <c>ln</c> over the shared single-path mutation provider.</summary>
public static class Command {
	private sealed record Options(
		bool Symbolic,
		bool Force,
		bool Interactive,
		bool Verbose,
		bool Relative,
		bool NoDereference,
		bool Physical,
		TransactionalReplacementBackupPolicy Backup,
		string? TargetDirectory,
		bool NoTargetDirectory
	);

	/// <summary>Runs <c>ln</c> synchronously against optional caller-owned streams.</summary>
	public static int Run(
		string[] args,
		TextReader? stdin = null,
		TextWriter? stdout = null,
		TextWriter? stderr = null
	) {
		var context = new CommandContext(
			"ln",
			stdin ?? Console.In,
			stdout ?? Console.Out,
			stderr ?? Console.Error
		);
		return RunAsync( args, context ).AsTask().GetAwaiter().GetResult();
	}

	/// <summary>Runs <c>ln</c> asynchronously with the system mutation provider.</summary>
	public static ValueTask<int> RunAsync( string[] args, CommandContext? context = null ) {
		return RunAsync(
			args,
			context ?? CommandContext.CreateConsole( "ln" ),
			SystemFileSystemMutationProvider.Instance
		);
	}

	/// <summary>Runs <c>ln</c> asynchronously with an injected mutation provider.</summary>
	public static async ValueTask<int> RunAsync(
		string[] args,
		CommandContext context,
		IFileSystemMutationProvider mutationProvider
	) {
		ArgumentNullException.ThrowIfNull( context );
		ArgumentNullException.ThrowIfNull( mutationProvider );
		args ??= Array.Empty<string>();
		try {
			var parsing = Parse( args );
			if ( parsing.Help ) {
				await WriteUsageAsync(
					context.StandardOutput,
					context.CancellationToken
				).ConfigureAwait( false );
				return 0;
			}
			if ( parsing.Version ) {
				await context.StandardOutput.WriteLineAsync(
					"ln (Icod.CoreUtils) 0.1"
				).ConfigureAwait( false );
				return 0;
			}
			if ( parsing.Error is not null ) {
				await context.StandardError.WriteLineAsync(
					string.Concat( "ln: ", parsing.Error )
				).ConfigureAwait( false );
				await context.StandardError.WriteLineAsync(
					"Try 'ln --help' for more information."
				).ConfigureAwait( false );
				return 1;
			}

			var operands = parsing.Operands;
			if ( operands.Count == 0 ) {
				return await OperandFailureAsync(
					context,
					"missing file operand"
				).ConfigureAwait( false );
			}
			if ( parsing.Options.TargetDirectory is null && operands.Count == 1 ) {
				return await OperandFailureAsync(
					context,
					string.Concat(
						"missing destination file operand after ",
						Quote( operands[ 0 ] )
					)
				).ConfigureAwait( false );
			}

			var targetDirectory = parsing.Options.TargetDirectory;
			IReadOnlyList<string> sources;
			string destination;
			if ( targetDirectory is not null ) {
				sources = operands;
				destination = targetDirectory;
			} else {
				sources = operands.Take( operands.Count - 1 ).ToArray();
				destination = operands[ ^1 ];
			}

			var destinationIsDirectory = !parsing.Options.NoTargetDirectory
				&& IsDirectoryTarget(
					destination,
					parsing.Options.NoDereference
				);
			if ( sources.Count > 1 && !destinationIsDirectory ) {
				await context.StandardError.WriteLineAsync(
					string.Concat(
						"ln: target ",
						Quote( destination ),
						": Not a directory"
					)
				).ConfigureAwait( false );
				return 1;
			}

			if ( !parsing.Options.Symbolic ) {
				try {
					if ( targetDirectory is not null || destinationIsDirectory ) {
						sources = await Icod.CoreUtils.Shared.FileSystem.Traversal.PathnameOperandExpander.ExpandPatternsPreservingLiteralsAsync(
							sources,
							cancellationToken: context.CancellationToken
						).ConfigureAwait( false );
					} else {
						sources = new[] {
							await Icod.CoreUtils.Shared.FileSystem.Traversal.PathnameOperandExpander.ExpandSingularAsync(
								sources[ 0 ],
								cancellationToken: context.CancellationToken
							).ConfigureAwait( false )
						};
					}
				} catch ( Exception exception ) when (
					exception is IOException
					or UnauthorizedAccessException
					or ArgumentException
					or NotSupportedException
				) {
					await context.Diagnostics.ErrorAsync(
						exception.Message,
						context.CancellationToken
					).ConfigureAwait( false );
					return 1;
				}
			}
			if ( sources.Count > 1 && !destinationIsDirectory ) {
				await context.StandardError.WriteLineAsync(
					string.Concat(
						"ln: target ",
						Quote( destination ),
						": Not a directory"
					)
				).ConfigureAwait( false );
				return 1;
			}

			var status = 0;
			foreach ( var source in sources ) {
				var linkPath = ( destinationIsDirectory )
					? System.IO.Path.Combine( destination, Basename( source ) )
					: destination
				;
				if ( !await CreateOneAsync(
					source,
					linkPath,
					parsing.Options,
					context,
					mutationProvider
				).ConfigureAwait( false ) ) {
					status = 1;
				}
			}
			return status;
		} catch ( OperationCanceledException ) when ( context.CancellationToken.IsCancellationRequested ) {
			return CommandExitCodes.Canceled;
		}
	}

	private static async ValueTask<bool> CreateOneAsync(
		string source,
		string linkPath,
		Options options,
		CommandContext context,
		IFileSystemMutationProvider mutationProvider
	) {
		if ( DestinationExists( linkPath ) ) {
			if ( options.Interactive ) {
				await context.StandardError.WriteAsync(
					string.Concat( "ln: replace ", Quote( linkPath ), "? " )
				).ConfigureAwait( false );
				var answer = await context.StandardInput.ReadLineAsync().ConfigureAwait( false );
				if ( string.IsNullOrEmpty( answer ) || char.ToLowerInvariant( answer[ 0 ] ) != 'y' ) {
					return true;
				}
			} else if ( !options.Force && options.Backup.Mode == TransactionalReplacementBackupMode.None ) {
				await FailureAsync( context, linkPath, "File exists" ).ConfigureAwait( false );
				return false;
			}

			if ( options.Backup.Mode != TransactionalReplacementBackupMode.None ) {
				try {
					var backup = await new TransactionalBackupNameGenerator().GenerateAsync(
						linkPath,
						options.Backup,
						static ( path, token ) => {
							token.ThrowIfCancellationRequested();
							return ValueTask.FromResult( DestinationExists( path ) );
						},
						SystemTransactionalReplacementFileSystem.Instance.AnyNumberedBackupExistsAsync,
						context.CancellationToken
					).ConfigureAwait( false );
					MovePhysical( linkPath, backup ?? throw new IOException( "cannot select a backup name" ) );
				} catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException or ArgumentException ) {
					await FailureAsync( context, linkPath, ex.Message ).ConfigureAwait( false );
					return false;
				}
			} else {
				var removal = await mutationProvider.RemoveFileAsync(
					linkPath,
					cancellationToken: context.CancellationToken
				).ConfigureAwait( false );
				if ( !removal.Succeeded ) {
					await FailureAsync(
						context,
						linkPath,
						removal.Message ?? "cannot remove destination"
					).ConfigureAwait( false );
					return false;
				}
			}
		}

		FileSystemMutationResult result;
		if ( options.Symbolic ) {
			var targetText = ( options.Relative )
				? MakeRelativeTarget( source, linkPath )
				: source
			;
			result = await mutationProvider.CreateSymbolicLinkAsync(
				linkPath,
				targetText,
				TargetIsDirectory( source ),
				FileSystemMutationPrecondition.DestinationMustNotExist(),
				context.CancellationToken
			).ConfigureAwait( false );
		} else {
			var dereference = ( options.Physical )
				? PathDereferenceMode.NoFollow
				: PathDereferenceMode.FollowEligiblePathIndirection
			;
			result = await mutationProvider.CreateHardLinkAsync(
				linkPath,
				source,
				dereference,
				FileSystemMutationPrecondition.DestinationMustNotExist(),
				cancellationToken: context.CancellationToken
			).ConfigureAwait( false );
		}

		if ( !result.Succeeded ) {
			await FailureAsync(
				context,
				linkPath,
				Describe( result )
			).ConfigureAwait( false );
			return false;
		}
		if ( options.Verbose ) {
			await context.StandardOutput.WriteLineAsync(
				string.Concat(
					Quote( linkPath ),
					" -> ",
					Quote(
						( options.Symbolic && options.Relative )
							? MakeRelativeTarget( source, linkPath )
							: source
					)
				)
			).ConfigureAwait( false );
		}
		return true;
	}

	private static readonly OptionParser Parser = new(
		[
			new OptionDefinition( "symbolic", 's', [ "symbolic" ] ),
			new OptionDefinition( "force", 'f', [ "force" ] ),
			new OptionDefinition( "interactive", 'i', [ "interactive" ] ),
			new OptionDefinition( "verbose", 'v', [ "verbose" ] ),
			new OptionDefinition( "relative", 'r', [ "relative" ] ),
			new OptionDefinition( "no-dereference", 'n', [ "no-dereference" ] ),
			new OptionDefinition( "logical", 'L', [ "logical" ] ),
			new OptionDefinition( "physical", 'P', [ "physical" ] ),
			new OptionDefinition( "backup-short", 'b' ),
			new OptionDefinition( "backup", null, [ "backup" ], OptionValueArity.Optional ),
			new OptionDefinition( "suffix", 'S', [ "suffix" ], OptionValueArity.Required ),
			new OptionDefinition( "target-directory", 't', [ "target-directory" ], OptionValueArity.Required ),
			new OptionDefinition( "no-target-directory", 'T', [ "no-target-directory" ] ),
			new OptionDefinition( "help", null, [ "help" ] ),
			new OptionDefinition( "version", null, [ "version" ] )
		],
		new OptionParserSettings { Ordering = OptionOrdering.Permute }
	);

	private static (Options Options, IReadOnlyList<string> Operands, string? Error, bool Help, bool Version) Parse(
		string[] args
	) {
		var parsed = Parser.Parse( args );
		var operands = parsed.Operands;
		if ( !parsed.IsSuccess ) {
			var message = OptionDiagnosticFormatter.Format( "ln", parsed.Errors[ 0 ] );
			return ( default!, operands, message[ "ln: ".Length.. ], false, false );
		}
		if ( parsed.HasOption( "help" ) || parsed.HasOption( "version" ) ) {
			return ( default!, operands, null, parsed.HasOption( "help" ), parsed.HasOption( "version" ) );
		}
		var symbolic = parsed.HasOption( "symbolic" );
		var relative = parsed.HasOption( "relative" );
		if ( relative && !symbolic ) {
			return ( default!, operands, "--relative can only be used with --symbolic", false, false );
		}
		var targetDirectory = parsed.GetLastValue( "target-directory" );
		var noTargetDirectory = parsed.HasOption( "no-target-directory" );
		if ( targetDirectory is not null && noTargetDirectory ) {
			return ( default!, operands, "cannot combine --target-directory and --no-target-directory", false, false );
		}

		var backup = TransactionalReplacementBackupPolicy.None;
		if ( parsed.HasOption( "backup" ) || parsed.HasOption( "backup-short" ) ) {
			var control = parsed.GetLastValue( "backup" );
			var mode = control switch {
				"none" or "off" => TransactionalReplacementBackupMode.None,
				"simple" or "never" => TransactionalReplacementBackupMode.Simple,
				"numbered" or "t" => TransactionalReplacementBackupMode.Numbered,
				null or "" or "existing" or "nil" => TransactionalReplacementBackupMode.Existing,
				_ => (TransactionalReplacementBackupMode?)null
			};
			if ( mode is null ) {
				return ( default!, operands, $"invalid argument '{control}' for '--backup'", false, false );
			}
			if ( mode != TransactionalReplacementBackupMode.None ) {
				backup = new TransactionalReplacementBackupPolicy {
					Mode = mode.Value,
					SimpleSuffix = parsed.GetLastValue( "suffix" ) ?? "~",
					Retention = TransactionalReplacementBackupRetention.RetainAfterSuccess
				};
			}
		}

		var overwrite = parsed.Options.LastOrDefault( static option => option.Definition.Key is "force" or "interactive" );
		var dereference = parsed.Options.LastOrDefault( static option => option.Definition.Key is "physical" or "logical" );
		var options = new Options(
			symbolic,
			overwrite?.Definition.Key == "force",
			overwrite?.Definition.Key == "interactive",
			parsed.HasOption( "verbose" ),
			relative,
			parsed.HasOption( "no-dereference" ),
			dereference?.Definition.Key == "physical",
			backup,
			targetDirectory,
			noTargetDirectory
		);
		return ( options, operands, null, false, false );
	}

	/// <summary>Writes command usage.</summary>
	public static async ValueTask WriteUsageAsync(
		TextWriter output,
		CancellationToken cancellationToken = default
	) {
		foreach ( var line in new[] {
			"Usage: ln [OPTION]... [-T] TARGET LINK_NAME",
			"  or:  ln [OPTION]... TARGET",
			"  or:  ln [OPTION]... TARGET... DIRECTORY",
			"  or:  ln [OPTION]... -t DIRECTORY TARGET...",
			"Create links between files.",
			string.Empty,
			"  -b, --backup[=CONTROL]      make a backup of each existing destination file",
			"  -f, --force                 remove existing destination files",
			"  -i, --interactive           prompt whether to remove destinations",
			"  -L, --logical               dereference TARGETs that are symbolic links",
			"  -n, --no-dereference        treat a destination symlink to a directory as a file",
			"  -P, --physical              make hard links directly to symbolic links",
			"  -r, --relative              create symbolic links relative to link location",
			"  -s, --symbolic              make symbolic links instead of hard links",
			"  -S, --suffix=SUFFIX         override the usual backup suffix",
			"  -t, --target-directory=DIR  specify the DIRECTORY in which to create links",
			"  -T, --no-target-directory   treat LINK_NAME as a normal file",
			"  -v, --verbose               print name of each linked file",
			"      --help                  display this help and exit",
			"      --version               output version information and exit"
		} ) {
			cancellationToken.ThrowIfCancellationRequested();
			await output.WriteLineAsync( line ).ConfigureAwait( false );
		}
	}

	private static bool DestinationExists( string path ) {
		try {
			_ = File.GetAttributes( path );
			return true;
		} catch ( FileNotFoundException ) {
			return false;
		} catch ( DirectoryNotFoundException ) {
			return false;
		}
	}

	private static bool IsDirectoryTarget( string path, bool noDereference ) {
		try {
			var info = new DirectoryInfo( path );
			return info.Exists && !( noDereference && info.LinkTarget is not null );
		} catch {
			return false;
		}
	}

	private static bool TargetIsDirectory( string path ) {
		try {
			return File.GetAttributes( path ).HasFlag( FileAttributes.Directory );
		} catch {
			return false;
		}
	}

	private static string Basename( string path ) => System.IO.Path.GetFileName(
		path.TrimEnd(
			System.IO.Path.DirectorySeparatorChar,
			System.IO.Path.AltDirectorySeparatorChar
		)
	);

	private static string MakeRelativeTarget( string source, string linkPath ) {
		var sourceFull = System.IO.Path.GetFullPath( source );
		var parent = System.IO.Path.GetDirectoryName(
			System.IO.Path.GetFullPath( linkPath )
		) ?? Directory.GetCurrentDirectory();
		return System.IO.Path.GetRelativePath( parent, sourceFull );
	}

	private static void MovePhysical( string source, string destination ) {
		if ( DestinationExists( destination ) ) {
			throw new IOException( "backup file already exists" );
		}

		var attributes = File.GetAttributes( source );
		if ( attributes.HasFlag( FileAttributes.Directory ) ) {
			Directory.Move( source, destination );
		} else {
			File.Move( source, destination );
		}
	}

	private static string Describe( FileSystemMutationResult result ) => result.ErrorCode switch {
		FileSystemMutationErrorCode.AlreadyExists => "File exists",
		FileSystemMutationErrorCode.NotFound or FileSystemMutationErrorCode.ParentNotFound => "No such file or directory",
		FileSystemMutationErrorCode.CrossDevice => "Invalid cross-device link",
		FileSystemMutationErrorCode.WrongObjectKind => "hard link not allowed for directory",
		FileSystemMutationErrorCode.AccessDenied => "Permission denied",
		FileSystemMutationErrorCode.PrivilegeRequired => "Operation not permitted",
		_ => result.Message ?? "Input/output error"
	};

	private static async ValueTask FailureAsync(
		CommandContext context,
		string path,
		string reason
	) {
		await context.StandardError.WriteLineAsync(
			string.Concat(
				"ln: failed to create link ",
				Quote( path ),
				": ",
				reason
			)
		).ConfigureAwait( false );
	}

	private static async ValueTask<int> OperandFailureAsync(
		CommandContext context,
		string message
	) {
		await context.StandardError.WriteLineAsync(
			string.Concat( "ln: ", message )
		).ConfigureAwait( false );
		await context.StandardError.WriteLineAsync(
			"Try 'ln --help' for more information."
		).ConfigureAwait( false );
		return 1;
	}

	private static string Quote( string value ) => string.Concat(
		"'",
		value.Replace( "'", "'\\''", StringComparison.Ordinal ),
		"'"
	);
}
