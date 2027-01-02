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

using Icod.CommandFramework.Diagnostics;
using Icod.CoreUtils.Shared.FileSystem.Traversal;

/// <summary>Runs the shared copy and move command line, prompts and per-item reporting.</summary>
public static class CopyMoveCommandRunner {
	/// <summary>Runs one invocation against the supplied input, output and cancellation context.</summary>
	public static async ValueTask<int> RunAsync(
		CopyMoveOperationKind operation,
		string[] args,
		CommandContext context,
		string helpText,
		string version
	) {
		ArgumentNullException.ThrowIfNull( args );
		ArgumentNullException.ThrowIfNull( context );
		var move = operation == CopyMoveOperationKind.Move;
		var command = move ? "mv" : "cp";
		var stdin = context.StandardInput;
		var stdout = context.StandardOutput;
		var stderr = context.StandardError;
		var cancellationToken = context.CancellationToken;
		CopyMoveArguments parsed;
		try {
			parsed = CopyMoveArguments.Parse( operation, args, async ( _, destination, token ) => {
				token.ThrowIfCancellationRequested();
				await stderr.WriteAsync( string.Concat( command, ": overwrite '", destination, "'? " ) ).ConfigureAwait( false );
				var response = await stdin.ReadLineAsync( token ).ConfigureAwait( false );
				return response?.StartsWith( "y", StringComparison.OrdinalIgnoreCase ) == true;
			} );
		} catch ( ArgumentException exception ) {
			await stderr.WriteLineAsync( string.Concat( command, ": ", exception.Message ) ).ConfigureAwait( false );
			return CommandExitCodes.UsageError;
		}
		if ( parsed.Help ) {
			await stdout.WriteAsync( helpText ).ConfigureAwait( false );
			return CommandExitCodes.Success;
		}
		if ( parsed.Version ) {
			await stdout.WriteLineAsync( version ).ConfigureAwait( false );
			return CommandExitCodes.Success;
		}
		if ( parsed.Sources.Count == 0 || string.IsNullOrEmpty( parsed.Destination ) ) {
			await stderr.WriteLineAsync( string.Concat( command, ": missing file operand" ) ).ConfigureAwait( false );
			return CommandExitCodes.UsageError;
		}

		try {
			var expansion = await PathnameOperandExpander.ExpandAsync(
				parsed.Sources,
				cancellationToken: cancellationToken
			).ConfigureAwait( false );
			var result = await new CopyMoveEngine().ExecuteAsync(
				expansion.Operands,
				parsed.Destination,
				parsed.Options,
				cancellationToken
			).ConfigureAwait( false );
			foreach ( var item in result.Items ) {
				if ( item.Outcome == CopyMoveItemOutcome.Failed ) {
					await stderr.WriteLineAsync( string.Concat( command, move ? ": cannot move '" : ": cannot copy '", item.SourcePath, "' to '", item.DestinationPath, "': ", item.Message ) ).ConfigureAwait( false );
				} else if ( parsed.Options.Verbose && item.Outcome == CopyMoveItemOutcome.Completed ) {
					await stdout.WriteLineAsync( string.Concat( move ? "renamed '" : "'", item.SourcePath, "' -> '", item.DestinationPath, "'" ) ).ConfigureAwait( false );
				}
			}
			return result.Succeeded ? CommandExitCodes.Success : CommandExitCodes.Failure;
		} catch ( OperationCanceledException ) when ( cancellationToken.IsCancellationRequested ) {
			return CommandExitCodes.Canceled;
		} catch ( Exception exception ) when ( exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException ) {
			await stderr.WriteLineAsync( string.Concat( command, ": ", exception.Message ) ).ConfigureAwait( false );
			return CommandExitCodes.Failure;
		}
	}
}
