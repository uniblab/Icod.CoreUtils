namespace Icod.CoreUtils.Shared.Tests.Text;

using Icod.CoreUtils.Shared.Text;
using Xunit;

/// <summary>Checks the byte lookup table used by commands that apply C locale rules.</summary>
public sealed class PosixByteTests {
	[Fact]
	public void ClassificationAndCaseConversionCoverEveryByte() {
		for ( var index = 0; index <= byte.MaxValue; index++ ) {
			var value = (byte)index;
			var character = (char)value;
			var ascii = char.IsAscii( character );
			var printable = character is >= ' ' and <= '~';

			Assert.Equal( ascii ? (byte)char.ToLowerInvariant( character ) : value, PosixByte.ToLower( value ) );
			Assert.Equal( ascii ? (byte)char.ToUpperInvariant( character ) : value, PosixByte.ToUpper( value ) );
			Assert.Equal( character is ' ' or '\t', PosixByte.IsBlank( value ) );
			Assert.Equal( ascii && char.IsWhiteSpace( character ), PosixByte.IsSpace( value ) );
			Assert.Equal( char.IsAsciiLetter( character ), PosixByte.IsLetter( value ) );
			Assert.Equal( char.IsAsciiLetterOrDigit( character ), PosixByte.IsLetterOrDigit( value ) );
			Assert.Equal( printable, PosixByte.IsPrintable( value ) );
			Assert.Equal( printable && character != ' ' && !char.IsAsciiLetterOrDigit( character ), PosixByte.IsPunctuation( value ) );
		}
	}
}
