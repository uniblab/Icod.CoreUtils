# env implementation

`Command` applies the GNU Coreutils 9.11 environment and launch rules. `Icod.Processes` provides executable lookup, child launch, signal policy, stream forwarding, cancellation and termination reporting.

`EnvOptions` uses the CommandFramework option parser in require-order mode. A `-S` or `--split-string` expansion can introduce the child command. The parser resumes with the expanded arguments followed by the untouched tail, so it applies earlier options once and leaves the child's options alone.

`EnvSplitStringParser` implements the shebang split-string grammar and expands `${VARNAME}` against the original environment before `-i`, `-u` or `NAME=VALUE` mutations are applied.

The normal POSIX command-line path uses the native launch path provided by `Icod.Processes` with the original command spelling as `argv[0]`, preserving native environment-vector edge cases. An explicit `-a`/`--argv0` uses the same path because `System.Diagnostics.ProcessStartInfo` does not expose a portable independent native `argv[0]`. Windows therefore reports that native launch capability as unsupported rather than silently changing semantics.
