namespace Icod.CoreUtils.Env;

using Icod.CommandFramework.CommandLine;
using Icod.CoreUtils.Shared;
using Icod.Processes;

/// <summary>
/// Represents parsed GNU <c>env</c> command-line options.
/// </summary>
public sealed class EnvOptions {
	/// <summary>Gets the native argument zero override.</summary>
	public string? ArgumentZero { get; internal set; }

	/// <summary>Gets whether processing diagnostics are written to standard error.</summary>
	public bool Debug { get; internal set; }

	/// <summary>Gets whether the inherited environment is discarded.</summary>
	public bool IgnoreEnvironment { get; internal set; }

	/// <summary>Gets whether signal handling should be listed before invocation.</summary>
	public bool ListSignalHandling { get; internal set; }

	/// <summary>Gets whether environment output is NUL terminated.</summary>
	public bool NullOutput { get; internal set; }

	/// <summary>Gets the remaining NAME=VALUE and COMMAND operands.</summary>
	public IReadOnlyList<string> Operands => this._operands;

	/// <summary>Gets the launch-time signal changes.</summary>
	public ProcessLaunchSignalPolicy SignalPolicy { get; } = new();

	/// <summary>Gets environment-variable names requested for removal.</summary>
	public IReadOnlyList<string> UnsetNames => this._unsetNames;

	/// <summary>Gets the requested child working directory.</summary>
	public string? WorkingDirectory { get; internal set; }

	/// <summary>Gets whether help was requested.</summary>
	public bool ShowHelp { get; internal set; }

	/// <summary>Gets whether version information was requested.</summary>
	public bool ShowVersion { get; internal set; }

	private static readonly OptionParser Parser = new(
		[
			new OptionDefinition( "argv0", 'a', [ "argv0" ], OptionValueArity.Required ),
			new OptionDefinition( "ignore-environment", 'i', [ "ignore-environment" ] ),
			new OptionDefinition( "null", '0', [ "null" ] ),
			new OptionDefinition( "unset", 'u', [ "unset" ], OptionValueArity.Required ),
			new OptionDefinition( "chdir", 'C', [ "chdir" ], OptionValueArity.Required ),
			new OptionDefinition( "default-signal", null, [ "default-signal" ], OptionValueArity.Optional ),
			new OptionDefinition( "ignore-signal", null, [ "ignore-signal" ], OptionValueArity.Optional ),
			new OptionDefinition( "block-signal", null, [ "block-signal" ], OptionValueArity.Optional ),
			new OptionDefinition( "list-signal-handling", null, [ "list-signal-handling" ] ),
			new OptionDefinition( "debug", 'v', [ "debug" ] ),
			new OptionDefinition( "split-string", 'S', [ "split-string" ], OptionValueArity.Required ),
			new OptionDefinition( "help", null, [ "help" ] ),
			new OptionDefinition( "version", null, [ "version" ] )
		],
		new OptionParserSettings { Ordering = OptionOrdering.RequireOrder, AllowLongOptionAbbreviations = true }
	);

	private readonly List<string> _operands = [];
	private readonly List<string> _unsetNames = [];

