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

namespace Icod.CoreUtils.Shared.FileSystem.CopyMove;

using Icod.CommandFramework.CommandLine;
using Icod.CommandFramework.FileSystem.RecursiveMutation;
using Icod.CommandFramework.FileSystem.TransactionalReplacement;
using Icod.CommandFramework.FileSystem.Traversal;

/// <summary>Represents one parsed cp or mv invocation before source expansion.</summary>
/// <param name="Sources">Source operands in command-line order.</param>
/// <param name="Destination">The final operand or explicit target directory.</param>
/// <param name="Options">The operation and policies for the copy/move engine.</param>
/// <param name="Help">Whether to display help.</param>
/// <param name="Version">Whether to display the command version.</param>
public sealed record CopyMoveArguments(
	IReadOnlyList<string> Sources,
	string? Destination,
	CopyMoveOptions Options,
	bool Help,
	bool Version
) {
	private static readonly OptionDefinition[] Common = [
		new OptionDefinition( "backup-short", 'b' ),
		new OptionDefinition( "backup", null, [ "backup" ], OptionValueArity.Optional ),
		new OptionDefinition( "suffix", 'S', [ "suffix" ], OptionValueArity.Required ),
		new OptionDefinition( "force", 'f', [ "force" ] ),
		new OptionDefinition( "interactive", 'i', [ "interactive" ] ),
		new OptionDefinition( "no-clobber", 'n', [ "no-clobber" ] ),
		new OptionDefinition( "update", 'u', [ "update" ] ),
		new OptionDefinition( "target-directory", 't', [ "target-directory" ], OptionValueArity.Required ),
		new OptionDefinition( "no-target-directory", 'T', [ "no-target-directory" ] ),
		new OptionDefinition( "verbose", 'v', [ "verbose" ] ),
		new OptionDefinition( "help", null, [ "help" ] ),
		new OptionDefinition( "version", null, [ "version" ] )
	];

	private static readonly OptionParser CopyParser = new( [
		.. Common,
		new OptionDefinition( "archive", 'a', [ "archive" ] ),
		new OptionDefinition( "recursive", 'R', [ "recursive" ] ),
		new OptionDefinition( "recursive-alias", 'r' ),
		new OptionDefinition( "follow-roots", 'H' ),
		new OptionDefinition( "dereference", 'L', [ "dereference" ] ),
		new OptionDefinition( "no-dereference", 'P', [ "no-dereference" ] ),
		new OptionDefinition( "preserve-links", 'd' ),
		new OptionDefinition( "preserve-short", 'p' ),
		new OptionDefinition( "preserve", null, [ "preserve" ], OptionValueArity.Optional ),
		new OptionDefinition( "no-preserve", null, [ "no-preserve" ], OptionValueArity.Required ),
		new OptionDefinition( "sparse", null, [ "sparse" ], OptionValueArity.Required ),
		new OptionDefinition( "reflink", null, [ "reflink" ], OptionValueArity.Optional ),
		new OptionDefinition( "remove-destination", null, [ "remove-destination" ] ),
		new OptionDefinition( "link", 'l', [ "link" ] ),
		new OptionDefinition( "symbolic-link", 's', [ "symbolic-link" ] ),
		new OptionDefinition( "one-file-system", 'x', [ "one-file-system" ] )
	], new OptionParserSettings { Ordering = OptionOrdering.Permute } );

	private static readonly OptionParser MoveParser = new( [
		.. Common,
		new OptionDefinition( "no-copy", null, [ "no-copy" ] )
	], new OptionParserSettings { Ordering = OptionOrdering.Permute } );

	/// <summary>Parses the selected command and applies its policies in argument order.</summary>
	/// <exception cref="ArgumentException">An option or combination of options is invalid.</exception>
	public static CopyMoveArguments Parse(
		CopyMoveOperationKind operation,
		IReadOnlyList<string> arguments,
		CopyMoveOverwritePrompt prompt
	) {
		ArgumentNullException.ThrowIfNull( arguments );
		ArgumentNullException.ThrowIfNull( prompt );
		var parser = operation switch {
			CopyMoveOperationKind.Copy => CopyParser,
			CopyMoveOperationKind.Move => MoveParser,
			_ => throw new ArgumentOutOfRangeException( nameof( operation ) )
		};
		var result = parser.Parse( arguments );
		var move = operation == CopyMoveOperationKind.Move;
		if ( !result.IsSuccess ) {
			throw new ArgumentException( SharedUtils.FormatOptionErrorDetail( move ? "mv" : "cp", result.Errors[ 0 ] ) );
		}
		var target = result.GetLastValue( "target-directory" );
		var noTarget = result.HasOption( "no-target-directory" );
		if ( target is not null && noTarget ) {
			throw new ArgumentException( "--target-directory and --no-target-directory are mutually exclusive" );
		}
		var destinationMode = target is not null
			? CopyMoveDestinationMode.TargetDirectory
			: noTarget ? CopyMoveDestinationMode.NoTargetDirectory : CopyMoveDestinationMode.Auto;
		var sources = result.Operands;
		if ( target is null && 2 <= sources.Count ) {
			target = sources[ ^1 ];
			sources = sources.Take( sources.Count - 1 ).ToArray();
		}

		var links = SymbolicLinkTraversalMode.Never;
		var fields = move ? RecursiveMetadataFields.All : RecursiveMetadataFields.None;
		var preserveLinks = move;
		var overwrite = CopyMoveOverwriteMode.Replace;
		var backup = TransactionalReplacementBackupMode.None;
		var sparse = RecursiveSparseFilePolicy.WhenSupported;
		var reflink = CopyMoveReflinkPolicy.Auto;
		foreach ( var option in result.Options ) {
			switch ( option.Definition.Key ) {
				case "archive":
					links = SymbolicLinkTraversalMode.Never;
					fields = RecursiveMetadataFields.All;
					preserveLinks = true;
					break;
				case "follow-roots": links = SymbolicLinkTraversalMode.RootsOnly; break;
				case "dereference": links = SymbolicLinkTraversalMode.Always; break;
				case "no-dereference": links = SymbolicLinkTraversalMode.Never; break;
				case "preserve-links":
					links = SymbolicLinkTraversalMode.Never;
					preserveLinks = true;
					break;
				case "preserve-short":
				case "preserve":
					ApplyPreserve( option.Value ?? "mode,ownership,timestamps", true, ref fields, ref preserveLinks );
					break;
				case "no-preserve": ApplyPreserve( option.Value!, false, ref fields, ref preserveLinks ); break;
				case "sparse": sparse = ParseSparse( option.Value! ); break;
				case "reflink": reflink = ParseReflink( option.Value ?? "always" ); break;
				case "backup-short":
				case "backup":
					backup = BackupControl.Parse( option.Value ?? "existing" )
						?? throw new ArgumentException( $"invalid backup type '{option.Value}'" );
					break;
				case "force": overwrite = CopyMoveOverwriteMode.Replace; break;
				case "interactive": overwrite = CopyMoveOverwriteMode.Interactive; break;
				case "no-clobber": overwrite = CopyMoveOverwriteMode.NoClobber; break;
				case "update": overwrite = CopyMoveOverwriteMode.Update; break;
			}
		}
		var options = new CopyMoveOptions {
			Operation = operation,
			Recursive = move || result.HasOption( "archive" ) || result.HasOption( "recursive" ) || result.HasOption( "recursive-alias" ),
			DestinationMode = destinationMode,
			SymbolicLinkMode = links,
			FileSystemBoundaryMode = result.HasOption( "one-file-system" )
				? FileSystemBoundaryMode.StayOnRootFileSystem
				: FileSystemBoundaryMode.CrossFileSystems,
			MetadataFields = fields,
			SparseFilePolicy = sparse,
			ReflinkPolicy = reflink,
			OverwriteMode = overwrite,
			BackupMode = backup,
			BackupSuffix = result.GetLastValue( "suffix" ) ?? "~",
			PreserveHardLinks = preserveLinks,
			CopyAsHardLink = result.HasOption( "link" ),
			CopyAsSymbolicLink = result.HasOption( "symbolic-link" ),
			RemoveDestination = result.HasOption( "remove-destination" ),
			NoCopyFallback = result.HasOption( "no-copy" ),
			Verbose = result.HasOption( "verbose" ),
			Prompt = prompt
		};
		return new CopyMoveArguments( sources, target, options, result.HasOption( "help" ), result.HasOption( "version" ) );
	}

	private static void ApplyPreserve( string value, bool enable, ref RecursiveMetadataFields fields, ref bool preserveLinks ) {
		foreach ( var token in value.Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) ) {
			var field = token switch {
				"mode" => RecursiveMetadataFields.Mode,
				"ownership" => RecursiveMetadataFields.Ownership,
				"timestamps" => RecursiveMetadataFields.Timestamps,
				"links" => RecursiveMetadataFields.HardLinks,
				"all" => RecursiveMetadataFields.All,
				"context" or "xattr" => throw new ArgumentException( string.Concat( "metadata class '", token, "' is not supported by the E5 contract" ) ),
				_ => throw new ArgumentException( string.Concat( "invalid --preserve attribute '", token, "'" ) )
			};
			fields = enable ? fields | field : fields & ~field;
			if ( field.HasFlag( RecursiveMetadataFields.HardLinks ) ) {
				preserveLinks = enable;
			}
		}
	}

	private static RecursiveSparseFilePolicy ParseSparse( string value ) => value switch {
		"never" => RecursiveSparseFilePolicy.Never,
		"auto" => RecursiveSparseFilePolicy.WhenSupported,
		"always" => RecursiveSparseFilePolicy.Require,
		_ => throw new ArgumentException( string.Concat( "invalid --sparse argument '", value, "'" ) )
	};

	private static CopyMoveReflinkPolicy ParseReflink( string value ) => value switch {
		"never" => CopyMoveReflinkPolicy.Never,
		"auto" => CopyMoveReflinkPolicy.Auto,
		"always" => CopyMoveReflinkPolicy.Always,
		_ => throw new ArgumentException( string.Concat( "invalid --reflink argument '", value, "'" ) )
	};
}
