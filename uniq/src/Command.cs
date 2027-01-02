// Original behavior/reference: GNU coreutils
// Ported to .NET by Timothy J. Bruce <uniblab@hotmail.com>

namespace Icod.CoreUtils.Uniq;

using System.Buffers;
using System.Globalization;
using System.Text;
using Icod.CommandFramework.CommandLine;
using Icod.CommandFramework.Diagnostics;
using Icod.CommandFramework.IO;
using Icod.CoreUtils.Shared.Ordering;
using Icod.CoreUtils.Shared.Text;
using Icod.CommandFramework.Records;
using Icod.CommandFramework.Temporary;

/// <summary>Implements GNU-compatible adjacent-record filtering and grouping.</summary>
public static class Command {
	private const string VersionText = "uniq (Icod.CoreUtils) 1.0";
	private static readonly UTF8Encoding Utf8 = new( false, false );

	/// <summary>Runs <c>uniq</c> synchronously with optional injected text streams.</summary>
	/// <param name="args">The command-line arguments.</param>
	/// <param name="standardInput">The standard-input reader.</param>
	/// <param name="standardOutput">The standard-output writer.</param>
	/// <param name="standardError">The standard-error writer.</param>
	/// <returns>The command exit status.</returns>
	public static int Run(
		string[] args,
		TextReader? standardInput = null,
		TextWriter? standardOutput = null,
		TextWriter? standardError = null
	) => RunAsync( args, standardInput, standardOutput, standardError ).GetAwaiter().GetResult();

	/// <summary>Runs <c>uniq</c> asynchronously with optional injected text streams.</summary>
	/// <param name="args">The command-line arguments.</param>
	/// <param name="standardInput">The standard-input reader.</param>
	/// <param name="standardOutput">The standard-output writer.</param>
	/// <param name="standardError">The standard-error writer.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>A task whose result is the command exit status.</returns>
	public static async Task<int> RunAsync(
		string[] args,
		TextReader? standardInput = null,
		TextWriter? standardOutput = null,
		TextWriter? standardError = null,
		CancellationToken cancellationToken = default
	) {
		standardInput ??= Console.In;
		standardOutput ??= Console.Out;
		standardError ??= Console.Error;
		using var inputAdapter = new TextReaderStream( standardInput, leaveOpen: true );
		return await RunAsync(
			args,
			new CommandContext(
				"uniq",
				standardInput,
				standardOutput,
				standardError,
				inputAdapter,
				null,
				null,
				cancellationToken
			)
		).ConfigureAwait( false );
	}

	/// <summary>Runs <c>uniq</c> asynchronously against a command context.</summary>
	/// <param name="args">The command-line arguments.</param>
	/// <param name="context">The command context.</param>
	/// <returns>A task whose result is the command exit status.</returns>
	public static async Task<int> RunAsync( string[] args, CommandContext context ) {
		ArgumentNullException.ThrowIfNull( args );
		ArgumentNullException.ThrowIfNull( context );
		try {
			var parsed = CreateParser().Parse( args );
			if ( !parsed.IsSuccess ) {
				await context.StandardError.WriteLineAsync(
					OptionDiagnosticFormatter.Format( context.ProgramName, parsed.Errors[0] ).AsMemory(),
					context.CancellationToken
				).ConfigureAwait( false );
				return CommandExitCodes.Failure;
			}
			if ( parsed.HasOption( "help" ) ) {
				await WriteHelpAsync( context ).ConfigureAwait( false );
				return CommandExitCodes.Success;
			}
			if ( parsed.HasOption( "version" ) ) {
				await context.StandardOutput.WriteLineAsync( VersionText.AsMemory(), context.CancellationToken ).ConfigureAwait( false );
				return CommandExitCodes.Success;
			}
			if ( !TryCreateOptions( parsed, out var options, out var error ) ) {
				await context.Diagnostics.ErrorAsync( error!, context.CancellationToken ).ConfigureAwait( false );
				return CommandExitCodes.Failure;
			}
			return await ExecuteAsync( options!, context ).ConfigureAwait( false );
		} catch ( OperationCanceledException ) {
			return CommandExitCodes.Canceled;
		} catch ( Exception exception ) when (
			exception is IOException
			or UnauthorizedAccessException
			or InvalidOperationException
			or ArgumentException
			or NotSupportedException
			or OverflowException
		) {
			try {
				await context.Diagnostics.ErrorAsync( exception.Message, CancellationToken.None ).ConfigureAwait( false );
			} catch {
				// A diagnostic failure must not replace the conventional command status.
			}
			return CommandExitCodes.Failure;
		}
	}

