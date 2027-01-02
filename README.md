# Icod.CoreUtils

![Icod.CoreUtils — GNU Coreutils for .NET](https://raw.githubusercontent.com/uniblab/Icod.CoreUtils/1f762a090a190d98f20d2f32d1a46f6f8d78844b/Icod.CoreUtils.banner.png)

[![PR Staging build](https://github.com/uniblab/Icod.CoreUtils/actions/workflows/pull-request.yaml/badge.svg?event=pull_request)](https://github.com/uniblab/Icod.CoreUtils/actions/workflows/pull-request.yaml)
[![Main Release validation](https://github.com/uniblab/Icod.CoreUtils/actions/workflows/main.yaml/badge.svg?branch=main)](https://github.com/uniblab/Icod.CoreUtils/actions/workflows/main.yaml)

Run **105 commands** on Windows, Linux and macOS with one **.NET 10** tool.
Use `coreutils ls` to list files, `coreutils sort` to order lines or
`coreutils sha256sum` to check a download. The same commands are available
as standalone executables.

`Icod.CoreUtils` implements the commands in C# 13 and runs without a local
GNU Coreutils installation. It is an independent project with no affiliation
to GNU or the Free Software Foundation.

[Router manual](https://github.com/uniblab/Icod.CoreUtils/blob/main/coreutils/README.md) · [Release archives](https://github.com/uniblab/Icod.CoreUtils/releases) · [Compatibility](https://github.com/uniblab/Icod.CoreUtils/blob/main/Icod.CoreUtils-Upstream-Version-Ledger.md) · [Build and packaging](https://github.com/uniblab/Icod.CoreUtils/blob/main/packaging/README.md)

## .NET tool router

With the .NET 10 SDK installed, get [Icod.CoreUtils](https://www.nuget.org/packages/Icod.CoreUtils)
from NuGet and list the available commands.

```sh
dotnet tool install --global Icod.CoreUtils
coreutils --help
```

For an existing installation, use the update command.

```sh
dotnet tool update --global Icod.CoreUtils
```

These commands select the latest stable release. To try the **2.0.0-alpha.1**
prerelease from a local build, use the installation command under
[Building, testing, and packaging](https://github.com/uniblab/Icod.CoreUtils#building-testing-and-packaging).

## Dependency changes in 2.0.0-alpha.1

The suite now uses [Icod.CommandFramework 3.0.0](https://www.nuget.org/packages/Icod.CommandFramework/3.0.0).
In-process callers that use `IFileCreationMaskProvider` or `SystemFileCreationMaskProvider`
should import `Icod.CommandFramework.FileSystem.Modes` and rebuild.

`nl`, `csplit`, `ptx`, `tac` and `expr` now use
[Icod.Expressions 1.0.1](https://www.nuget.org/packages/Icod.Expressions/1.0.1).
Their command-line options are unchanged. `tr` also uses this package for POSIX
character classes. Commands that apply C locale case conversion to individual
bytes share the same mappings, preserving every byte above `0x7F`.

**In-process callers of `SharedUtils.SplitByPatternOrLines`** can use GNU
extended regular expressions between slashes. For example, `/^[[:digit:]]+$/`
starts a segment at each line of digits. Rewrite .NET-specific patterns
in GNU extended syntax. Numeric line numbers retain their existing behavior.

**In-process callers of `expr`** must rebuild if they use the
`Command.RunAsync` overload that accepts a regular expression provider.
The provider interface now comes from `Icod.Expressions`. See the
[provider migration example](https://github.com/uniblab/Icod.CoreUtils/blob/main/expr/README.md#in-process-callers).

## Support the Project

If `Icod.CoreUtils` saves you or your team time, please consider supporting
its continued development and maintenance.

[![GitHub Sponsors](https://img.shields.io/badge/GitHub-Sponsor-BF3989?logo=githubsponsors)](https://github.com/sponsors/uniblab)
[![Ko-fi](https://img.shields.io/badge/Ko--fi-Support-087EA4?logo=kofi)](https://ko-fi.com/TimothyBruce)
[![PayPal](https://img.shields.io/badge/PayPal-Support-0070BA?logo=paypal)](https://paypal.me/uniblab)

## Quick start

Use `coreutils COMMAND [OPTION]... [ARG]...`. To list the current directory
and look up the options for `ls`, run these commands.

```sh
coreutils ls -la
coreutils ls --help
```

You can also pipe one command into another. This example prints the numbers
1 through 5 and keeps the last two lines.

```sh
coreutils seq 1 5 | coreutils tail -n 2
```

```text
4
5
```

To keep all five lines and number only the ones containing `2` or `4`,
give [`nl`](https://github.com/uniblab/Icod.CoreUtils/blob/main/nl/README.md)
a GNU basic regular expression after the `p` body style.

```sh
coreutils seq 1 5 | coreutils nl -b "p[24]"
```

## Current command suite

Select a command for its manual, or run `coreutils COMMAND --help`.

| Task | Commands |
| --- | --- |
| List files and inspect storage | [`df`](https://github.com/uniblab/Icod.CoreUtils/blob/main/df/README.md), [`dir`](https://github.com/uniblab/Icod.CoreUtils/blob/main/dir/README.md), [`dircolors`](https://github.com/uniblab/Icod.CoreUtils/blob/main/dircolors/README.md), [`du`](https://github.com/uniblab/Icod.CoreUtils/blob/main/du/README.md), [`ls`](https://github.com/uniblab/Icod.CoreUtils/blob/main/ls/README.md), [`stat`](https://github.com/uniblab/Icod.CoreUtils/blob/main/stat/README.md), [`vdir`](https://github.com/uniblab/Icod.CoreUtils/blob/main/vdir/README.md) |
| Work with paths and links | [`basename`](https://github.com/uniblab/Icod.CoreUtils/blob/main/basename/README.md), [`dirname`](https://github.com/uniblab/Icod.CoreUtils/blob/main/dirname/README.md), [`link`](https://github.com/uniblab/Icod.CoreUtils/blob/main/link/README.md), [`ln`](https://github.com/uniblab/Icod.CoreUtils/blob/main/ln/README.md), [`pathchk`](https://github.com/uniblab/Icod.CoreUtils/blob/main/pathchk/README.md), [`pwd`](https://github.com/uniblab/Icod.CoreUtils/blob/main/pwd/README.md), [`readlink`](https://github.com/uniblab/Icod.CoreUtils/blob/main/readlink/README.md), [`realpath`](https://github.com/uniblab/Icod.CoreUtils/blob/main/realpath/README.md), [`unlink`](https://github.com/uniblab/Icod.CoreUtils/blob/main/unlink/README.md) |
| Create, copy and move files | [`cp`](https://github.com/uniblab/Icod.CoreUtils/blob/main/cp/README.md), [`dd`](https://github.com/uniblab/Icod.CoreUtils/blob/main/dd/README.md), [`install`](https://github.com/uniblab/Icod.CoreUtils/blob/main/install/README.md), [`mkdir`](https://github.com/uniblab/Icod.CoreUtils/blob/main/mkdir/README.md), [`mkfifo`](https://github.com/uniblab/Icod.CoreUtils/blob/main/mkfifo/README.md), [`mknod`](https://github.com/uniblab/Icod.CoreUtils/blob/main/mknod/README.md), [`mktemp`](https://github.com/uniblab/Icod.CoreUtils/blob/main/mktemp/README.md), [`mv`](https://github.com/uniblab/Icod.CoreUtils/blob/main/mv/README.md), [`touch`](https://github.com/uniblab/Icod.CoreUtils/blob/main/touch/README.md) |
| Remove, resize and sync files | [`rm`](https://github.com/uniblab/Icod.CoreUtils/blob/main/rm/README.md), [`rmdir`](https://github.com/uniblab/Icod.CoreUtils/blob/main/rmdir/README.md), [`shred`](https://github.com/uniblab/Icod.CoreUtils/blob/main/shred/README.md), [`sync`](https://github.com/uniblab/Icod.CoreUtils/blob/main/sync/README.md), [`truncate`](https://github.com/uniblab/Icod.CoreUtils/blob/main/truncate/README.md) |
| Set permissions and security contexts | [`chcon`](https://github.com/uniblab/Icod.CoreUtils/blob/main/chcon/README.md), [`chgrp`](https://github.com/uniblab/Icod.CoreUtils/blob/main/chgrp/README.md), [`chmod`](https://github.com/uniblab/Icod.CoreUtils/blob/main/chmod/README.md), [`chown`](https://github.com/uniblab/Icod.CoreUtils/blob/main/chown/README.md), [`runcon`](https://github.com/uniblab/Icod.CoreUtils/blob/main/runcon/README.md) |
| Read and count lines or bytes | [`cat`](https://github.com/uniblab/Icod.CoreUtils/blob/main/cat/README.md), [`head`](https://github.com/uniblab/Icod.CoreUtils/blob/main/head/README.md), [`nl`](https://github.com/uniblab/Icod.CoreUtils/blob/main/nl/README.md), [`od`](https://github.com/uniblab/Icod.CoreUtils/blob/main/od/README.md), [`tac`](https://github.com/uniblab/Icod.CoreUtils/blob/main/tac/README.md), [`tail`](https://github.com/uniblab/Icod.CoreUtils/blob/main/tail/README.md), [`wc`](https://github.com/uniblab/Icod.CoreUtils/blob/main/wc/README.md) |
| Format and transform text | [`cut`](https://github.com/uniblab/Icod.CoreUtils/blob/main/cut/README.md), [`expand`](https://github.com/uniblab/Icod.CoreUtils/blob/main/expand/README.md), [`fmt`](https://github.com/uniblab/Icod.CoreUtils/blob/main/fmt/README.md), [`fold`](https://github.com/uniblab/Icod.CoreUtils/blob/main/fold/README.md), [`paste`](https://github.com/uniblab/Icod.CoreUtils/blob/main/paste/README.md), [`pr`](https://github.com/uniblab/Icod.CoreUtils/blob/main/pr/README.md), [`ptx`](https://github.com/uniblab/Icod.CoreUtils/blob/main/ptx/README.md), [`tr`](https://github.com/uniblab/Icod.CoreUtils/blob/main/tr/README.md), [`unexpand`](https://github.com/uniblab/Icod.CoreUtils/blob/main/unexpand/README.md) |
| Compare, sort and shuffle | [`comm`](https://github.com/uniblab/Icod.CoreUtils/blob/main/comm/README.md), [`join`](https://github.com/uniblab/Icod.CoreUtils/blob/main/join/README.md), [`shuf`](https://github.com/uniblab/Icod.CoreUtils/blob/main/shuf/README.md), [`sort`](https://github.com/uniblab/Icod.CoreUtils/blob/main/sort/README.md), [`tsort`](https://github.com/uniblab/Icod.CoreUtils/blob/main/tsort/README.md), [`uniq`](https://github.com/uniblab/Icod.CoreUtils/blob/main/uniq/README.md) |
| Split and redirect output | [`csplit`](https://github.com/uniblab/Icod.CoreUtils/blob/main/csplit/README.md), [`split`](https://github.com/uniblab/Icod.CoreUtils/blob/main/split/README.md), [`tee`](https://github.com/uniblab/Icod.CoreUtils/blob/main/tee/README.md) |
| Encode and decode data | [`base32`](https://github.com/uniblab/Icod.CoreUtils/blob/main/base32/README.md), [`base64`](https://github.com/uniblab/Icod.CoreUtils/blob/main/base64/README.md), [`basenc`](https://github.com/uniblab/Icod.CoreUtils/blob/main/basenc/README.md) |
| Calculate checksums and hashes | [`b2sum`](https://github.com/uniblab/Icod.CoreUtils/blob/main/b2sum/README.md), [`cksum`](https://github.com/uniblab/Icod.CoreUtils/blob/main/cksum/README.md), [`md5sum`](https://github.com/uniblab/Icod.CoreUtils/blob/main/md5sum/README.md), [`sha1sum`](https://github.com/uniblab/Icod.CoreUtils/blob/main/sha1sum/README.md), [`sha224sum`](https://github.com/uniblab/Icod.CoreUtils/blob/main/sha224sum/README.md), [`sha256sum`](https://github.com/uniblab/Icod.CoreUtils/blob/main/sha256sum/README.md), [`sha384sum`](https://github.com/uniblab/Icod.CoreUtils/blob/main/sha384sum/README.md), [`sha512sum`](https://github.com/uniblab/Icod.CoreUtils/blob/main/sha512sum/README.md), [`sum`](https://github.com/uniblab/Icod.CoreUtils/blob/main/sum/README.md) |
| Print text and work with numbers | [`echo`](https://github.com/uniblab/Icod.CoreUtils/blob/main/echo/README.md), [`expr`](https://github.com/uniblab/Icod.CoreUtils/blob/main/expr/README.md), [`factor`](https://github.com/uniblab/Icod.CoreUtils/blob/main/factor/README.md), [`numfmt`](https://github.com/uniblab/Icod.CoreUtils/blob/main/numfmt/README.md), [`printf`](https://github.com/uniblab/Icod.CoreUtils/blob/main/printf/README.md), [`seq`](https://github.com/uniblab/Icod.CoreUtils/blob/main/seq/README.md), [`yes`](https://github.com/uniblab/Icod.CoreUtils/blob/main/yes/README.md) |
| Run commands and control execution | [`chroot`](https://github.com/uniblab/Icod.CoreUtils/blob/main/chroot/README.md), [`env`](https://github.com/uniblab/Icod.CoreUtils/blob/main/env/README.md), [`false`](https://github.com/uniblab/Icod.CoreUtils/blob/main/false/README.md), [`nice`](https://github.com/uniblab/Icod.CoreUtils/blob/main/nice/README.md), [`nohup`](https://github.com/uniblab/Icod.CoreUtils/blob/main/nohup/README.md), [`sleep`](https://github.com/uniblab/Icod.CoreUtils/blob/main/sleep/README.md), [`stdbuf`](https://github.com/uniblab/Icod.CoreUtils/blob/main/stdbuf/README.md), [`test`](https://github.com/uniblab/Icod.CoreUtils/blob/main/test/README.md), [`timeout`](https://github.com/uniblab/Icod.CoreUtils/blob/main/timeout/README.md), [`true`](https://github.com/uniblab/Icod.CoreUtils/blob/main/true/README.md) |
| Inspect the system and terminal | [`arch`](https://github.com/uniblab/Icod.CoreUtils/blob/main/arch/README.md), [`date`](https://github.com/uniblab/Icod.CoreUtils/blob/main/date/README.md), [`hostid`](https://github.com/uniblab/Icod.CoreUtils/blob/main/hostid/README.md), [`hostname`](https://github.com/uniblab/Icod.CoreUtils/blob/main/hostname/README.md), [`nproc`](https://github.com/uniblab/Icod.CoreUtils/blob/main/nproc/README.md), [`printenv`](https://github.com/uniblab/Icod.CoreUtils/blob/main/printenv/README.md), [`stty`](https://github.com/uniblab/Icod.CoreUtils/blob/main/stty/README.md), [`tty`](https://github.com/uniblab/Icod.CoreUtils/blob/main/tty/README.md), [`uname`](https://github.com/uniblab/Icod.CoreUtils/blob/main/uname/README.md) |
| Identify users and groups | [`groups`](https://github.com/uniblab/Icod.CoreUtils/blob/main/groups/README.md), [`id`](https://github.com/uniblab/Icod.CoreUtils/blob/main/id/README.md), [`logname`](https://github.com/uniblab/Icod.CoreUtils/blob/main/logname/README.md), [`pinky`](https://github.com/uniblab/Icod.CoreUtils/blob/main/pinky/README.md), [`users`](https://github.com/uniblab/Icod.CoreUtils/blob/main/users/README.md), [`who`](https://github.com/uniblab/Icod.CoreUtils/blob/main/who/README.md), [`whoami`](https://github.com/uniblab/Icod.CoreUtils/blob/main/whoami/README.md) |

## Distribution model

The NuGet tool installs a single command, `coreutils`. Each command handles
its own options, paths, diagnostics and exit status.

For standalone executables, download the [release ZIP](https://github.com/uniblab/Icod.CoreUtils/releases)
for your operating system and architecture. Each archive includes the router,
the individual executables and their manuals. The executables require the
.NET 10 runtime. Run `./ls -la` from the extracted directory on Linux or
macOS, or `.\ls.exe -la` on Windows.

## Goals

The suite follows GNU command syntax, output, diagnostics and exit codes.
Each command has a testable implementation shared by its standalone executable
and the router. The implementations use common interfaces for paths, file
systems, terminals, process control, cancellation and standard streams.

Support for ownership, special files, SELinux and terminal operations depends
on the host. Commands report unsupported operations explicitly.

## Compatibility baseline

The [upstream version ledger](https://github.com/uniblab/Icod.CoreUtils/blob/main/Icod.CoreUtils-Upstream-Version-Ledger.md)
records the reference versions for each command. Changing a baseline requires
an explicit compatibility review.

| Authority | Baseline | Purpose |
| --- | --- | --- |
| GNU Coreutils | 9.11 | Primary command behavior |
| GNU Gnulib | Revision pinned by Coreutils 9.11 | Shared GNU behavior |
| POSIX | POSIX.1-2024 / Issue 8 | Standard Unix utility and system behavior |
| net-tools `hostname` | 2.10 | Traditional Linux `hostname` interface |

## Supported platforms

| Platform | CI | Release architectures |
| --- | --- | --- |
| Windows | `windows-latest` | x64, ARM64 |
| Linux | `ubuntu-latest` | x64, ARM64 |
| macOS | `macos-latest` | x64, ARM64 |

BSD support is a portability goal outside the current CI matrix.

## Requirements

To build from source, install Git and the .NET 10 SDK on Windows, Linux or
macOS. The projects target `net10.0` and use C# 13. The build scripts use
Windows PowerShell on Windows and `pwsh` on Linux and macOS.

## Running from source

From the repository root, invoke the router or run a command project directly.

```sh
dotnet run --project coreutils/Icod.CoreUtils.Router.csproj -- ls -la
dotnet run --project coreutils/Icod.CoreUtils.Router.csproj -- sha256sum README.md
dotnet run --project cat/Icod.CoreUtils.Cat.csproj -- README.md
dotnet run --project ls/Icod.CoreUtils.Ls.csproj -- -la
dotnet run --project sha256sum/Icod.CoreUtils.Sha256Sum.csproj -- README.md
```

## Building, testing, and packaging

Use `build.cmd` on Windows or `sh build.sh` on Linux and macOS. Both scripts
run `clean`, `restore`, `build`, `test`, `pack` and `validate` in sequence.
Pass a stage name to run only that stage.

| Task | Windows | Linux and macOS |
| --- | --- | --- |
| Full Debug build | `build.cmd` | `sh build.sh` |
| Run tests | `build.cmd test` | `sh build.sh test` |
| Pack the tool | `build.cmd pack` | `sh build.sh pack` |
| Verify the package | `build.cmd validate` | `sh build.sh validate` |

The scripts write packages to `artifacts/`. To try a local build, use that
directory as the package source and install into a separate tool directory.

```sh
dotnet tool install Icod.CoreUtils --source ./artifacts --tool-path ./artifacts/tools --version 2.0.0-alpha.1
```

### Manual build

Build and test the full solution with the .NET CLI.

```sh
dotnet clean Icod.CoreUtils.sln -c Debug
dotnet restore Icod.CoreUtils.sln
dotnet build Icod.CoreUtils.sln -c Debug --no-restore
dotnet test Icod.CoreUtils.sln -c Debug --no-build
```

For release validation, repeat these steps with `-c Release` in place of
`-c Debug`. Release builds treat compiler warnings as errors except for
`CS1591`.

## Continuous integration

| Trigger | Configuration | Checks |
| --- | --- | --- |
| [Pull request](https://github.com/uniblab/Icod.CoreUtils/actions/workflows/pull-request.yaml) | Staging | Build and test on Windows, Linux and macOS. Linux also packs and verifies the tool. |
| [Push to main](https://github.com/uniblab/Icod.CoreUtils/actions/workflows/main.yaml) | Release | Validate the distribution on all six platform and architecture combinations. |
| [Manual distribution check](https://github.com/uniblab/Icod.CoreUtils/actions/workflows/distribution-validation.yaml) | Debug, Staging or Release | Run the same six distribution checks. |

The [release workflow](https://github.com/uniblab/Icod.CoreUtils/actions/workflows/release.yaml)
requires a `v*` tag on a commit in `main`. The tag version must match both
`Version` and `PackageVersion` in `Directory.Build.props`.

The workflow builds six executable archives and four native `stdbuf` libraries
in parallel. Once the libraries are ready, it packs and verifies the .NET
tool, then publishes to NuGet.org and GitHub Packages in parallel. The GitHub
release waits for the archives and both package publications.

## Architecture

`Icod.CoreUtils` is no longer the large incubation repository in which several neighboring Unix command suites once lived.

**Completion Gate G is complete.**

The repository now owns the GNU Coreutils/Fileutils/Textutils command family and its repository-local support code. Other command families and reusable mechanisms have been moved behind explicit repository and package boundaries.

### Command structure

The normal dependency direction is:

```text
published neutral package
        ↓
Icod.CoreUtils.Shared
        ↓
individual command project
        ↓
Program.cs executable composition root
```

Not every command requires every layer.

`Program.cs` owns attachment to the current operating-system process: arguments, standard streams, Ctrl+C or signal integration, and other process-global resources.

The command implementation owns command semantics: parsing, diagnostics, execution policy, output behavior, and exit status.

This separation allows command engines to be called directly by tests and other managed code without pretending that every invocation necessarily originates from a console process.

### `Icod.CoreUtils.Shared`

`Shared/Icod.CoreUtils.Shared.csproj` contains behavior genuinely shared by the Coreutils command family.

It is intentionally:

```text
repository-local
non-packable
```

It must not become an accidental cross-repository dependency.

Cross-suite mechanism belongs in neutral packages such as `Icod.CommandFramework`, `Icod.Path`, `Icod.Terminal`, and the other Icod foundation libraries.

## Extracted sibling suites

Several command families were originally developed inside this repository while the broader Unix-tool migration was being bootstrapped. They now have authoritative homes of their own:

| Suite | Repository | Examples |
| --- | --- | --- |
| Grep | [Icod.Grep](https://github.com/uniblab/Icod.Grep) | `grep` |
| Diffutils | [Icod.DiffUtils](https://github.com/uniblab/Icod.DiffUtils) | `cmp`, `diff`, `diff3`, `sdiff` |
| Tar | [Icod.Tar](https://github.com/uniblab/Icod.Tar) | `tar` |
| ProcPs | [Icod.ProcPs](https://github.com/uniblab/Icod.ProcPs) | procps-ng command family |
| Patch | [Icod.Patch](https://github.com/uniblab/Icod.Patch) | `patch` |
| Line Editor | [Icod.LineEditor](https://github.com/uniblab/Icod.LineEditor) | `ed`, `red`, `sed` |
| UtilLinux | [Icod.UtilLinux](https://github.com/uniblab/Icod.UtilLinux) | util-linux command family |

These suites must not be reintroduced into `Icod.CoreUtils` merely to share implementation code. Cross-repository reuse belongs behind a published neutral package or a public interoperability format.

For the full architecture record, see [Icod.CoreUtils-Architecture-and-Migration.md](https://github.com/uniblab/Icod.CoreUtils/blob/main/Icod.CoreUtils-Architecture-and-Migration.md).

## Repository layout

At a high level:

```text
Icod.CoreUtils/
├── coreutils/          multicall router / .NET tool package
├── Shared/             repository-local Coreutils shared library
├── arch/               individual command project
├── cat/
├── cp/
├── ls/
├── ...
├── tests/              command and shared-library test projects
├── packaging/          distribution support
├── .github/            CI, release, and repository automation
├── Directory.Build.props
├── Icod.CoreUtils.sln
├── build.cmd
├── build.sh
├── CONTRIBUTING.md
├── LICENSE
└── README.md
```

Each command directory normally contains its executable project, `Program.cs`, command implementation sources, and command-specific documentation.

## Pathname globbing policy

`Icod.CoreUtils` provides consistent in-process pathname globbing for appropriate filesystem operands through `Icod.CommandFramework`, rather than relying exclusively on the invoking shell to expand pathnames. This gives Class A and Class B utilities a defined cross-platform expansion model when wildcard-bearing operands reach the application unexpanded.

Globbing is **command- and operand-specific**. A utility must expand only operands whose semantic role is an eligible filesystem pathname. It must not blindly expand every argument merely because the argument contains wildcard characters. Destination names, names being created, lexical pathname text, expressions, data, and arguments belonging to a child command remain literal unless a tool explicitly defines otherwise.

For this CoreUtils policy, the pathname glob syntax is:

- `*` — matches zero or more characters within one pathname component; it does not consume a pathname separator.
- `?` — matches exactly one character within one pathname component; it does not consume a pathname separator.
- `**` — matches zero or more complete pathname components when, and only when, the complete component is exactly `**`. For example, `src/**/*.cs` is recursive, while an occurrence of `**` embedded inside another component does not acquire recursive meaning.

Recursive `**` expansion is pathname selection. It does not imply or enable a utility's own recursive operation. For example, expanding `rm **/*.tmp` produces explicit operands; it does not grant `rm` permission to recursively remove directories. Likewise, expanding a set of pathnames for `chmod` is distinct from `chmod -R`. Wildcards do not match a leading `.` unless the pattern names that period explicitly. Matching is ordinal case-insensitive on Windows and ordinal case-sensitive on other supported hosts.

Class A expansion preserves operand order and repetition. Explicitly named intermediate symbolic-link components may be followed where necessary to reach the named path, while wildcard-discovered symbolic-link directories are not recursively traversed by globbing. Globbing selects pathnames; it does not canonicalize literal operands.

The invoking shell may already have expanded an unquoted pattern before the utility starts. In that case the utility simply receives the resulting literal pathname operands. The policy in this section governs wildcard-bearing pathname operands that reach an `Icod.CoreUtils` application unexpanded.

For the Class A utilities below, an unmatched pattern is preserved as its original literal operand. Commands then apply their ordinary operand semantics to that literal. The conventional `-` operand is likewise preserved for commands that use it as a standard-input or standard-output sentinel.

### Class A utilities with in-process globbing

The following utilities implement the repository pathname-globbing policy for their eligible command-line pathname operands.

| Area | Utilities |
| --- | --- |
| File content and input | `cat`, `cut`, `expand`, `fmt`, `fold`, `head`, `nl`, `od`, `paste`, `pr`, `sort`, `tac`, `tail`, `unexpand`, `wc` |
| Checksums and hashes | `b2sum`, `cksum`, `md5sum`, `sha1sum`, `sha224sum`, `sha256sum`, `sha384sum`, `sha512sum`, `sum` |
| File inspection and reporting | `df`, `dir`, `du`, `ls`, `readlink`, `realpath`, `stat`, `vdir` |
| Copy, move, and install | `cp`, `install`, `mv` |
| Metadata mutation | `chcon`, `chgrp`, `chmod`, `chown` |
| Removal and destructive operations | `rm`, `rmdir`, `shred` |
| Other pathname operations | `sync`, `touch`, `truncate` |

Eligibility remains operand-specific even for utilities in this table. In particular, source collections may be expandable while destinations and other singular control operands remain literal. The following qualifications are part of the Class A contract:

- `cp`, `mv`, and ordinary file-copy forms of `install` expand source operands only. Destination operands and `--target-directory` values remain literal. `install -d` directory-creation operands remain literal because they name objects to be created.
- Option values such as `--reference=FILE` remain literal unless a command explicitly documents otherwise. Owner/group/mode/context specifications are not pathname patterns.
- `sort --files0-from`, `wc --files0-from`, and `du --files0-from` treat names read from those lists literally; command-line pathname operands remain independently eligible for expansion.
- `readlink` and `realpath` preserve the original spelling of non-pattern operands so that `Icod.Path` can interpret the intended pathname dialect. `realpath --relative-to` and `--relative-base` values remain literal.
- `**` selects explicit operands only. Command recursion such as `ls -R`, `chmod -R`, ownership recursion, `rm -r`, `rmdir --parents`, and `du` traversal remains controlled by each utility's own options and semantics.
- Old-style `od` offset/label operands are classified before pathname expansion, so only actual file operands are globbed.

### Class B utilities with slot-aware in-process globbing

Class B uses the same pathname syntax, leading-dot rule, platform case behavior, symbolic-link traversal policy, and literal-preservation rules as Class A, but it preserves the command's syntactic arity. A singular pathname slot is expanded independently: a literal operand remains literal, an unmatched pattern remains literal, exactly one match replaces the pattern, and more than one match is an error. Matches from one singular slot never spill into another argument position.

Some Class B commands are mode-aware. An argument position is eligible only when the command grammar has already identified it as an existing-path input. Data operands, destinations, names being created, symbolic-link payload text, and option values remain literal unless a command explicitly documents otherwise.

| Area | Utilities |
| --- | --- |
| Encoded-data input | `base32`, `base64`, `basenc` |
| Fixed-arity file comparison | `comm`, `join` |
| Splitting, filtering, indexing, and ordering | `csplit`, `split`, `uniq`, `ptx`, `shuf`, `tsort` |
| Link and name operations | `ln`, `link`, `unlink` |
| Configuration and accounting input | `dircolors`, `users`, `who` |

The following qualifications are part of the Class B contract:

- `base32`, `base64`, `basenc`, and `tsort` singular-expand their optional input `FILE`; `-` remains standard input.
- `comm` and `join` expand `FILE1` and `FILE2` independently. Each slot may resolve to exactly one pathname, but expansion never flattens the two slots into a shared operand list.
- `csplit` expands only its initial input `FILE`; every following `PATTERN` remains command-language syntax.
- `split` expands only its input `FILE`; output `PREFIX` remains literal. `uniq` likewise expands only `INPUT`; `OUTPUT` remains literal.
- `ptx` uses collection expansion for GNU-extension input operands. Traditional `[INPUT [OUTPUT]]` mode singular-expands `INPUT` and leaves `OUTPUT` literal. Break/ignore/only parameter-file option values remain literal.
- `shuf` singular-expands its positional `FILE` only in ordinary file mode. `--echo` operands are data, `--input-range` has no pathname operand, and `--output` and `--random-source` values remain literal.
- `ln` never expands symbolic-link targets. Hard-link sources use collection expansion only when the already-selected grammar targets a directory; otherwise the source is a singular slot. Destination names and target-directory operands remain literal.
- `link` singular-expands existing source `FILE1` while creation name `FILE2` remains literal. `unlink` singular-expands its one pathname and rejects multiple matches before attempting removal.
- `dircolors` and `users` singular-expand their optional input `FILE`. `who` singular-expands only the one-operand accounting-file form; the traditional two-operand form remains literal control syntax.

### Class C utilities with no internal pathname globbing

Class C utilities will **not** perform `Icod.CommandFramework` pathname expansion. This does not prevent an invoking shell from expanding a pattern before launching the utility; it means the utility itself will not reinterpret wildcard-bearing arguments as filesystem glob patterns.

| Area | Utilities |
| --- | --- |
| Host, process, environment, and identity information | `arch`, `groups`, `hostid`, `hostname`, `id`, `logname`, `nproc`, `pinky`, `printenv`, `pwd`, `tty`, `uname`, `whoami` |
| Numeric, data, and string operations | `echo`, `expr`, `factor`, `numfmt`, `printf`, `seq`, `sleep`, `tr`, `yes` |
| Pure status commands | `false`, `true` |
| Creation and template commands | `mkdir`, `mkfifo`, `mknod`, `mktemp` |
| Lexical and destination pathname grammars | `basename`, `dirname`, `pathchk`, `tee` |
| Singular control and option-file grammars | `chroot`, `date`, `stty` |
| Command wrappers and executors | `env`, `nice`, `nohup`, `runcon`, `stdbuf`, `timeout` |
| Special command grammars | `dd`, `test` |
| Multicall dispatcher | `coreutils` |

This exclusion is intentional. Creation-oriented utilities must preserve the names they are asked to create. Data- and expression-oriented utilities may legitimately receive `*`, `?`, or `**` as ordinary text. `basename` and `dirname` operate lexically on supplied pathname-shaped strings, while `pathchk` examines the pathname spelling itself. `tee` operands are output destinations. `chroot` keeps its process-root boundary explicit, and the path-valued arguments accepted by `date` and `stty` are option/control values rather than general input pathname operands. Wrapper utilities must pass the child command and its arguments through without reinterpreting them. `dd` and `test` have command grammars in which automatic argv expansion would alter the meaning of the command. The `coreutils` multicall dispatcher likewise leaves pathname policy to the selected utility rather than applying globbing itself.

The Class A, Class B, and Class C tables above define the pathname-expansion policy for the current command suite. New utilities or new operand forms must choose their pathname class explicitly rather than inheriting globbing merely because an argument happens to contain wildcard characters.

## Engineering documentation

The root of the repository contains the durable engineering records used during the compatibility, audit, and repository-migration work.

The most useful entry points are:

- [Icod.CoreUtils-Audit-and-Refactor-Roadmap.md](https://github.com/uniblab/Icod.CoreUtils/blob/main/Icod.CoreUtils-Audit-and-Refactor-Roadmap.md) — detailed implementation, audit, and completion roadmap.
- [Icod.CoreUtils-Upstream-Version-Ledger.md](https://github.com/uniblab/Icod.CoreUtils/blob/main/Icod.CoreUtils-Upstream-Version-Ledger.md) — authoritative upstream specification pins.
- [Icod.CoreUtils-Architecture-and-Migration.md](https://github.com/uniblab/Icod.CoreUtils/blob/main/Icod.CoreUtils-Architecture-and-Migration.md) — final repository/package ownership and architecture after Completion Gate G.
- [Completion-Gate-G_Repository-Migration-Checklist-and-Roadmap.md](https://github.com/uniblab/Icod.CoreUtils/blob/main/Completion-Gate-G_Repository-Migration-Checklist-and-Roadmap.md) — migration and extraction record.
- [Icod.CoreUtils-G10B-Dependency-Audit.md](https://github.com/uniblab/Icod.CoreUtils/blob/main/Icod.CoreUtils-G10B-Dependency-Audit.md) — cross-repository dependency and isolation audit.
- [CONTRIBUTING.md](https://github.com/uniblab/Icod.CoreUtils/blob/main/CONTRIBUTING.md) — contribution, implementation, testing, and style requirements.

The roadmaps deliberately distinguish implemented behavior, local validation, three-runner CI validation, platform-limited behavior, and deliberately deferred work.

## Contributing

Contributions are welcome.

Before making a substantive change, please read [CONTRIBUTING.md](https://github.com/uniblab/Icod.CoreUtils/blob/main/CONTRIBUTING.md).

In particular:

- preserve GNU-compatible behavior unless an intentional divergence is documented;
- add focused automated tests for behavioral changes;
- preserve the command/`Program.cs` composition-root boundary;
- do not introduce source-tree dependencies on neighboring Icod repositories;
- do not delegate ordinary command behavior to the host GNU or Unix executable;
- use the repository's shared path, filesystem, command, process, and terminal abstractions rather than creating command-local substitutes;
- validate the complete solution before submitting a pull request;
- keep platform limitations explicit and controlled.

## Acknowledgements

[Ken Thompson](https://en.wikipedia.org/wiki/Ken_Thompson) and
[Dennis Ritchie](https://en.wikipedia.org/wiki/Dennis_Ritchie) developed Unix
with their colleagues at Bell Labs. [Doug McIlroy](https://en.wikipedia.org/wiki/Douglas_McIlroy)
championed [Unix pipes](https://www.nokia.com/bell-labs/about/dennis-m-ritchie/hist.html),
which let commands such as `seq` and `tail` work together.

In 2002, the GNU project [combined Fileutils, Shellutils and Textutils](https://github.com/coreutils/coreutils/blob/master/README-package-renamed-to-coreutils)
into GNU Coreutils. We thank the authors and maintainers of all four projects
for the commands, manuals and tests that guide this implementation.

We also thank the contributors to GNU Gnulib, POSIX, net-tools, .NET and
the operating systems on which these commands run.

## Authors

Managed .NET implementation by Timothy J. Bruce <uniblab@hotmail.com>.

## Copyright

Copyright (c) 2026 Timothy J. Bruce

The original Unix and GNU programs remain the work of their respective
authors and copyright holders. Project names and trademarks belong to
their respective owners.

## License

The `Icod.CoreUtils` distribution and `coreutils` router are licensed under the
[GNU General Public License, version 3 or later](https://github.com/uniblab/Icod.CoreUtils/blob/main/LICENSE)
(`GPL-3.0-or-later`). See individual project and source file notices for
additional terms.