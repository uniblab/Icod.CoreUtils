namespace Icod.CoreUtils.Stty;

using System.Collections.ObjectModel;
using Icod.CommandFramework.CommandLine;
using Icod.CoreUtils.Shared;

/// <summary>Represents parsed <c>stty</c> command-line options and settings.</summary>
public sealed class SttyOptions {
	private readonly ReadOnlyCollection<string> settings;

	private SttyOptions(
		bool all,
		bool save,
		string? file,
		bool help,
		bool version,
		IEnumerable<string> settings
	) {
		this.All = all;
		this.Save = save;
		this.File = file;
		this.Help = help;
		this.Version = version;
		this.settings = Array.AsReadOnly( settings.ToArray() );
	}

	/// <summary>Gets whether all settings should be printed.</summary>
	public bool All { get; }

	/// <summary>Gets whether machine-readable state should be printed.</summary>
	public bool Save { get; }

	/// <summary>Gets the selected terminal device, or <see langword="null"/> for standard input.</summary>
	public string? File { get; }

	/// <summary>Gets whether help was requested.</summary>
	public bool Help { get; }

	/// <summary>Gets whether version information was requested.</summary>
	public bool Version { get; }

	/// <summary>Gets the ordered settings and report operands.</summary>
	public IReadOnlyList<string> Settings => this.settings;

	private static readonly OptionParser Parser = new(
		[
			new OptionDefinition( "all", 'a', [ "all" ] ),
			new OptionDefinition( "save", 'g', [ "save" ] ),
			new OptionDefinition( "file", 'F', [ "file" ], OptionValueArity.Required ),
			new OptionDefinition( "help", null, [ "help" ] ),
			new OptionDefinition( "version", null, [ "version" ] )
		],
		new OptionParserSettings {
			Ordering = OptionOrdering.Permute,
			TokenRewriteRules = {
				// Mark this argument as an operand. Its original spelling is recovered by index.
				new OptionTokenRewriteRule( static token =>
					token.StartsWith( '-' ) && !token.StartsWith( "--", StringComparison.Ordinal )
					&& token is not ( "-a" or "-g" or "-F" )
						? [ string.Empty ]
						: null )
			}
		}
	);

	/// <summary>Parses command-line options.</summary>
	/// <param name="args">The command-line arguments.</param>
	/// <returns>The parsed options.</returns>
	/// <exception cref="SttyUsageException">An option combination is invalid.</exception>
	public static SttyOptions Parse( IReadOnlyList<string> args ) {
		ArgumentNullException.ThrowIfNull( args );
		var parsed = Parser.Parse( args );
		if ( !parsed.IsSuccess ) {
			throw new SttyUsageException( SharedUtils.FormatOptionErrorDetail( "stty", parsed.Errors[ 0 ] ) );
		}
		var all = parsed.HasOption( "all" );
		var save = parsed.HasOption( "save" );
		var help = parsed.HasOption( "help" );
		var version = parsed.HasOption( "version" );
		string? file = null;
		foreach ( var option in parsed.GetOccurrences( "file" ) ) {
			file = RequireFile( option.Value! );
		}
		var settings = parsed.Items
			.Where( static item => item.Kind == OptionParseItemKind.Operand )
			.Select( item => args[ item.ArgumentIndex ] )
			.ToList();

		if ( all && save ) {
			throw new SttyUsageException( "the options --all and --save are mutually exclusive" );
		}
		if ( ( all || save ) && ( 0 != settings.Count ) ) {
			throw new SttyUsageException( "an output option cannot be combined with mode settings" );
		}
		return new SttyOptions( all, save, file, help, version, settings );
	}

	private static string RequireFile( string value ) {
		if ( string.IsNullOrWhiteSpace( value ) ) {
			throw new SttyUsageException( "the selected terminal device cannot be empty" );
		}
		return value;
	}
}

/// <summary>Reports invalid <c>stty</c> command-line usage.</summary>
public sealed class SttyUsageException : Exception {
	/// <summary>Initializes a usage exception.</summary>
	/// <param name="message">The diagnostic message.</param>
	public SttyUsageException( string message ) : base( message ) { }
}
