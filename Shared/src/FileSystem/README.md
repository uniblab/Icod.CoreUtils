# Shared.FileSystem

`Shared.FileSystem` contains the Coreutils-specific filesystem policy that remains after neutral host-filesystem mechanism moved to `Icod.CommandFramework`. Coreutils-local code now concentrates on GNU copy/move policy, ownership handling, mode parsing, and filesystem-usage reporting. Neutral durable-flush, sparse-allocation, file-clone, traversal, metadata, creation-mask observation, mutation, recursive-mutation, and transactional-replacement mechanisms are consumed from the published framework package.

The `BackupControl` helper maps GNU control words for `cp`, `mv`, `ln` and `install` to framework backup modes. Only `install` accepts unambiguous prefixes and consults `VERSION_CONTROL` for a bare `--backup`. The framework validates the suffix and chooses the backup filename.

The operations layer distinguishes operating-system API availability from the behavior of an individual filesystem or volume. Every operation therefore returns `PlatformOperationResult` rather than silently claiming unsupported semantics. The traversal layer yields caller-independent roots, entries, event phases, identities, boundaries, cycles, and structured errors. The metadata layer enriches those same identities with typed values whose availability is always explicit.

## Framework-owned root filesystem operations

G3J confirms that `FileSystemCapabilities`, `IFileSystemOperations`, and `SystemFileSystemOperations` are neutral framework mechanism. Coreutils consumes those contracts directly from `Icod.CommandFramework.FileSystem`; the duplicate CoreUtils root declarations and their duplicate Shared tests are removed.

| Requirement | API |
|---|---|
| Data-only file flush | `FlushFileAsync(fileOrPath, FileFlushMode.DataOnly)` |
| Data-and-metadata file flush | `FlushFileAsync(fileOrPath, FileFlushMode.DataAndMetadata)` |
| One containing filesystem | `FlushFileSystemAsync(path)` |
| All mounted filesystems | `FlushAllFileSystemsAsync()` |
| Sparse extension | `ExtendSparseAsync(file, newLength)` |
| Allocated logical ranges | `GetAllocatedRangesAsync(...)` |
| Whole-file copy-on-write clone | `CloneFileAsync(source, destination)` |

## Platform profile

| Capability | Windows | Linux | macOS | FreeBSD |
|---|---:|---:|---:|---:|
| Data-only file flush | Unsupported | `fdatasync` | Controlled unsupported result | `fdatasync` |
| Data-and-metadata file flush | `FlushFileBuffers` | `fsync` | `fsync` | `fsync` |
| Containing-filesystem flush | Unsupported | `syncfs` | Unsupported | Unsupported |
| Global flush | Unsupported | `sync` | `sync` | `sync` |
| Sparse extension | `FSCTL_SET_SPARSE` plus length extension | Length extension | Length extension | Length extension |
| Allocated-range query | `FSCTL_QUERY_ALLOCATED_RANGES` | `SEEK_DATA` and `SEEK_HOLE` | Controlled unsupported result | `SEEK_DATA` and `SEEK_HOLE` |
| Whole-file clone | Unsupported | `FICLONE` where the filesystem supports it | Unsupported | Unsupported |

The profile reports the APIs exposed by the host. A particular filesystem, network share, permission set, or file handle may still reject an operation. Such failures are returned with a diagnostic and exception rather than converted to success.

FreeBSD support is a best-effort implementation based on its documented `fdatasync`, `fsync`, `sync`, `SEEK_DATA`, and `SEEK_HOLE` interfaces. It should remain subject to validation on an actual FreeBSD host before Gate B is declared verified there.

## Stream lifetime and cancellation

The caller owns every supplied `FileStream`. It must remain open, and callers must not concurrently dispose it or alter its native position, until the returned operation completes. The system implementation retains native handles while it performs descriptor- or handle-based work and restores the managed stream position after allocated-range queries.

The pathname file-flush overload opens its own native handle. On Unix it follows the GNU `sync` strategy: open read-only and nonblocking, retry write-only, clear nonblocking mode, perform `fdatasync` or `fsync`, and report close failures. On Windows it uses `CreateFileW` with backup semantics so directory handles can be attempted where the filesystem permits them.

