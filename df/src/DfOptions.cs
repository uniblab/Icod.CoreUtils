using Icod.CommandFramework.CommandLine;
using Icod.CoreUtils.Shared.FileSystem.Usage;

namespace Icod.CoreUtils.Df;

/// <summary>Represents parsed <c>df</c> command-line options.</summary>
public sealed class DfOptions {
	/// <summary>Gets whether unavailable filesystems are included.</summary>
	public bool All { get; set; }
	/// <summary>Gets whether inode statistics are printed.</summary>
	public bool Inodes { get; set; }
	/// <summary>Gets whether only local filesystems are printed.</summary>
	public bool Local { get; set; }
	/// <summary>Gets whether filesystem types are printed.</summary>
	public bool PrintType { get; set; }
	/// <summary>Gets whether a total row is printed.</summary>
	public bool Total { get; set; }
	/// <summary>Gets whether POSIX portable headings are requested.</summary>
	public bool Portability { get; set; }
	/// <summary>Gets whether filesystems should be synchronized before observation.</summary>
	public bool Synchronize { get; set; }
	/// <summary>Gets whether help was requested.</summary>
	public bool ShowHelp { get; set; }
	/// <summary>Gets whether version was requested.</summary>
	public bool ShowVersion { get; set; }
	/// <summary>Gets an explicit command-line size policy.</summary>
	public UsageSizePolicy? SizePolicy { get; set; }
	/// <summary>Gets included filesystem types.</summary>
	public List<string> IncludedTypes { get; } = new();
	/// <summary>Gets excluded filesystem types.</summary>
	public List<string> ExcludedTypes { get; } = new();
	/// <summary>Gets whether the output-field form was requested.</summary>
	public bool OutputRequested { get; set; }
	/// <summary>Gets selected output fields, or an empty list for every available field.</summary>
	public List<string> OutputFields { get; } = new();
	/// <summary>Gets pathname operands.</summary>
	public List<string> Paths { get; } = new();
}

/// <summary>Represents a controlled <c>df</c> usage failure.</summary>
public sealed class DfUsageException : Exception {
	/// <summary>Initializes a usage failure.</summary>
	public DfUsageException( string message ) : base( message ) { }
}

/// <summary>Parses the GNU <c>df</c> option vocabulary used by Batch 47.</summary>
public static class DfOptionParser {
	private static readonly OptionParser Parser = new(
		[
			new OptionDefinition( "all", 'a', [ "all" ] ),
			new OptionDefinition( "block-size", 'B', [ "block-size" ], OptionValueArity.Required ),
			new OptionDefinition( "human-readable", 'h', [ "human-readable" ] ),
			new OptionDefinition( "si", 'H', [ "si" ] ),
			new OptionDefinition( "inodes", 'i', [ "inodes" ] ),
			new OptionDefinition( "kibibytes", 'k' ),
			new OptionDefinition( "local", 'l', [ "local" ] ),
			new OptionDefinition( "portability", 'P', [ "portability" ] ),
			new OptionDefinition( "print-type", 'T', [ "print-type" ] ),
			new OptionDefinition( "total", null, [ "total" ] ),
			new OptionDefinition( "type", 't', [ "type" ], OptionValueArity.Required ),
			new OptionDefinition( "exclude-type", 'x', [ "exclude-type" ], OptionValueArity.Required ),
			new OptionDefinition( "output", null, [ "output" ], OptionValueArity.Optional ),
			new OptionDefinition( "sync", null, [ "sync" ] ),
			new OptionDefinition( "no-sync", null, [ "no-sync" ] ),
			new OptionDefinition( "compatibility", 'v' ),
			new OptionDefinition( "help", null, [ "help" ] ),
			new OptionDefinition( "version", null, [ "version" ] )
		],
		new OptionParserSettings { Ordering = OptionOrdering.Permute }
	);

	/// <summary>Parses one invocation.</summary>
	public static DfOptions Parse( IReadOnlyList<string> arguments ) {
		ArgumentNullException.ThrowIfNull( arguments );
		var options = new DfOptions();
		var parsed = Parser.Parse( arguments );
		if ( !parsed.IsSuccess ) {
			var diagnostic = OptionDiagnosticFormatter.Format( "df", parsed.Errors[ 0 ] );
			throw new DfUsageException( diagnostic[ "df: ".Length.. ] );
		}
		foreach ( var option in parsed.Options ) {
			ApplyOption( options, option );
		}
		options.Paths.AddRange( parsed.Operands );
		if ( options.OutputRequested && options.Inodes ) throw new DfUsageException( "options -i and --output are mutually exclusive" );
		if ( options.OutputRequested && options.Portability ) throw new DfUsageException( "options -P and --output are mutually exclusive" );
		if ( options.OutputRequested && options.PrintType ) throw new DfUsageException( "options -T and --output are mutually exclusive" );
		return options;
	}

	private static void ApplyOption( DfOptions options, OptionOccurrence option ) {
		var name = option.Definition.Key;
		var value = option.Value;
		switch ( name ) {
			case "all": options.All = true; return;
			case "block-size": options.SizePolicy = Blocks( value! ); return;
			case "human-readable": options.SizePolicy = new UsageSizePolicy( UsageSizeStyle.HumanReadable, 1 ); return;
			case "si": options.SizePolicy = new UsageSizePolicy( UsageSizeStyle.Si, 1 ); return;
			case "inodes": options.Inodes = true; return;
			case "local": options.Local = true; return;
			case "portability": options.Portability = true; return;
			case "print-type": options.PrintType = true; return;
			case "total": options.Total = true; return;
			case "type": options.IncludedTypes.Add( value! ); return;
			case "exclude-type": options.ExcludedTypes.Add( value! ); return;
			case "output":
				options.OutputRequested = true;
				if ( value is not null ) {
					foreach ( var rawField in value.Split( ',' ) ) {
						options.OutputFields.Add( ValidateField( rawField.Trim() ) );
					}
				}
				return;
			case "sync": options.Synchronize = true; return;
			case "no-sync": options.Synchronize = false; return;
			case "help": options.ShowHelp = true; return;
			case "version": options.ShowVersion = true; return;
			case "kibibytes": options.SizePolicy = Blocks( 1024 ); return;
			case "compatibility": return;
		}
	}

	private static UsageSizePolicy Blocks( string value ) => Blocks( UsageSizePolicy.ParseBlockSize( value ) );
	private static UsageSizePolicy Blocks( ulong value ) => new( UsageSizeStyle.Blocks, value );
	private static string ValidateField( string field ) => field switch {
		"source" or "fstype" or "itotal" or "iused" or "iavail" or "ipcent" or
		"size" or "used" or "avail" or "pcent" or "file" or "target" => field,
		_ => throw new DfUsageException( $"unknown output field: '{field}'" )
	};
}
