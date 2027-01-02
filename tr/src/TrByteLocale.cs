extern alias Expressions;

namespace Icod.CoreUtils.Tr;

using System.Globalization;
using System.Text;
using Icod.CommandFramework.Text;
using Icod.CoreUtils.Shared.Text;
using Expressions::Icod.CommandFramework.RegularExpressions;
using Expressions::Icod.Expressions.Locales;

/// <summary>Provides deterministic byte classification for the active character locale.</summary>
internal sealed class TrByteLocale {
	private readonly CultureInfo? myCulture;

	/// <summary>Initializes a byte-character locale.</summary>
	/// <param name="culture">The managed single-byte compatibility culture, or <see langword="null"/> for C/UTF-8 byte rules.</param>
	public TrByteLocale( CultureInfo? culture ) {
		this.myCulture = culture;
	}

	/// <summary>Resolves <c>LC_CTYPE</c> using POSIX environment precedence.</summary>
	/// <returns>The byte-character locale.</returns>
	public static TrByteLocale Resolve() {
		var locale = TextLocaleEnvironment.Resolve();
		var name = locale.Name;
		if ( locale.DecodingMode == TextDecodingMode.Bytes
			|| name.Contains( "UTF-8", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "UTF8", StringComparison.OrdinalIgnoreCase ) ) {
			return new TrByteLocale( null );
		}
		var normalized = name.Split( '.', '@' )[0].Replace( '_', '-' );
		try {
			return new TrByteLocale( CultureInfo.GetCultureInfo( normalized ) );
		} catch ( CultureNotFoundException ) {
			throw new InvalidOperationException( string.Concat( "invalid LC_CTYPE locale: '", name, "'" ) );
		}
	}

	/// <summary>Determines whether a byte belongs to a character class.</summary>
	/// <param name="value">The byte.</param>
	/// <param name="characterClass">The requested class.</param>
	/// <returns><see langword="true"/> when the byte is a member.</returns>
	public bool IsMember( byte value, string characterClass ) {
		var scalar = new Rune( value );
		if ( this.myCulture is null || characterClass is "digit" or "xdigit" ) {
			return Profiles.C.IsCharacterClass( scalar, characterClass );
		}

		// Preserve tr's single-byte treatment of format characters and symbols.
		var character = (char)value;
		return characterClass switch {
			"graph" => !char.IsControl( character ) && !char.IsWhiteSpace( character ),
			"print" => !char.IsControl( character ),
			"punct" => char.IsPunctuation( character ) || char.IsSymbol( character ),
			_ => UnicodeRegularExpressionCharacterClassProvider.InvariantCulture.IsCharacterClass( scalar, characterClass, false )
		};
	}

	/// <summary>Converts a lowercase byte to its locale uppercase counterpart when representable.</summary>
	/// <param name="value">The byte.</param>
	/// <returns>The converted byte, or the original byte when conversion is not single-byte.</returns>
	public byte ToUpper( byte value ) {
		if ( null == this.myCulture ) {
			return PosixByte.ToUpper( value );
		}
		var converted = char.ToUpper( (char)value, this.myCulture );
		return converted <= byte.MaxValue ? (byte)converted : value;
	}

	/// <summary>Converts an uppercase byte to its locale lowercase counterpart when representable.</summary>
	/// <param name="value">The byte.</param>
	/// <returns>The converted byte, or the original byte when conversion is not single-byte.</returns>
	public byte ToLower( byte value ) {
		if ( null == this.myCulture ) {
			return PosixByte.ToLower( value );
		}
		var converted = char.ToLower( (char)value, this.myCulture );
		return converted <= byte.MaxValue ? (byte)converted : value;
	}
}