	private static OptionParser CreateParser() => new(
		new[] {
			new OptionDefinition( "count", 'c', new[] { "count" } ),
			new OptionDefinition( "repeated", 'd', new[] { "repeated" } ),
			new OptionDefinition( "all-repeated", 'D', new[] { "all-repeated" }, OptionValueArity.Optional ),
			new OptionDefinition( "skip-fields", 'f', new[] { "skip-fields" }, OptionValueArity.Required ),
			new OptionDefinition( "group", null, new[] { "group" }, OptionValueArity.Optional ),
			new OptionDefinition( "ignore-case", 'i', new[] { "ignore-case" } ),
			new OptionDefinition( "skip-chars", 's', new[] { "skip-chars" }, OptionValueArity.Required ),
			new OptionDefinition( "unique", 'u', new[] { "unique" } ),
			new OptionDefinition( "check-chars", 'w', new[] { "check-chars" }, OptionValueArity.Required ),
			new OptionDefinition( "zero-terminated", 'z', new[] { "zero-terminated" } ),
			new OptionDefinition( "help", null, new[] { "help" } ),
			new OptionDefinition( "version", null, new[] { "version" } )
		},
		new OptionParserSettings {
			AllowLongOptionAbbreviations = true,
			Ordering = OptionOrdering.Permute
		}
	);

	private static bool TryCreateOptions(
		OptionParseResult parsed,
		out UniqOptions? options,
		out string? error
	) {
		options = null;
		error = null;
		if ( 2 < parsed.Operands.Count ) {
			error = string.Concat( "extra operand '", parsed.Operands[2], "'" );
			return false;
		}
		if ( !TryGetRepeatedNonnegativeValue( parsed, "skip-fields", out var skipFields, out error )
			|| !TryGetRepeatedNonnegativeValue( parsed, "skip-chars", out var skipChars, out error )
			|| !TryGetOptionalNonnegativeValue( parsed, "check-chars", out var checkChars, out error ) ) {
			return false;
		}
		var count = false;
		var outputUnique = true;
		var outputFirstRepeated = true;
		var outputLaterRepeated = false;
		var repeatedMethod = DelimiterMethod.None;
		var group = false;
		var groupMethod = DelimiterMethod.Separate;
		var hasGroupConflict = false;
		foreach ( var occurrence in parsed.Options ) {
			switch ( occurrence.Definition.Key ) {
				case "count":
					count = true;
					hasGroupConflict = true;
					break;
				case "repeated":
					outputUnique = false;
					hasGroupConflict = true;
					break;
				case "all-repeated":
					outputUnique = false;
					outputLaterRepeated = true;
					hasGroupConflict = true;
					if ( !TryParseDelimiterMethod(
						occurrence.Value,
						allowAppendAndBoth: false,
						out repeatedMethod,
						out error
					) ) {
						return false;
					}
					break;
				case "unique":
					outputFirstRepeated = false;
					hasGroupConflict = true;
					break;
				case "group":
					group = true;
					if ( !TryParseDelimiterMethod(
						occurrence.Value ?? "separate",
						allowAppendAndBoth: true,
						out groupMethod,
						out error
					) ) {
						return false;
					}
					break;
			}
		}
		if ( group && hasGroupConflict ) {
			error = "--group is incompatible with --count, --repeated, --all-repeated, and --unique";
			return false;
		}
		if ( count && outputLaterRepeated ) {
			error = "printing all duplicated records and repeat counts is meaningless";
			return false;
		}
		options = new UniqOptions {
			InputPath = 0 == parsed.Operands.Count ? "-" : parsed.Operands[0],
			OutputPath = 2 > parsed.Operands.Count ? null : parsed.Operands[1],
			Count = count,
			OutputUnique = outputUnique,
			OutputFirstRepeated = outputFirstRepeated,
			OutputLaterRepeated = outputLaterRepeated,
			RepeatedMethod = repeatedMethod,
			Group = group,
			GroupMethod = groupMethod,
			IgnoreCase = parsed.HasOption( "ignore-case" ),
			SkipFields = skipFields,
			SkipChars = skipChars,
			CheckChars = checkChars,
			RecordSeparator = parsed.HasOption( "zero-terminated" ) ? RecordSeparator.Null : RecordSeparator.LineFeed
		};
		return true;
	}

