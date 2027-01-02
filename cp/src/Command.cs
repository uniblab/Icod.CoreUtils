// Original behavior/reference: GNU coreutils
// Ported to .NET by Timothy J. Bruce <uniblab@hotmail.com>

using Icod.CommandFramework.Diagnostics;
using Icod.CoreUtils.Shared.FileSystem.CopyMove;

namespace Icod.CoreUtils.Cp;

/// <summary>Implements GNU-compatible asynchronous file and directory copying.</summary>
public static class Command {
	private const string Version = "cp (Icod.CoreUtils) 1.0";

	/// <summary>Runs <c>cp</c> synchronously.</summary>
	/// <param name="args">The command-line arguments.</param>
	/// <param name="stdin">Optional standard input.</param>
	/// <param name="stdout">Optional standard output.</param>
	/// <param name="stderr">Optional standard error.</param>
	/// <returns>The process exit status.</returns>
	public static int Run( string[] args, TextReader? stdin = null, TextWriter? stdout = null, TextWriter? stderr = null ) =>
		RunAsync( args, stdin, stdout, stderr ).AsTask().GetAwaiter().GetResult();

	/// <summary>Runs <c>cp</c> asynchronously.</summary>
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
				"cp",
				stdin ?? Console.In,
				stdout ?? Console.Out,
				stderr ?? Console.Error,
				cancellationToken: cancellationToken
			)
		);
	}

	/// <summary>Runs <c>cp</c> through a shared command context.</summary>
	/// <param name="args">The command-line arguments.</param>
	/// <param name="context">The standard streams, program identity, and cancellation context.</param>
	/// <returns>The process exit status.</returns>
	public static ValueTask<int> RunAsync( string[] args, CommandContext context ) =>
		CopyMoveCommandRunner.RunAsync( CopyMoveOperationKind.Copy, args, context, HelpText, Version );

	private const string HelpText = """
Usage: cp [OPTION]... SOURCE... DEST
  or:  cp [OPTION]... SOURCE... DIRECTORY
  or:  cp [OPTION]... -t DIRECTORY SOURCE...
Copy SOURCE to DEST, or multiple SOURCE(s) to DIRECTORY.

  -a, --archive                same as -R -d --preserve=all
  -R, -r, --recursive          copy directories recursively
  -H                           follow command-line symbolic links
  -L, --dereference            follow all symbolic links
  -P, --no-dereference         never follow symbolic links
  -p                           preserve mode, ownership, and timestamps
      --preserve[=ATTR_LIST]   preserve selected metadata
      --sparse=WHEN            control creation of sparse files
      --reflink[=WHEN]         control clone/reflink copies
  -b, --backup[=CONTROL]       make a backup of each existing destination
  -f, --force                  replace existing destinations
  -i, --interactive            prompt before overwrite
  -n, --no-clobber             do not overwrite existing files
  -u, --update                 copy only when SOURCE is newer
  -t, --target-directory=DIR   copy all SOURCE arguments into DIR
  -T, --no-target-directory    treat DEST as a normal file
  -v, --verbose                explain what is being done
      --help                   display this help and exit
      --version                output version information and exit
""";
}