Cancellation is cooperative. Tokens are observed before and between native operations. A kernel flush or a Windows filesystem-control request that is already blocking might not be interrupted immediately.

Sparse extension is not transactional. For example, Windows can successfully mark a file sparse before a later length change or flush fails. A failed result therefore does not guarantee that every earlier native side effect was rolled back.

## Command adoption

- `dd conv=fdatasync` maps to `FileFlushMode.DataOnly`.
- `dd conv=fsync` maps to `FileFlushMode.DataAndMetadata`.
- `truncate` uses `ExtendSparseAsync` when increasing a file length and can inspect the returned allocation result.
- `sync FILE...` uses a data-and-metadata file flush for each operand.
- `sync -d FILE...` uses a data-only file flush for each operand.
- `sync -f FILE...` uses a containing-filesystem flush for each operand when available; otherwise it follows GNU Coreutils and makes one global flush request.
- `sync` without operands uses the global flush operation.
- `cp`/`mv` keep GNU reflink selection policy locally and delegate the host clone attempt to `CloneFileAsync`.

Commands should accept `IFileSystemOperations` through an overload or constructor and default to `SystemFileSystemOperations.Instance`. Tests may inject a deterministic implementation without invoking native filesystem APIs.

## Framework-owned read-only traversal

Completion Gate E1 traversal is owned by `Icod.CommandFramework.FileSystem.Traversal`. Coreutils consumes the framework pathname-expansion, stable identity, directory-observation, and traversal contracts directly. G3F1 removes the duplicate local Traversal implementation and tests, so no CoreUtils copy remains.

## Framework-owned authoritative metadata and timestamps

Completion Gate E3 metadata is now owned by `Icod.CommandFramework.FileSystem.Metadata`. Coreutils consumes `IFileSystemMetadataProvider`, `SystemFileSystemMetadataProvider`, `FileSystemMetadata`, `FileSystemInformation`, timestamp-mutation requests, and explicit metadata-availability values from the published framework package. The duplicate local Metadata implementation and its duplicate tests are removed by G3E2.
`SplitOutputGuard` checks each generated `split` and `csplit` output before creation. It uses `RecursivePathSafety` for normalized path comparisons and the framework's traversal provider for link identities. A different spelling or hard link to the input must never allow the command to truncate it.

## Framework-owned single-path mutation

Completion Gate E4 mutation is owned by `Icod.CommandFramework.FileSystem.Mutation`. Coreutils consumes the framework race-aware single-path creation, linking, removal, mode mutation, UID/GID mutation, capability reporting, and identity-precondition contracts directly. G3G2 removes the duplicate local Mutation implementation and its duplicate Shared tests.
## Framework-owned recursive mutation and copying

Completion Gate E5 recursive mutation is owned by `Icod.CommandFramework.FileSystem.RecursiveMutation`. Coreutils consumes the framework traversal planning, preserve-root and containment checks, hard-link identity tracking, sparse copying, metadata-preservation plans, and rollback journal directly. G3H2 removes the duplicate local RecursiveMutation implementation and tests.
## Framework-owned transactional replacement

Completion Gate E6 transactional replacement is owned by `Icod.CommandFramework.FileSystem.TransactionalReplacement`. Coreutils consumes the framework staging, pathname revalidation, backup-name generation, recovery-unit, commit, rollback, cleanup, durability, and partial-commit contracts directly. G3I2 removes the duplicate local TransactionalReplacement implementation and tests. Commands retain GNU-visible prompting, force/update, and multi-file policy.
## Ownership mutation

Batch 42 extends the E4 provider with explicit UID/GID mutation and ownership-aware `--from` preconditions, and adds `Icod.CoreUtils.Shared.FileSystem.Ownership` for GNU name/ID resolution plus the common `chown`/`chgrp` recursive policy. Recursive directory mutation is applied in postorder, and traversal-link policy remains independent of terminal dereferencing. Windows reports POSIX ownership mutation as unsupported rather than approximating it with ACLs or file attributes. See [`Ownership/README.md`](Ownership/README.md).
