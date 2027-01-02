# Shared directory-listing engine

This directory owns the Batch 46 implementation shared by `ls`, `dir`, `vdir`, and `dircolors`.

`dircolors` uses CommandFramework to parse command-line options and open a database file or standard input. When shell flags are combined, the final one selects the output syntax. The caller retains ownership of standard input.

## Boundaries

- `DirectoryListingOptions.cs` defines the three executable profiles and their common GNU-style option vocabulary.
- `DirectoryListingEngine.cs` performs metadata-backed observation, ordering, layout, long-format rendering, classification, color application, and recursive traversal with stable-identity cycle protection.
- `LsColors.cs` parses, serializes, and applies reusable `LS_COLORS` indicator and filename-pattern rules.
- `DirColorsDatabase.cs` parses the user-facing color database, evaluates terminal selectors, exposes the built-in database, and emits Bourne- or C-shell setup commands.

CommandFramework parses option tokens and compiles pathname patterns. The listing profiles keep their case-sensitive filters on every host. A hide or ignore pattern must explicitly name a leading period. Color rules can match a leading period with a wildcard, and later rules take precedence.

The engine measures Unicode scalars with the same `UnicodeDisplayWidthProvider` as `wc -L`. Listing layout handles configured tab stops and ignores ANSI color sequences.

## Executable profiles

`ls`, `dir`, and `vdir` contain only command boundaries. `ls` selects terminal-sensitive column or single-column defaults, `dir` selects escaped column output, and `vdir` selects long output. Later command-specific compatibility work should extend the shared parser or engine rather than recreate an independent listing implementation.