	private static async Task<int> ExecuteAsync( UniqOptions options, CommandContext context ) {
		var profile = CollationEnvironment.ResolveCharacterProfile();
		options.BytewiseCharacters = profile.IsBytewise;
		if ( options.IgnoreCase ) {
			options.CaseComparer = new ByteCollationComparer( new SystemCollationProvider( profile ), ignoreCase: true );
		}
		var inputPath = await Icod.CoreUtils.Shared.FileSystem.Traversal.PathnameOperandExpander.ExpandSingularAsync(
			options.InputPath,
			cancellationToken: context.CancellationToken
		).ConfigureAwait( false );
		var outputIsStandard = string.IsNullOrEmpty( options.OutputPath ) || options.OutputPath == "-";
		var aliasesInput = !outputIsStandard
			&& inputPath != "-"
			&& string.Equals(
				System.IO.Path.GetFullPath( inputPath ),
				System.IO.Path.GetFullPath( options.OutputPath! ),
				OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal
			);
		if ( aliasesInput ) {
			await using var workspace = TemporaryWorkspace.Create( cancellationToken: context.CancellationToken );
			var spoolPath = workspace.CreateFile( "uniq-XXXXXXXX.tmp", context.CancellationToken );
			await using ( var source = InputSource.OpenBinary( InputOperand.Create( inputPath ), context ) ) {
				await ProcessToFileAsync( options, context, source.BinaryStream!, spoolPath ).ConfigureAwait( false );
			}
			File.Copy( spoolPath, options.OutputPath!, overwrite: true );
			return CommandExitCodes.Success;
		}
		await using var input = InputSource.OpenBinary( InputOperand.Create( inputPath ), context );
		if ( outputIsStandard ) {
			await using var destination = new ByteOutputStream( context.StandardOutput, context.StandardOutputStream );
			await ProcessAsync( options, context, input.BinaryStream!, destination ).ConfigureAwait( false );
			await destination.CompleteAsync( context.CancellationToken ).ConfigureAwait( false );
			return CommandExitCodes.Success;
		}
		await ProcessToFileAsync(
			options,
			context,
			input.BinaryStream!,
			options.OutputPath!
		).ConfigureAwait( false );
		return CommandExitCodes.Success;
	}

	private static async Task ProcessToFileAsync(
		UniqOptions options,
		CommandContext context,
		Stream source,
		string outputPath
	) {
		await using var destination = new FileStream(
			outputPath,
			FileMode.Create,
			FileAccess.Write,
			FileShare.Read,
			StreamOperations.DefaultBufferSize,
			FileOptions.Asynchronous | FileOptions.SequentialScan
		);
		await ProcessAsync( options, context, source, destination ).ConfigureAwait( false );
		await destination.FlushAsync( context.CancellationToken ).ConfigureAwait( false );
	}

	private static async Task ProcessAsync(
		UniqOptions options,
		CommandContext context,
		Stream source,
		Stream destination
	) {
		using var reader = new ByteRecordReader( source, options.RecordSeparator );
		var writer = new DelimitedByteRecordWriter( destination, options.RecordSeparator );
		if ( options.Group ) {
			await ProcessGroupsAsync( reader, writer, options, context ).ConfigureAwait( false );
		} else if ( options.OutputLaterRepeated ) {
			await ProcessRepeatedRecordsAsync( reader, writer, options, context ).ConfigureAwait( false );
		} else {
			await ProcessSummariesAsync( reader, writer, options, context ).ConfigureAwait( false );
		}
		await writer.FlushAsync( context.CancellationToken ).ConfigureAwait( false );
	}

