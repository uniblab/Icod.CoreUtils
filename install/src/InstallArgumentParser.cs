namespace Icod.CoreUtils.Install;

using Icod.CommandFramework.CommandLine;
using Icod.CommandFramework.FileSystem.TransactionalReplacement;
using Icod.CoreUtils.Shared;
using Icod.CoreUtils.Shared.FileSystem;

/// <summary>Parses GNU-compatible <c>install</c> command-line options.</summary>
internal static class InstallArgumentParser {
	private static readonly OptionParser Parser = new(
		[
			new OptionDefinition( "backup-short", 'b' ),
			new OptionDefinition( "backup", null, [ "backup" ], OptionValueArity.Optional ),
			new OptionDefinition( "compare", 'C', [ "compare" ] ),
			new OptionDefinition( "compat", 'c' ),
			new OptionDefinition( "directory", 'd', [ "directory" ] ),
			new OptionDefinition( "create-leading-dirs", 'D', [ "create-leading-dirs" ] ),
			new OptionDefinition( "group", 'g', [ "group" ], OptionValueArity.Required ),
			new OptionDefinition( "mode", 'm', [ "mode" ], OptionValueArity.Required ),
			new OptionDefinition( "owner", 'o', [ "owner" ], OptionValueArity.Required ),
			new OptionDefinition( "preserve-timestamps", 'p', [ "preserve-timestamps" ] ),
			new OptionDefinition( "strip", 's', [ "strip" ] ),
			new OptionDefinition( "strip-program", null, [ "strip-program" ], OptionValueArity.Required ),
			new OptionDefinition( "suffix", 'S', [ "suffix" ], OptionValueArity.Required ),
			new OptionDefinition( "target-directory", 't', [ "target-directory" ], OptionValueArity.Required ),
			new OptionDefinition( "no-target-directory", 'T', [ "no-target-directory" ] ),
			new OptionDefinition( "verbose", 'v', [ "verbose" ] ),
			new OptionDefinition( "preserve-context", null, [ "preserve-context" ] ),
			new OptionDefinition( "context-short", 'Z' ),
			new OptionDefinition( "context", null, [ "context" ], OptionValueArity.Optional ),
			new OptionDefinition( "debug", null, [ "debug" ] ),
			new OptionDefinition( "help", '?', [ "help" ] ),
			new OptionDefinition( "version", null, [ "version" ] )
		],
		new OptionParserSettings { Ordering = OptionOrdering.Permute }
	);

	/// <summary>Parses an argument vector.</summary>
	/// <param name="args">The argument vector.</param>
	/// <param name="options">The parsed options when successful.</param>
	/// <param name="error">A controlled usage diagnostic when parsing fails.</param>
	/// <returns><see langword="true"/> when parsing succeeds.</returns>
	public static bool TryParse( string[] args, out InstallOptions options, out string? error ) {
		ArgumentNullException.ThrowIfNull( args );
		options = new InstallOptions();
		error = null;
		var parsed = Parser.Parse( args );
		if ( !parsed.IsSuccess ) {
			error = SharedUtils.FormatOptionErrorDetail( "install", parsed.Errors[ 0 ] );
			return false;
		}
		options.Operands.AddRange( parsed.Operands );
		options.Compare = parsed.HasOption( "compare" );
		options.DirectoryMode = parsed.HasOption( "directory" );
		options.CreateLeadingDirectories = parsed.HasOption( "create-leading-dirs" );
		options.Group = parsed.GetLastValue( "group" );
		options.ModeWasExplicit = parsed.HasOption( "mode" );
		options.ModeText = parsed.GetLastValue( "mode" ) ?? options.ModeText;
		options.Owner = parsed.GetLastValue( "owner" );
		options.PreserveTimestamps = parsed.HasOption( "preserve-timestamps" );
		options.Strip = parsed.HasOption( "strip" );
		options.StripProgramWasExplicit = parsed.HasOption( "strip-program" );
		options.StripProgram = parsed.GetLastValue( "strip-program" ) ?? options.StripProgram;
		options.BackupSuffix = parsed.GetLastValue( "suffix" ) ?? options.BackupSuffix;
		options.TargetDirectory = parsed.GetLastValue( "target-directory" );
		options.TreatDestinationAsFile = parsed.HasOption( "no-target-directory" );
		options.PreserveContext = parsed.HasOption( "preserve-context" );
		options.ContextRequested = parsed.HasOption( "context-short" ) || parsed.HasOption( "context" );
		options.Debug = parsed.HasOption( "debug" );
		options.Verbose = options.Debug || parsed.HasOption( "verbose" );
		options.ShowHelp = parsed.HasOption( "help" );
		options.ShowVersion = parsed.HasOption( "version" );

		foreach ( var option in parsed.Options ) {
			switch ( option.Definition.Key ) {
				case "backup-short":
					options.BackupMode = TransactionalReplacementBackupMode.Existing;
					break;
				case "backup":
					var control = option.Value ?? Environment.GetEnvironmentVariable( "VERSION_CONTROL" ) ?? "existing";
					var mode = BackupControl.Parse( control, allowAbbreviation: true );
					if ( mode is null ) {
						error = option.Value is null
							? string.Concat( "invalid argument '", control, "' for $VERSION_CONTROL" )
							: string.Concat( "invalid backup type '", control, "'" );
						return false;
					}
					options.BackupMode = mode.Value;
					break;
				case "context":
					if ( option.Value is { Length: 0 } ) {
						error = "option '--context' requires a nonempty context when '=' is used";
						return false;
					}
					options.ExplicitContext = option.Value;
					break;
			}
		}
		if ( options.TargetDirectory is not null && options.TreatDestinationAsFile ) {
			error = "options --target-directory and --no-target-directory are mutually exclusive";
			return false;
		}
		if ( options.DirectoryMode && options.TargetDirectory is not null ) {
			error = "options --directory and --target-directory are mutually exclusive";
			return false;
		}
		if ( options.DirectoryMode && options.TreatDestinationAsFile ) {
			error = "options --directory and --no-target-directory are mutually exclusive";
			return false;
		}
		if ( options.DirectoryMode && options.Strip ) {
			error = "the strip option may not be used when installing a directory";
			return false;
		}
		if ( options.Compare && options.PreserveTimestamps ) {
			error = "options --compare and --preserve-timestamps are mutually exclusive";
			return false;
		}
		if ( options.Compare && options.Strip ) {
			error = "options --compare and --strip are mutually exclusive";
			return false;
		}
		if ( options.PreserveContext && options.ContextRequested ) {
			error = "options --preserve-context and --context are mutually exclusive";
			return false;
		}
		if ( string.IsNullOrWhiteSpace( options.StripProgram ) ) {
			error = "option --strip-program requires a nonempty program name";
			return false;
		}
		try {
			BackupControl.CreatePolicy( options.BackupMode, options.BackupSuffix ).Validate();
		} catch ( ArgumentException ) {
			error = "backup suffix must be one nonempty filename suffix";
			return false;
		}
		return true;
	}
}
