# Filesystem usage reporting

This directory contains the reusable Batch 47 contracts used by `df` and `du`.

- `UsageSizePolicy` implements GNU block-size environment precedence, integral output units, and human/SI presentation.
- `SystemFileSystemUsageProvider` combines framework filesystem observations with mounted-drive discovery and forwards the framework `FileSystemInformation` inode-pool observations unchanged. Host ABI ownership, including POSIX `statvfs` and explicit Windows unsupported results, remains in `Icod.CommandFramework`.
- `DiskUsageCalculator` uses CommandFramework traversal, allocated-byte metadata and `HardLinkIdentityTracker`. One tracker spans all operands of a `du` invocation. `--count-links` bypasses it. Coreutils determines postorder totals, apparent sizes, inode counts, symbolic-link policy, filesystem boundaries, exclusions and diagnostics.

Command projects retain option parsing, diagnostics, output-column selection, NUL input, and command-specific defaults.
