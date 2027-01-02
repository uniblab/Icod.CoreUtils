# EXPR(1)

## NAME

**expr** — evaluate expressions

## SYNOPSIS

```text
expr EXPRESSION
expr OPTION
```

## DESCRIPTION

`Icod.CoreUtils.Expr` is a managed .NET implementation of GNU Coreutils `expr(1)`, modeled on GNU Coreutils 9.11.

Each expression token is a separate command-line argument. Supported operations include logical selection, numeric or lexical comparison, integer arithmetic, anchored basic-regular-expression matching, string length, substring extraction, character indexing, unary `+` quoting, and parenthesized expressions.

## EXPRESSIONS

```text
ARG1 | ARG2
ARG1 & ARG2
ARG1 < ARG2     ARG1 <= ARG2    ARG1 = ARG2
ARG1 != ARG2    ARG1 >= ARG2    ARG1 > ARG2
ARG1 + ARG2     ARG1 - ARG2
ARG1 * ARG2     ARG1 / ARG2     ARG1 % ARG2
STRING : REGEXP
match STRING REGEXP
substr STRING POS LENGTH
index STRING CHARS
length STRING
+ TOKEN
( EXPRESSION )
```

A leading `--` ends option interpretation. `--help` and `--version` are recognized when they are the sole argument.

## EXIT STATUS

```text
0    EXPRESSION is neither null nor zero.
1    EXPRESSION evaluates to null or zero.
2    EXPRESSION is syntactically or semantically invalid.
3    An internal or operational error occurred.
130  The operation was cancelled.
```

## PLATFORM NOTES

The `:` and `match` operators use GNU basic regular expressions from `Icod.Expressions` 1.0.1. The expression locale provider supplies lexical comparison and logical-character operations.

## IN-PROCESS CALLERS

Starting with CoreUtils 2.0.0-alpha.1, the `Command.RunAsync` overload that accepts an `IRegularExpressionProvider` uses the interface from `Icod.Expressions`. The namespace is unchanged, but the assembly identity has changed. Rebuild callers of this overload and any custom providers against the new interface.

When referencing both packages, use an assembly alias for `Icod.Expressions`. CommandFramework 3.0.0 removed its regex engine, but the two assemblies still share names for the text decoding mode and invalid-encoding policy.

```xml
<ItemGroup>
  <PackageReference Include="Icod.Expressions" Version="1.0.1" Aliases="Expressions" />
</ItemGroup>
```

In C# files that use the provider, place the alias before the namespace and import the regex types through it.

```csharp
extern alias Expressions;

using Expressions::Icod.CommandFramework.RegularExpressions;
```

## PATHNAME GLOBBING

`expr` does not perform `Icod.CommandFramework` pathname glob expansion. Its operands form an expression grammar in which tokens such as `*` can be operators or data; expanding pathname patterns internally would change the expression being evaluated. An invoking shell or other caller may still expand arguments before the program receives them.

## AUTHORS

GNU `expr` was written by Mike Parker, James Youngman, and Paul Eggert.

Migrated to .NET by Timothy J. Bruce <uniblab@hotmail.com>.

## COPYRIGHT

Copyright (c) 2026 Timothy J. Bruce

See the repository `LICENSE` file for licensing terms and notices applicable to this project.

## SEE ALSO

`expr(1)`, `test(1)`, `printf(1)`