	private static async Task ProcessSummariesAsync(
		ByteRecordReader reader,
		DelimitedByteRecordWriter writer,
		UniqOptions options,
		CommandContext context
	) {
		var first = await reader.ReadAsync( context.CancellationToken ).ConfigureAwait( false );
		if ( null == first ) {
			return;
		}
		var representative = first;
		ulong count = 1;
		while ( true ) {
			var next = await reader.ReadAsync( context.CancellationToken ).ConfigureAwait( false );
			if ( null != next && AreEqual( representative, next, options ) ) {
				count++;
				continue;
			}
			if ( ( 1 == count && options.OutputUnique ) || ( 1 < count && options.OutputFirstRepeated ) ) {
				await WriteSelectedAsync( writer, representative, count, options.Count, context.CancellationToken ).ConfigureAwait( false );
			}
			if ( null == next ) {
				break;
			}
			representative = next;
			count = 1;
		}
	}

	private static async Task ProcessRepeatedRecordsAsync(
		ByteRecordReader reader,
		DelimitedByteRecordWriter writer,
		UniqOptions options,
		CommandContext context
	) {
		var current = await reader.ReadAsync( context.CancellationToken ).ConfigureAwait( false );
		if ( null == current ) {
			return;
		}
		var duplicateGroup = false;
		var wroteDuplicateGroup = false;
		while ( true ) {
			var next = await reader.ReadAsync( context.CancellationToken ).ConfigureAwait( false );
			if ( null != next && AreEqual( current, next, options ) ) {
				if ( !duplicateGroup ) {
					if (
						options.RepeatedMethod == DelimiterMethod.Prepend
						|| ( options.RepeatedMethod == DelimiterMethod.Separate && wroteDuplicateGroup )
					) {
						await writer.WriteSeparatorAsync( context.CancellationToken ).ConfigureAwait( false );
					}
					duplicateGroup = true;
				}
				await writer.WriteRecordAsync( current.Content, terminate: true, context.CancellationToken ).ConfigureAwait( false );
				current = next;
				continue;
			}
			if ( duplicateGroup ) {
				if ( options.OutputFirstRepeated ) {
					await writer.WriteRecordAsync( current.Content, terminate: true, context.CancellationToken ).ConfigureAwait( false );
				}
				wroteDuplicateGroup = true;
			}
			if ( null == next ) {
				break;
			}
			current = next;
			duplicateGroup = false;
		}
	}

	private static async Task ProcessGroupsAsync(
		ByteRecordReader reader,
		DelimitedByteRecordWriter writer,
		UniqOptions options,
		CommandContext context
	) {
		var current = await reader.ReadAsync( context.CancellationToken ).ConfigureAwait( false );
		if ( null == current ) {
			return;
		}
		await WriteGroupStartAsync( writer, options.GroupMethod, firstGroup: true, context.CancellationToken ).ConfigureAwait( false );
		await writer.WriteRecordAsync( current.Content, terminate: true, context.CancellationToken ).ConfigureAwait( false );
		while ( true ) {
			var next = await reader.ReadAsync( context.CancellationToken ).ConfigureAwait( false );
			if ( null == next ) {
				await WriteGroupEndAsync( writer, options.GroupMethod, context.CancellationToken ).ConfigureAwait( false );
				break;
			}
			if ( !AreEqual( current, next, options ) ) {
				await WriteGroupBoundaryAsync( writer, options.GroupMethod, context.CancellationToken ).ConfigureAwait( false );
			}
			await writer.WriteRecordAsync( next.Content, terminate: true, context.CancellationToken ).ConfigureAwait( false );
			current = next;
		}
	}

	private static async ValueTask WriteSelectedAsync(
		DelimitedByteRecordWriter writer,
		ByteRecord record,
		ulong count,
		bool includeCount,
		CancellationToken cancellationToken
	) {
		if ( includeCount ) {
			var prefix = string.Concat( count.ToString( CultureInfo.InvariantCulture ).PadLeft( 7 ), " " );
			await writer.WriteContentAsync( Utf8.GetBytes( prefix ), cancellationToken ).ConfigureAwait( false );
		}
		await writer.WriteRecordAsync( record.Content, terminate: true, cancellationToken ).ConfigureAwait( false );
	}

	private static bool AreEqual(
		ByteRecord first,
		ByteRecord second,
		UniqOptions options
	) {
		var left = ComparisonSlice( first.Content, options );
		var right = ComparisonSlice( second.Content, options );
		if ( left.Length != right.Length ) {
			return false;
		}
		return options.CaseComparer is null
			? left.Span.SequenceEqual( right.Span )
			: 0 == options.CaseComparer.Compare( left, right );
	}

