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

namespace Icod.CoreUtils.Shared.FileSystem;

using Icod.CommandFramework.FileSystem.RecursiveMutation;
using Icod.CommandFramework.FileSystem.Traversal;
using Icod.CommandFramework.IO;

/// <summary>Prevents split and csplit from truncating their input through an output name or alias.</summary>
public sealed class SplitOutputGuard {
	private readonly RecursivePathSafety paths = new();
	private readonly string? input;
	private FileSystemEntryIdentity? inputIdentity;

	/// <summary>Captures the input pathname for one invocation. Standard input has no pathname.</summary>
	public SplitOutputGuard( string inputPath ) {
		if ( !new InputOperand( inputPath ).IsStandardInput ) {
			this.input = RecursivePathSafety.Normalize( inputPath );
		}
	}

	/// <summary>Checks the generated name and, for existing files, the identities of both targets.</summary>
	/// <exception cref="IOException">The proposed output would overwrite the input.</exception>
	public async ValueTask CheckAsync( string outputPath, CancellationToken cancellationToken ) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( this.input is null ) {
			return;
		}
		var destination = RecursivePathSafety.Normalize( outputPath );
		var same = this.paths.Classify( this.input, destination ) == RecursivePathRelationship.Same;
		if ( !same && ( File.Exists( destination ) || Directory.Exists( destination ) ) ) {
			var provider = SystemReadOnlyFileSystemProvider.Instance;
			this.inputIdentity ??= ( await provider.ObserveAsync(
				this.input, followSymbolicLink: true, cancellationToken: cancellationToken
			).ConfigureAwait( false ) ).EntryIdentity;
			var identity = ( await provider.ObserveAsync(
				destination, followSymbolicLink: true, cancellationToken: cancellationToken
			).ConfigureAwait( false ) ).EntryIdentity;
			same = identity.IsAvailable && this.inputIdentity.Value.IsAvailable && this.inputIdentity.Value == identity;
		}
		if ( same ) {
			throw new IOException( $"'{outputPath}' would overwrite input; aborting" );
		}
	}
}
