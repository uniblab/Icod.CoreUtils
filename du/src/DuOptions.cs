using Icod.CommandFramework.CommandLine;
using Icod.CommandFramework.FileSystem.Traversal;
using Icod.CoreUtils.Shared.FileSystem.Usage;

namespace Icod.CoreUtils.DU;

/// <summary>Represents parsed <c>du</c> command-line options.</summary>
public sealed class DuOptions {
	/// <summary>Gets whether nondirectory entries are printed.</summary>
	public bool All { get; set; }
	/// <summary>Gets whether logical rather than allocated size is counted.</summary>
	public bool ApparentSize { get; set; }
	/// <summary>Gets whether a grand total is printed.</summary>
	public bool Total { get; set; }
	/// <summary>Gets whether hard-link names are counted independently.</summary>
	public bool CountLinks { get; set; }
	/// <summary>Gets whether inode counts replace byte counts.</summary>
	public bool Inodes { get; set; }
	/// <summary>Gets whether descendant directory totals are separate.</summary>
	public bool SeparateDirectories { get; set; }
	/// <summary>Gets whether traversal stays on the root filesystem.</summary>
	public bool OneFileSystem { get; set; }
	/// <summary>Gets whether only root totals are printed.</summary>
	public bool Summarize { get; set; }
	/// <summary>Gets whether output records are NUL terminated.</summary>
	public bool NullTerminate { get; set; }
	/// <summary>Gets whether timestamps are printed.</summary>
	public bool ShowTime { get; set; }
	/// <summary>Gets whether help was requested.</summary>
	public bool ShowHelp { get; set; }
	/// <summary>Gets whether version was requested.</summary>
	public bool ShowVersion { get; set; }
	/// <summary>Gets the symbolic-link traversal policy.</summary>
	public SymbolicLinkTraversalMode SymbolicLinkMode { get; set; } = SymbolicLinkTraversalMode.Never;
	/// <summary>Gets the maximum displayed depth.</summary>
	public int? MaximumDepth { get; set; }
	/// <summary>Gets whether a maximum depth was explicitly supplied.</summary>
	public bool MaximumDepthSpecified { get; set; }
	/// <summary>Gets a signed display threshold.</summary>
	public long? Threshold { get; set; }
	/// <summary>Gets the timestamp selector.</summary>
	public string TimeField { get; set; } = "mtime";
	/// <summary>Gets the timestamp style.</summary>
	public string TimeStyle { get; set; } = "long-iso";
	/// <summary>Gets an explicit size policy.</summary>
	public UsageSizePolicy? SizePolicy { get; set; }
	/// <summary>Gets pathname operands.</summary>
	public List<string> Paths { get; } = new();
	/// <summary>Gets exclusion patterns.</summary>
	public List<string> ExcludePatterns { get; } = new();
	/// <summary>Gets a NUL-delimited input source.</summary>
	public string? Files0From { get; set; }
}

/// <summary>Represents a controlled <c>du</c> usage failure.</summary>
public sealed class DuUsageException : Exception {
	/// <summary>Initializes a usage failure.</summary>
	public DuUsageException( string message ) : base( message ) { }
}

/// <summary>Parses the GNU <c>du</c> option vocabulary used by Batch 47.</summary>
public static class DuOptionParser {
	private static readonly OptionParser Parser = new(
		[
			new OptionDefinition( "null", '0', [ "null" ] ),
			new OptionDefinition( "all", 'a', [ "all" ] ),
			new OptionDefinition( "apparent-size", null, [ "apparent-size" ] ),
			new OptionDefinition( "block-size", 'B', [ "block-size" ], OptionValueArity.Required ),
			new OptionDefinition( "bytes", 'b', [ "bytes" ] ),
			new OptionDefinition( "total", 'c', [ "total" ] ),
			new OptionDefinition( "dereference-args", 'D', [ "dereference-args" ] ),
			new OptionDefinition( "dereference-args-alias", 'H' ),
			new OptionDefinition( "dereference", 'L', [ "dereference" ] ),
			new OptionDefinition( "count-links", 'l', [ "count-links" ] ),
			new OptionDefinition( "human-readable", 'h', [ "human-readable" ] ),
			new OptionDefinition( "inodes", null, [ "inodes" ] ),
			new OptionDefinition( "kibibytes", 'k' ),
			new OptionDefinition( "mebibytes", 'm' ),
			new OptionDefinition( "no-dereference", 'P', [ "no-dereference" ] ),
			new OptionDefinition( "separate-dirs", 'S', [ "separate-dirs" ] ),
			new OptionDefinition( "si", null, [ "si" ] ),
			new OptionDefinition( "summarize", 's', [ "summarize" ] ),
			new OptionDefinition( "one-file-system", 'x', [ "one-file-system" ] ),
			new OptionDefinition( "max-depth", 'd', [ "max-depth" ], OptionValueArity.Required ),
			new OptionDefinition( "threshold", 't', [ "threshold" ], OptionValueArity.Required ),
			new OptionDefinition( "exclude", null, [ "exclude" ], OptionValueArity.Required ),
			new OptionDefinition( "exclude-from", 'X', [ "exclude-from" ], OptionValueArity.Required ),
			new OptionDefinition( "files0-from", null, [ "files0-from" ], OptionValueArity.Required ),
			new OptionDefinition( "time", null, [ "time" ], OptionValueArity.Optional ),
			new OptionDefinition( "time-style", null, [ "time-style" ], OptionValueArity.Required ),
			new OptionDefinition( "help", null, [ "help" ] ),
			new OptionDefinition( "version", null, [ "version" ] )
		],
		new OptionParserSettings { Ordering = OptionOrdering.Permute }
	);

