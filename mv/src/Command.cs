// Original behavior/reference: GNU coreutils
// Ported to .NET by Timothy J. Bruce <uniblab@hotmail.com>

using Icod.CommandFramework.Diagnostics;
using Icod.CoreUtils.Shared.FileSystem.CopyMove;

namespace Icod.CoreUtils.Mv;

/// <summary>Implements GNU-compatible asynchronous file and directory moves.</summary>
public static class Command {
	private const string Version = "mv (Icod.CoreUtils) 1.0";

	/// <summary>Runs <c>mv</c> synchronously.</summary>
	/// <param name="args">The command-line arguments.</param>
	/// <param name="stdin">Optional standard input.</param>
	/// <param name="stdout">Optional standard output.</param>
	/// <param name="stderr">Optional standard error.</param>
	/// <returns>The process exit status.</returns>
	public static int Run( string[] args, TextReader? stdin = null, TextWriter? stdout = null, TextWriter? stderr = null ) =>
		RunAsync( args, stdin, stdout, stderr ).AsTask().GetAwaiter().GetResult();

	/// <summary>Runs <c>mv</c> asynchronously.</summary>
	/// <param name="args">The command-line arguments.</param>
	/// <param name="stdin">Optional standard input.</param>
	/// <param name="stdout">Optional standard output.</param>
	/// <param name="stderr">Optional standard error.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The process exit status.</returns>
	public static ValueTask<int> RunAsync(
		string[] args,
		TextReader? stdin = null,
		TextWriter? stdout = null,
		TextWriter? stderr = null,
		CancellationToken cancellationToken = default
	) {
		ArgumentNullException.ThrowIfNull( args );
		return RunAsync(
			args,
			new CommandContext(
				"mv",
				stdin ?? Console.In,
				stdout ?? Console.Out,
				stderr ?? Console.Error,
				cancellationToken: cancellationToken
			)
		);
	}

	/// <summary>Runs <c>mv</c> through a shared command context.</summary>
	/// <param name="args">The command-line arguments.</param>
	/// <param name="context">The standard streams, program identity, and cancellation context.</param>
	/// <returns>The process exit status.</returns>
	public static ValueTask<int> RunAsync( string[] args, CommandContext context ) =>
		CopyMoveCommandRunner.RunAsync( CopyMoveOperationKind.Move, args, context, HelpText, Version );

	private const string HelpText = """
Usage: mv [OPTION]... SOURCE... DEST
  or:  mv [OPTION]... SOURCE... DIRECTORY
  or:  mv [OPTION]... -t DIRECTORY SOURCE...
Rename SOURCE to DEST, or move SOURCE(s) to DIRECTORY.

  -b, --backup[=CONTROL]       make a backup of each existing destination
  -f, --force                  do not prompt before overwriting
  -i, --interactive            prompt before overwrite
  -n, --no-clobber             do not overwrite an existing file
  -u, --update                 move only when SOURCE is newer
      --no-copy                do not copy when rename crosses filesystems
  -t, --target-directory=DIR   move all SOURCE arguments into DIR
  -T, --no-target-directory    treat DEST as a normal file
  -v, --verbose                explain what is being done
      --help                   display this help and exit
      --version                output version information and exit
""";
}
