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

namespace Icod.CoreUtils.Shared.Ordering;

using System.Globalization;
using Icod.CommandFramework.Text;

/// <summary>Resolves collation profiles using POSIX locale-variable precedence.</summary>
public static class CollationEnvironment {
	/// <summary>Resolves the current process collation profile in <c>LC_ALL</c>, <c>LC_COLLATE</c>, then <c>LANG</c> precedence.</summary>
	/// <param name="fallbackCulture">The culture used when no locale variable is set, or <see langword="null"/> for <see cref="CultureInfo.CurrentCulture"/>.</param>
	/// <returns>The locale-resolution result.</returns>
	public static CollationResolutionResult ResolveCurrent(
		CultureInfo? fallbackCulture = null
	) {
		return Resolve(
			Environment.GetEnvironmentVariable( "LC_ALL" ),
			Environment.GetEnvironmentVariable( "LC_COLLATE" ),
			Environment.GetEnvironmentVariable( "LANG" ),
			fallbackCulture
		);
	}

	/// <summary>Resolves a collation profile from explicit POSIX locale-variable values.</summary>
	/// <param name="lcAll">The <c>LC_ALL</c> value.</param>
	/// <param name="lcCollate">The <c>LC_COLLATE</c> value.</param>
	/// <param name="lang">The <c>LANG</c> value.</param>
	/// <param name="fallbackCulture">The culture used when all values are empty, or <see langword="null"/> for <see cref="CultureInfo.CurrentCulture"/>.</param>
	/// <returns>The locale-resolution result.</returns>
	public static CollationResolutionResult Resolve(
		string? lcAll,
		string? lcCollate,
		string? lang,
		CultureInfo? fallbackCulture = null
	) {
		var locale = ResolveLocale( lcAll, lcCollate, lang );
		if ( locale is null ) {
			return CollationResolutionResult.Succeeded(
				CollationProfile.CreateCulture( fallbackCulture ?? CultureInfo.CurrentCulture )
			);
		}
		if ( locale.DecodingMode == TextDecodingMode.Bytes || IsDecoratedCLocale( locale.Name ) ) {
			return CollationResolutionResult.Succeeded(
				CollationProfile.CreateBytewise()
			);
		}
		var selected = locale.Name;
		var normalized = NormalizeCultureName( selected );
		if ( string.IsNullOrEmpty( normalized ) ) {
			return CollationResolutionResult.Failed(
				string.Concat( "unsupported collation locale: ", selected )
			);
		}
		try {
			return CollationResolutionResult.Succeeded(
				CollationProfile.CreateCulture( CultureInfo.GetCultureInfo( normalized ) )
			);
		} catch ( CultureNotFoundException ) {
			return CollationResolutionResult.Failed(
				string.Concat( "unsupported collation locale: ", selected )
			);
		}
	}

	/// <summary>Resolves LC_CTYPE for byte comparisons and managed character case folding.</summary>
	/// <remarks>C and POSIX select bytes. C with an encoding suffix uses invariant character comparisons.</remarks>
	public static CollationProfile ResolveCharacterProfile() {
		var locale = ResolveLocale(
			Environment.GetEnvironmentVariable( "LC_ALL" ),
			Environment.GetEnvironmentVariable( "LC_CTYPE" ),
			Environment.GetEnvironmentVariable( "LANG" )
		);
		if ( locale is null ) {
			return CollationProfile.CreateCulture( CultureInfo.CurrentCulture );
		}
		if ( locale.DecodingMode == TextDecodingMode.Bytes ) {
			return CollationProfile.CreateBytewise();
		}
		if ( IsDecoratedCLocale( locale.Name ) ) {
			return CollationProfile.CreateCulture( CultureInfo.InvariantCulture );
		}
		try {
			return CollationProfile.CreateCulture( CultureInfo.GetCultureInfo( NormalizeCultureName( locale.Name ) ) );
		} catch ( CultureNotFoundException exception ) {
			throw new NotSupportedException( string.Concat( "unsupported character locale: ", locale.Name ), exception );
		}
	}

	private static ITextLocaleProvider? ResolveLocale( string? lcAll, string? category, string? lang ) {
		// Ordering inherits the caller's culture when no locale was specified.
		if ( string.IsNullOrWhiteSpace( lcAll ) && string.IsNullOrWhiteSpace( category ) && string.IsNullOrWhiteSpace( lang ) ) {
			return null;
		}
		return TextLocaleEnvironment.Resolve( lcAll?.Trim(), category?.Trim(), lang?.Trim() );
	}

	private static bool IsDecoratedCLocale( string value ) =>
		value.StartsWith( "C.", StringComparison.OrdinalIgnoreCase )
			|| value.StartsWith( "C@", StringComparison.OrdinalIgnoreCase );

	private static string NormalizeCultureName( string value ) {
		var end = value.Length;
		var encoding = value.IndexOf( '.' );
		if ( 0 <= encoding ) {
			end = encoding;
		}
		var modifier = value.IndexOf( '@' );
		if ( ( 0 <= modifier ) && ( modifier < end ) ) {
			end = modifier;
		}
		return value[..end].Replace( '_', '-' );
	}
}
