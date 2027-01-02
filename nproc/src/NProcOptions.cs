namespace Icod.CoreUtils.NProc;

using Icod.CommandFramework.CommandLine;
using Icod.CoreUtils.Shared;
using System.Globalization;

/// <summary>Represents parsed <c>nproc</c> command-line options.</summary>
public sealed record NProcOptions {
	private static readonly OptionParser Parser = new(
		[
			new OptionDefinition( "all", null, [ "all" ] ),
			new OptionDefinition( "ignore", null, [ "ignore" ], OptionValueArity.Required ),
			new OptionDefinition( "help", null, [ "help" ] ),
			new OptionDefinition( "version", null, [ "version" ] )
		],
		new OptionParserSettings { Ordering = OptionOrdering.RequireOrder }
	);

	/// <summary>Gets whether all installed processors are requested.</summary>
	public bool All { get; private init; }

	/// <summary>Gets the number of processors to ignore when possible.</summary>
	public ulong Ignore { get; private init; }

	/// <summary>Gets whether help was requested.</summary>
	public bool Help { get; private init; }

	/// <summary>Gets whether version information was requested.</summary>
	public bool Version { get; private init; }

	/// <summary>Parses command-line options.</summary>
	/// <param name="args">The command-line arguments.</param>
	/// <returns>The parsed options.</returns>
	/// <exception cref="NProcUsageException">An option or operand is invalid.</exception>
	public static NProcOptions Parse( IReadOnlyList<string> args ) {
		ArgumentNullException.ThrowIfNull( args );
		var parsed = Parser.Parse( args );
		if ( !parsed.IsSuccess ) {
			throw new NProcUsageException( SharedUtils.FormatOptionErrorDetail( "nproc", parsed.Errors[ 0 ] ) );
		}
		if ( parsed.Operands.Count > 0 ) {
			throw new NProcUsageException( string.Concat( "extra operand '", parsed.Operands[ 0 ], "'" ) );
		}
		var ignore = 0UL;
		foreach ( var option in parsed.GetOccurrences( "ignore" ) ) {
			ignore = ParseIgnore( option.Value! );
		}
		return new NProcOptions {
			All = parsed.HasOption( "all" ),
			Ignore = ignore,
			Help = parsed.HasOption( "help" ),
			Version = parsed.HasOption( "version" )
		};
	}

	private static ulong ParseIgnore( string text ) {
		if (
			text.Length == 0
			|| !text.All( static character => character is >= '0' and <= '9' )
			|| !ulong.TryParse( text, NumberStyles.None, CultureInfo.InvariantCulture, out var value )
		) {
			throw new NProcUsageException( string.Concat( "invalid number: '", text, "'" ) );
		}
		return value;
	}
}

/// <summary>Reports invalid <c>nproc</c> command-line usage.</summary>
public sealed class NProcUsageException : Exception {
	/// <summary>Initializes a usage exception.</summary>
	/// <param name="message">The diagnostic message.</param>
	public NProcUsageException( string message ) : base( message ) { }
}
