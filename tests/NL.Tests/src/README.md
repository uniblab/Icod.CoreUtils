# nl tests

- `CommandTests.cs` verifies that pattern styles bind to `Icod.Expressions` and covers defaults, signed arithmetic, field formats, blank grouping, GNU BRE styles, diagnostics, cancellation, and the synchronous wrapper.
- `SectionAndStylesTests.cs` covers delimiters, section resets, continuous numbering and independent header, body and footer patterns, including BRE intervals and backreferences.
- `BinaryAndOperandTests.cs` covers byte preservation during pattern searches, including malformed UTF-8 and NUL, missing final line feeds, multiple files as one document, missing operands, repeated standard input, deferred overflow, stream ownership, and controlled read and output failures.
- `OptionEdgeTests.cs` covers GNU numeric grammar, last-option precedence, simple-style suffixes, empty BRE matching, blank grouping across sections, and locale-sensitive character classes and delimiter lengths.
- `AssemblyInfo.cs` disables test parallelization because locale environment variables are process-wide.