	private static ReadOnlyMemory<byte> ComparisonSlice(
		ReadOnlyMemory<byte> content,
		UniqOptions options
	) {
		var bytes = content.Span;
		var index = 0;
		var bytewiseCharacters = options.BytewiseCharacters;
		for ( long field = 0; field < options.SkipFields && index < bytes.Length; field++ ) {
			while ( index < bytes.Length && IsBlankAt( bytes, index, bytewiseCharacters, out var consumed ) ) {
				index += consumed;
			}
			while ( index < bytes.Length && !IsBlankAt( bytes, index, bytewiseCharacters, out var consumed ) ) {
				index += consumed;
			}
		}
		index = AdvanceCharacters( bytes, index, options.SkipChars, bytewiseCharacters );
		var end = options.CheckChars.HasValue
			? AdvanceCharacters( bytes, index, options.CheckChars.Value, bytewiseCharacters )
			: bytes.Length;
		return content.Slice( index, end - index );
	}

	private static int AdvanceCharacters(
		ReadOnlySpan<byte> bytes,
		int index,
		long count,
		bool bytewise
	) {
		if ( bytewise ) {
			return (int)Math.Min( bytes.Length, (long)index + count );
		}
		while ( 0 < count && index < bytes.Length ) {
			_ = Rune.DecodeFromUtf8( bytes[index..], out _, out var consumed );
			index += 0 < consumed ? consumed : 1;
			count--;
		}
		return index;
	}

	private static bool IsBlankAt(
		ReadOnlySpan<byte> bytes,
		int index,
		bool bytewise,
		out int consumed
	) {
		if ( bytewise ) {
			consumed = 1;
			return PosixByte.IsBlank( bytes[ index ] );
		}
		var status = Rune.DecodeFromUtf8( bytes[index..], out var rune, out consumed );
		if ( status != OperationStatus.Done ) {
			consumed = 1;
			return PosixByte.IsBlank( bytes[ index ] );
		}
		return Rune.IsWhiteSpace( rune );
	}

	private static async ValueTask WriteGroupStartAsync(
		DelimitedByteRecordWriter writer,
		DelimiterMethod method,
		bool firstGroup,
		CancellationToken cancellationToken
	) {
		if ( method is DelimiterMethod.Prepend or DelimiterMethod.Both ) {
			await writer.WriteSeparatorAsync( cancellationToken ).ConfigureAwait( false );
		} else if ( !firstGroup && method == DelimiterMethod.Separate ) {
			await writer.WriteSeparatorAsync( cancellationToken ).ConfigureAwait( false );
		}
	}

	private static async ValueTask WriteGroupBoundaryAsync(
		DelimitedByteRecordWriter writer,
		DelimiterMethod method,
		CancellationToken cancellationToken
	) {
		if ( method != DelimiterMethod.None ) {
			await writer.WriteSeparatorAsync( cancellationToken ).ConfigureAwait( false );
		}
	}

	private static async ValueTask WriteGroupEndAsync(
		DelimitedByteRecordWriter writer,
		DelimiterMethod method,
		CancellationToken cancellationToken
	) {
		if ( method is DelimiterMethod.Append or DelimiterMethod.Both ) {
			await writer.WriteSeparatorAsync( cancellationToken ).ConfigureAwait( false );
		}
	}

	private static bool TryGetRepeatedNonnegativeValue(
		OptionParseResult parsed,
		string key,
		out long value,
		out string? error
	) {
		value = 0;
		error = null;
		var values = parsed.GetOccurrences( key ).Select( occurrence => occurrence.Value ?? string.Empty ).ToArray();
		foreach ( var text in values ) {
			if ( !long.TryParse( text, NumberStyles.None, CultureInfo.InvariantCulture, out var current ) || 0 > current ) {
				error = string.Concat( "invalid number of fields or characters: '", text, "'" );
				return false;
			}
			value = current;
		}
		return true;
	}

	private static bool TryGetOptionalNonnegativeValue(
		OptionParseResult parsed,
		string key,
		out long? value,
		out string? error
	) {
		value = null;
		error = null;
		var values = parsed.GetOccurrences( key ).Select( occurrence => occurrence.Value ?? string.Empty ).ToArray();
		foreach ( var text in values ) {
			if ( !long.TryParse( text, NumberStyles.None, CultureInfo.InvariantCulture, out var current ) || 0 > current ) {
				error = string.Concat( "invalid number of fields or characters: '", text, "'" );
				return false;
			}
			value = current;
		}
		return true;
	}