	/// <summary>Parses GNU <c>env</c> options, including recursive <c>-S</c> expansion.</summary>
	public static EnvOptions Parse(
		IEnumerable<string> arguments,
		ProcessEnvironment originalEnvironment,
		IProcessSignalProvider signalProvider
	) {
		ArgumentNullException.ThrowIfNull( arguments );
		ArgumentNullException.ThrowIfNull( originalEnvironment );
		ArgumentNullException.ThrowIfNull( signalProvider );
		var options = new EnvOptions();
		IReadOnlyList<string> work = arguments.ToArray();
		while ( true ) {
			var parsed = Parser.Parse( work );
			var error = parsed.Errors.FirstOrDefault();
			OptionOccurrence? split = null;
			foreach ( var option in parsed.Options ) {
				if ( error is not null && option.ArgumentIndex >= error.ArgumentIndex ) {
					break;
				}
				switch ( option.Definition.Key ) {
					case "help": options.ShowHelp = true; return options;
					case "version": options.ShowVersion = true; return options;
					case "ignore-environment": options.IgnoreEnvironment = true; break;
					case "null": options.NullOutput = true; break;
					case "debug": options.Debug = true; break;
					case "list-signal-handling": options.ListSignalHandling = true; break;
					case "argv0": options.ArgumentZero = option.Value; break;
					case "chdir": options.WorkingDirectory = option.Value; break;
					case "unset": options._unsetNames.Add( option.Value! ); break;
					case "default-signal":
						ApplySignalDisposition( options.SignalPolicy, option.Value, ProcessSignalLaunchDisposition.Default, signalProvider );
						ApplySignalMask( options.SignalPolicy, option.Value, false, signalProvider );
						break;
					case "ignore-signal":
						ApplySignalDisposition( options.SignalPolicy, option.Value, ProcessSignalLaunchDisposition.Ignored, signalProvider );
						break;
					case "block-signal":
						ApplySignalMask( options.SignalPolicy, option.Value, true, signalProvider );
						break;
					case "split-string": split = option; break;
				}
				if ( split is not null ) {
					break;
				}
			}
			if ( split is not null ) {
				// The expansion may introduce the command. Reparse the untouched tail with that boundary.
				var token = split.OriginalToken;
				var attached = token.StartsWith( "--", StringComparison.Ordinal )
					? token.Contains( '=' )
					: token.IndexOf( 'S' ) < token.Length - 1;
				var tail = work.Skip( split.ArgumentIndex + ( attached ? 1 : 2 ) );
				work = EnvSplitStringParser.Parse( split.Value!, originalEnvironment ).Concat( tail ).ToArray();
				continue;
			}
			if ( error is not null ) {
				var suggestSplit = error.Kind == OptionParseErrorKind.UnknownShortOption
					&& error.OptionName.Length == 1 && char.IsAscii( error.OptionName[ 0 ] )
					&& char.IsWhiteSpace( error.OptionName[ 0 ] );
				throw new EnvUsageException( SharedUtils.FormatOptionErrorDetail( "env", error ), suggestSplit );
			}
			options._operands.AddRange( parsed.Operands );
			return options;
		}
	}

	private static void ApplySignalDisposition(
		ProcessLaunchSignalPolicy policy,
		string? value,
		ProcessSignalLaunchDisposition disposition,
		IProcessSignalProvider signalProvider
	) {
		foreach ( var signal in ParseSignals( value, signalProvider ) ) {
			policy.SetDisposition( signal, disposition, null == value );
		}
	}

	private static void ApplySignalMask(
		ProcessLaunchSignalPolicy policy,
		string? value,
		bool blocked,
		IProcessSignalProvider signalProvider
	) {
		foreach ( var signal in ParseSignals( value, signalProvider ) ) {
			policy.SetBlocked( signal, blocked );
		}
	}

	private static IEnumerable<ProcessSignal> ParseSignals(
		string? value,
		IProcessSignalProvider signalProvider
	) {
		if ( null == value ) {
			var allSignals = signalProvider.ListSignals().Where( static signal => 0 < signal.Number ).ToList();
			if ( OperatingSystem.IsLinux() ) {
				for ( var number = 34; number <= 64; number++ ) {
					if ( allSignals.Any( signal => signal.Number == number ) ) continue;
					var translated = signalProvider.TranslateSignal( number );
					if ( translated.Succeeded && null != translated.Value ) allSignals.Add( translated.Value );
				}
			}
			return allSignals;
		}
		if ( 0 == value.Length ) {
			return [];
		}
		var signals = new List<ProcessSignal>();
		foreach ( var token in value.Split( ',', StringSplitOptions.RemoveEmptyEntries ) ) {
			var parsed = signalProvider.ParseSignal( token );
			if ( !parsed.Succeeded || null == parsed.Value || 0 >= parsed.Value.Number ) {
				throw new EnvUsageException( $"'{token}': invalid signal" );
			}
			signals.Add( parsed.Value );
		}
		return signals;
	}
}

/// <summary>
/// Reports a command-line syntax error for GNU <c>env</c>.
/// </summary>
public sealed class EnvUsageException : Exception {
	/// <summary>Gets whether the GNU shebang split-string guidance should accompany this error.</summary>
	public bool SuggestSplitString { get; }

	/// <summary>Initializes a usage exception.</summary>
	public EnvUsageException(
		string message,
		bool suggestSplitString = false
	) : base( message ) {
		this.SuggestSplitString = suggestSplitString;
	}
}