	/// <summary>Parses one invocation.</summary>
	public static DuOptions Parse( IReadOnlyList<string> arguments ) {
		ArgumentNullException.ThrowIfNull( arguments );
		var options = new DuOptions();
		var parsed = Parser.Parse( arguments );
		if ( !parsed.IsSuccess ) {
			var diagnostic = OptionDiagnosticFormatter.Format( "du", parsed.Errors[ 0 ] );
			throw new DuUsageException( diagnostic[ "du: ".Length.. ] );
		}
		foreach ( var option in parsed.Options ) {
			ApplyOption( options, option );
		}
		options.Paths.AddRange( parsed.Operands );
		if ( options.Summarize && options.All ) throw new DuUsageException( "cannot both summarize and show all entries" );
		if ( options.Summarize && options.MaximumDepthSpecified && options.MaximumDepth is > 0 ) throw new DuUsageException( "summarize conflicts with --max-depth" );
		return options;
	}

	private static void ApplyOption( DuOptions options, OptionOccurrence option ) {
		var name = option.Definition.Key;
		var value = option.Value;
		switch ( name ) {
			case "null": options.NullTerminate = true; return;
			case "all": options.All = true; return;
			case "apparent-size": options.ApparentSize = true; return;
			case "block-size": options.SizePolicy = Blocks( value! ); return;
			case "bytes": options.ApparentSize = true; options.SizePolicy = Blocks( 1 ); return;
			case "total": options.Total = true; return;
			case "dereference-args-alias":
			case "dereference-args": options.SymbolicLinkMode = SymbolicLinkTraversalMode.RootsOnly; return;
			case "dereference": options.SymbolicLinkMode = SymbolicLinkTraversalMode.Always; return;
			case "count-links": options.CountLinks = true; return;
			case "human-readable": options.SizePolicy = new UsageSizePolicy( UsageSizeStyle.HumanReadable, 1 ); return;
			case "inodes": options.Inodes = true; return;
			case "no-dereference": options.SymbolicLinkMode = SymbolicLinkTraversalMode.Never; return;
			case "separate-dirs": options.SeparateDirectories = true; return;
			case "si": options.SizePolicy = new UsageSizePolicy( UsageSizeStyle.Si, 1 ); return;
			case "summarize": options.Summarize = true; return;
			case "one-file-system": options.OneFileSystem = true; return;
			case "max-depth": options.MaximumDepth = Nonnegative( "max-depth", value! ); options.MaximumDepthSpecified = true; return;
			case "threshold": options.Threshold = SignedSize( value! ); return;
			case "exclude": options.ExcludePatterns.Add( value! ); return;
			case "exclude-from": ReadExcludeFile( value!, options ); return;
			case "files0-from": options.Files0From = value!; return;
			case "time": options.ShowTime = true; if ( value is not null ) options.TimeField = ValidateTimeField( value ); return;
			case "time-style": options.ShowTime = true; options.TimeStyle = ValidateTimeStyle( value! ); return;
			case "help": options.ShowHelp = true; return;
			case "version": options.ShowVersion = true; return;
			case "kibibytes": options.SizePolicy = Blocks( 1024 ); return;
			case "mebibytes": options.SizePolicy = Blocks( 1024UL * 1024 ); return;
		}
	}

	private static UsageSizePolicy Blocks( string value ) => Blocks( UsageSizePolicy.ParseBlockSize( value ) );
	private static UsageSizePolicy Blocks( ulong value ) => new( UsageSizeStyle.Blocks, value );
	private static int Nonnegative( string name, string text ) => int.TryParse( text, out var value ) && value >= 0 ? value : throw new DuUsageException( $"invalid {name}: '{text}'" );
	private static long SignedSize( string text ) {
		var negative = text.StartsWith( '-' );
		var positive = text.StartsWith( '+' );
		var magnitudeText = negative || positive ? text[ 1.. ] : text;
		var magnitude = magnitudeText == "0" ? 0 : UsageSizePolicy.ParseBlockSize( magnitudeText );
		if ( magnitude > long.MaxValue ) throw new DuUsageException( $"invalid threshold: '{text}'" );
		return negative ? -(long)magnitude : (long)magnitude;
	}
	private static void ReadExcludeFile( string path, DuOptions options ) {
		try {
			foreach ( var line in File.ReadLines( path ) ) if ( line.Length > 0 ) options.ExcludePatterns.Add( line );
		} catch ( Exception exception ) when ( exception is IOException or UnauthorizedAccessException or ArgumentException ) {
			throw new DuUsageException( $"cannot read exclude file '{path}': {exception.Message}" );
		}
	}
	private static string ValidateTimeField( string value ) => value switch {
		"atime" or "access" or "use" or "ctime" or "status" => value,
		_ => throw new DuUsageException( $"invalid time field: '{value}'" )
	};
	private static string ValidateTimeStyle( string value ) => value is "full-iso" or "long-iso" or "iso" || value.StartsWith( '+' )
		? value
		: throw new DuUsageException( $"invalid time style: '{value}'" );
}
