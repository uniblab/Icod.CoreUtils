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

namespace Icod.CoreUtils.Shared;

using System;
using System.Collections.Generic;
using Icod.CommandFramework.CommandLine;
using Icod.CommandFramework.Diagnostics;
using Expressions::Icod.CommandFramework.RegularExpressions;

/// <summary>
/// Shared helpers used by utilities.
/// </summary>
public static class SharedUtils {
	/// <summary>Finds an informational request before the first malformed option, ignoring values and operands.</summary>
	public static string? GetInformationalOption( OptionParseResult parsed ) {
		ArgumentNullException.ThrowIfNull( parsed );
		var firstError = parsed.Errors.FirstOrDefault()?.ArgumentIndex ?? int.MaxValue;
		return parsed.Options.FirstOrDefault( option =>
			option.ArgumentIndex < firstError && option.Definition.Key is "help" or "version"
		)?.Definition.Key;
	}

	/// <summary>Handles GNU help, version and usage errors for commands that return one on invalid options.</summary>
	/// <returns>The exit status, or null when the command should process its operands.</returns>
	public static async ValueTask<int?> HandleStandardOptionsAsync(
		OptionParseResult parsed,
		string programName,
		string version,
		Func<TextWriter, CancellationToken, Task> printUsageAsync,
		TextWriter output,
		TextWriter error,
		CancellationToken cancellationToken
	) {
		switch ( GetInformationalOption( parsed ) ) {
			case "help":
				await printUsageAsync( output, cancellationToken ).ConfigureAwait( false );
				return 0;
			case "version":
				await output.WriteLineAsync( version.AsMemory(), cancellationToken ).ConfigureAwait( false );
				return 0;
		}
		if ( parsed.IsSuccess ) {
			return null;
		}
		var message = string.Concat(
			OptionDiagnosticFormatter.Format( programName, parsed.Errors[ 0 ] ), Environment.NewLine,
			"Try '", programName, " --help' for more information.", Environment.NewLine
		);
		await error.WriteAsync( message.AsMemory(), cancellationToken ).ConfigureAwait( false );
		return 1;
	}

	/// <summary>Reports a prior failure even after cancellation, without masking it if the error stream is unavailable.</summary>
	public static async ValueTask ReportFailureAsync( CommandContext context, string message ) {
		ArgumentNullException.ThrowIfNull( context );
		try {
			await context.Diagnostics.ErrorAsync( message, CancellationToken.None ).ConfigureAwait( false );
		} catch ( Exception exception ) when ( exception is IOException or InvalidOperationException ) {
			// The original failure determines the exit status.
		}
	}

	/// <summary>Formats a framework option error for a command that adds its own program prefix.</summary>
	public static string FormatOptionErrorDetail( string programName, OptionParseError error ) {
		var diagnostic = OptionDiagnosticFormatter.Format( programName, error );
		var prefix = string.Concat( programName, ": " );
		return diagnostic.StartsWith( prefix, StringComparison.Ordinal )
			? diagnostic[ prefix.Length.. ]
			: diagnostic;
	}

	/// <summary>Returns the final path component using the current platform separators.</summary>
	public static string Basename( string path ) {
		if ( string.IsNullOrEmpty( path ) ) {
			return ".";
		}

		var trimmed = path.TrimEnd( System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar );
		if ( trimmed.Length == 0 ) {
			return System.IO.Path.DirectorySeparatorChar.ToString();
		}

		return System.IO.Path.GetFileName( trimmed );
	}

