/*
	Icod.CoreUtils.Shared
	Shared support library for the Icod.CoreUtils command suite.
	Copyright (C) 2026  Timothy J. Bruce <uniblab@hotmail.com>
*/

/*
	This program is free software: you can redistribute it and/or modify
	it under the terms of the GNU Lesser General Public License as published by
	the Free Software Foundation, either version 3 of the License, or
	(at your option) any later version.

	This program is distributed in the hope that it will be useful,
	but WITHOUT ANY WARRANTY; without even the implied warranty of
	MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
	GNU Lesser General Public License for more details.

	You should have received a copy of the GNU Lesser General Public License
	along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/

extern alias Expressions;

namespace Icod.CoreUtils.Shared.Text;

using System.Text;
using Expressions::Icod.Expressions.Locales;

/// <summary>Projects the Expressions C locale onto the byte domain for use in hot command loops.</summary>
public static class PosixByte {
	private static readonly Entry[] Entries = CreateEntries();

	/// <summary>Gets the C-locale lowercase mapping of one byte.</summary>
	public static byte ToLower( byte value ) => Entries[ value ].Lower;

	/// <summary>Gets the C-locale uppercase mapping of one byte.</summary>
	public static byte ToUpper( byte value ) => Entries[ value ].Upper;

	/// <summary>Tests membership in the C blank class.</summary>
	public static bool IsBlank( byte value ) => Entries[ value ].Blank;

	/// <summary>Tests membership in the C space class.</summary>
	public static bool IsSpace( byte value ) => Entries[ value ].Space;

	/// <summary>Tests membership in the C alpha class.</summary>
	public static bool IsLetter( byte value ) => Entries[ value ].Alpha;

	/// <summary>Tests membership in the C alnum class.</summary>
	public static bool IsLetterOrDigit( byte value ) => Entries[ value ].Alnum;

	/// <summary>Tests membership in the C print class.</summary>
	public static bool IsPrintable( byte value ) => Entries[ value ].Print;

	/// <summary>Tests membership in the C punct class.</summary>
	public static bool IsPunctuation( byte value ) => Entries[ value ].Punct;

	private static Entry[] CreateEntries() {
		var entries = new Entry[ byte.MaxValue + 1 ];
		var locale = Profiles.C;
		for ( var index = 0; index < entries.Length; index++ ) {
			var scalar = new Rune( index );
			entries[ index ] = new Entry(
				checked( (byte)locale.ToLower( scalar ).Value ),
				checked( (byte)locale.ToUpper( scalar ).Value ),
				locale.IsCharacterClass( scalar, "blank" ),
				locale.IsCharacterClass( scalar, "space" ),
				locale.IsCharacterClass( scalar, "alpha" ),
				locale.IsCharacterClass( scalar, "alnum" ),
				locale.IsCharacterClass( scalar, "print" ),
				locale.IsCharacterClass( scalar, "punct" )
			);
		}
		return entries;
	}

	private readonly record struct Entry(
		byte Lower, byte Upper, bool Blank, bool Space, bool Alpha, bool Alnum, bool Print, bool Punct
	);
}
