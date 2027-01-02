# Icod.CoreUtils.Shared.Text

Coreutils uses `Icod.CommandFramework.Text` for byte-preserving text units, logical lines, UTF-8 decoding, locale selection, display widths, display columns and tab-stop models.

## Byte classification and case conversion

`PosixByte` reads the C locale from `Icod.Expressions.Locales.Profiles.C` once for each possible byte. It caches simple upper- and lowercase mappings and membership in the `alpha`, `alnum`, `blank`, `space`, `print` and `punct` classes. Bytes above 127 retain their values during case conversion.

Use these lookups when the command operates on individual bytes under C rules. For example, `dd` can convert a block in place without decoding it. The `tr` set parser uses the locale directly for the full set of POSIX class names.

## Coreutils-owned tab-stop grammar

`TabStopParser` parses the GNU tab-list syntax used by commands such as `expand` and `unexpand`. It accepts values separated by commas, spaces, or horizontal tabs and combines repeated specification strings in encounter order.

- One unprefixed value means a globally aligned recurring interval.
- Two or more unprefixed values are explicit stops.
- A final `/N` continues at global multiples of `N`.
- A final `+N` continues at offsets of `N` from the final explicit stop, or from column zero when no explicit stop exists.
- An explicit list without continuation is exhausted after its final stop.
- Empty specifications, redundant separators, prefix-only specifications, and zero-valued prefixed intervals retain the intended GNU compatibility behavior.

The parser returns `TabStopParseResult` and structured `TabStopParseError` values. Successful results contain the reusable `Icod.CommandFramework.Text.TabStopSet` model.