	private static bool TryParseDelimiterMethod(
		string? value,
		bool allowAppendAndBoth,
		out DelimiterMethod method,
		out string? error
	) {
		error = null;
		if ( null == value || ( !allowAppendAndBoth && value == "none" ) ) {
			method = DelimiterMethod.None;
			return true;
		}
		if ( value == "prepend" ) {
			method = DelimiterMethod.Prepend;
			return true;
		}
		if ( value == "separate" ) {
			method = DelimiterMethod.Separate;
			return true;
		}
		if ( allowAppendAndBoth && value == "append" ) {
			method = DelimiterMethod.Append;
			return true;
		}
		if ( allowAppendAndBoth && value == "both" ) {
			method = DelimiterMethod.Both;
			return true;
		}
		method = DelimiterMethod.None;
		error = string.Concat( "invalid delimiter method: '", value, "'" );
		return false;
	}

	private static async Task WriteHelpAsync( CommandContext context ) {
		const string help = """
Usage: uniq [OPTION]... [INPUT [OUTPUT]]
Filter adjacent matching records from INPUT, writing to OUTPUT.

  -c, --count             prefix records by the number of occurrences
  -d, --repeated          only print duplicate groups
  -D, --all-repeated[=METHOD]  print every record in duplicate groups
  -f, --skip-fields=N     avoid comparing the first N fields
      --group[=METHOD]    show all records, separating groups
  -i, --ignore-case       ignore differences in case
  -s, --skip-chars=N      avoid comparing the first N characters
  -u, --unique            only print unique groups
  -w, --check-chars=N     compare no more than N characters
  -z, --zero-terminated   end records with NUL instead of newline
      --help              display this help and exit
      --version           output version information and exit
""";
		await context.StandardOutput.WriteAsync( help.AsMemory(), context.CancellationToken ).ConfigureAwait( false );
	}

	private sealed class UniqOptions {
		/// <summary>Initializes a mutable set of parsed command options.</summary>
		public UniqOptions() {
		}

		/// <summary>Gets the input path.</summary>
		public string InputPath { get; init; } = string.Empty;
		/// <summary>Gets the output path, or <see langword="null"/> for standard output.</summary>
		public string? OutputPath { get; init; }
		/// <summary>Gets whether occurrence counts are prefixed to selected records.</summary>
		public bool Count { get; init; }
		/// <summary>Gets whether unique groups are emitted.</summary>
		public bool OutputUnique { get; init; }
		/// <summary>Gets whether the first record of repeated groups is emitted.</summary>
		public bool OutputFirstRepeated { get; init; }
		/// <summary>Gets whether later records of repeated groups are emitted.</summary>
		public bool OutputLaterRepeated { get; init; }
		/// <summary>Gets the delimiter method used with all-repeated output.</summary>
		public DelimiterMethod RepeatedMethod { get; init; }
		/// <summary>Gets whether every group is emitted with group delimiters.</summary>
		public bool Group { get; init; }
		/// <summary>Gets the delimiter method used with group output.</summary>
		public DelimiterMethod GroupMethod { get; init; }
		/// <summary>Gets whether case differences are ignored.</summary>
		public bool IgnoreCase { get; init; }
		/// <summary>Gets or sets whether character operations use raw bytes.</summary>
		public bool BytewiseCharacters { get; set; }
		/// <summary>Gets or sets the locale-aware comparer used by -i.</summary>
		public ByteCollationComparer? CaseComparer { get; set; }
		/// <summary>Gets the number of leading fields excluded from comparison.</summary>
		public long SkipFields { get; init; }
		/// <summary>Gets the number of leading characters excluded from comparison.</summary>
		public long SkipChars { get; init; }
		/// <summary>Gets the maximum number of characters compared, when specified.</summary>
		public long? CheckChars { get; init; }
		/// <summary>Gets the input and output record separator.</summary>
		public RecordSeparator RecordSeparator { get; init; }
	}

	private enum DelimiterMethod {
		None,
		Prepend,
		Append,
		Separate,
		Both
	}

}
