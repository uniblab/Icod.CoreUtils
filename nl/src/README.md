# nl source

The `Icod.Expressions` and `Icod.CommandFramework` assemblies both define types in
`Icod.CommandFramework.RegularExpressions`. The `Expressions` assembly alias selects
the GNU Basic provider and compiled pattern from `Icod.Expressions`. The command
keeps the `GnuExprCompatibility` preset and chooses C/POSIX or Unicode character
classes according to the active locale. CommandFramework provides the option
parser, diagnostics, I/O and text decoding.

- `Command.cs` owns option parsing, style compilation, numeric validation, diagnostics, usage/help/version output, and command exit status.
- `NlOptions.cs` contains the validated invocation model and section-style selection.
- `NlSection.cs` identifies logical-page sections.
- `NlSectionDelimiter.cs` parses and recognizes default, multibyte, disabled, and extended delimiters.
- `NlNumberingStyleKind.cs` and `NlNumberingStyle.cs` model all, nonempty, none, and GNU BRE pattern styles.
- `NlNumberFormat.cs` models left, right, and right-zero number fields.
- `NlProcessor.cs` owns persistent document state, operand iteration, numbering decisions, overflow, and exact-byte output.
