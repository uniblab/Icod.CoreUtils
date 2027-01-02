# NUMFMT(1)

## NAME

**numfmt** — convert numbers to or from human-readable strings

## SYNOPSIS

```text
numfmt [OPTION]... [NUMBER]...
numfmt [OPTION]... < INPUT
```

## DESCRIPTION

`numfmt` implements the GNU Coreutils 9.11 human-readable number converter. It supports SI and IEC input/output scales, exact decimal parsing, configurable rounding, field selection, headers, delimiters, padding, suffixes, custom `%f` formats, grouping, and NUL-delimited records.

Standard input uses line feeds by default and NUL bytes with `-z`. Header lines and converted fields retain their original record boundaries, including a missing final separator.

The implementation is managed and platform-neutral. Windows, Linux, and macOS are the required validation platforms; BSD-family behavior is best effort and should be identical except where host locale data differs.

## FIELDS AND FORMATS

Without a delimiter, `numfmt` counts runs of non-whitespace characters as
fields. It preserves the original whitespace, including tabs and Unicode
spaces, and copies unselected fields unchanged. When a conversion shortens
a field, `numfmt` pads it on the left unless you specify padding or a format.

`--format` accepts one `%f` directive with optional flags (`-`, `0`, `'`),
width and precision. Use `%%` for a literal percent sign. For example,
`numfmt --format='%%%06.1f%%' 12.34` prints `%0012.4%` with the default
rounding mode.

## PATHNAME GLOBBING

`numfmt` does not perform `Icod.CommandFramework` pathname glob expansion. Its operands are numeric data and formatting controls rather than pathname selectors, so `*`, `?`, and `**` are not interpreted as pathname patterns by `numfmt`. An invoking shell or other caller may still expand arguments before the program receives them.

## AUTHORS

GNU `numfmt` was written by Assaf Gordon.

Migrated to .NET by Timothy J. Bruce <uniblab@hotmail.com>.

## COPYRIGHT

Copyright (c) 2026 Timothy J. Bruce

See the repository `LICENSE` file for licensing terms and notices applicable to this project.

## SEE ALSO

`numfmt(1)`, `printf(1)`