	/// <summary>Parses the legacy short-option specification used by existing commands.</summary>
	/// <remarks>Unknown flags are retained and a missing required value is reported as null.</remarks>
	public static (HashSet<char> flags, Dictionary<char, string?> optionValues, string[] rest) ParseOptions( string[] args, string optSpec ) {
		ArgumentNullException.ThrowIfNull( args );
		ArgumentNullException.ThrowIfNull( optSpec );
		var definitions = new List<OptionDefinition>();
		foreach ( var name in optSpec.Distinct() ) {
			if ( name is ':' or '-' or '\0' || char.IsWhiteSpace( name ) ) {
				continue;
			}
			var next = optSpec.IndexOf( name ) + 1;
			var arity = next < optSpec.Length && ':' == optSpec[ next ]
				? OptionValueArity.Required
				: OptionValueArity.None;
			definitions.Add( new OptionDefinition( name.ToString(), name, valueArity: arity ) );
		}
		var flags = new HashSet<char>();
		var optionValues = new Dictionary<char, string?>();
		var settings = new OptionParserSettings { Ordering = OptionOrdering.RequireOrder };
		// The legacy API treated a long-looking token as a cluster beginning with a '-' flag.
		settings.TokenRewriteRules.Add( new OptionTokenRewriteRule( token => {
			if ( !token.StartsWith( "--", StringComparison.Ordinal ) ) {
				return null;
			}
			flags.Add( '-' );
			var cluster = token.TrimStart( '-' );
			return 0 == cluster.Length ? Array.Empty<string>() : [ string.Concat( "-", cluster ) ];
		} ) );
		var parsed = new OptionParser( definitions, settings ).Parse( args );
		foreach ( var option in parsed.Options ) {
			var name = option.Definition.ShortName!.Value;
			if ( option.Definition.ValueArity == OptionValueArity.None ) {
				flags.Add( name );
			} else {
				optionValues[ name ] = option.Value;
			}
		}
		foreach ( var error in parsed.Errors ) {
			if ( OptionParseErrorKind.MissingOptionValue == error.Kind ) {
				optionValues[ error.OptionName[ 0 ] ] = null;
			} else {
				flags.Add( error.OptionName[ 0 ] );
			}
		}
		return (flags, optionValues, parsed.Operands.ToArray());
	}

	/// <summary>Parses NAME=VALUE operands into a case-insensitive dictionary.</summary>
	public static Dictionary<string, string> ParseAssignments( string[] args ) {
		var dict = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var a in args ) {
			var idx = a.IndexOf( '=' );
			if ( idx > 0 ) {
				var k = a[ ..idx ];
				var v = a[ ( idx + 1 ).. ];
				dict[ k ] = v;
			}
		}

		return dict;
	}

	/// <summary>Splits before each line matching a slash-delimited GNU extended expression or at a one-based line number.</summary>
	/// <remarks>A match on the first line produces an empty initial segment. Matching lines begin the next segment.</remarks>
	/// <exception cref="ArgumentException">The slash-delimited pattern is invalid.</exception>
	/// <exception cref="InvalidOperationException">The expression engine could not complete a search.</exception>
	public static IEnumerable<string[]> SplitByPatternOrLines( string[] allLines, string token ) {
		if ( string.IsNullOrEmpty( token ) ) {
			yield return allLines;
			yield break;
		}

		if ( token.Length >= 2 && token[ 0 ] == '/' && token[ ^1 ] == '/' ) {
			var compiled = GnuExtendedRegularExpressionProvider.Default.Compile(
				token[ 1..^1 ],
				RegularExpressionOptions.GnuExtendedCompatibility
			);
			if ( !compiled.IsSuccess || null == compiled.Expression ) {
				throw new ArgumentException(
					compiled.Diagnostic?.Message ?? "invalid regular expression",
					nameof( token )
				);
			}

			var start = 0;
			for ( var i = 0; i < allLines.Length; i++ ) {
				var result = compiled.Expression.Match( allLines[ i ] );
				if ( !result.IsSuccess ) {
					throw new InvalidOperationException(
						result.Diagnostic?.Message ?? "regular-expression matching failed"
					);
				}
				if ( result.IsMatch ) {
					var segment = new string[ i - start ];
					Array.Copy( allLines, start, segment, 0, segment.Length );
					yield return segment;
					start = i;
				}
			}

			var last = new string[ allLines.Length - start ];
			Array.Copy( allLines, start, last, 0, last.Length );
			yield return last;
			yield break;
		}

		if ( int.TryParse( token, out var n ) && n >= 1 ) {
			var idx = Math.Min( n - 1, allLines.Length );
			var a = new string[ idx ];
			Array.Copy( allLines, 0, a, 0, idx );
			yield return a;
			var b = new string[ allLines.Length - idx ];
			Array.Copy( allLines, idx, b, 0, b.Length );
			yield return b;
			yield break;
		}

		yield return allLines;
	}
}
