namespace Icod.CoreUtils.Shared.Tests.DirectoryListing;

using Icod.CoreUtils.Shared.DirectoryListing;
using Icod.CoreUtils.Shared.Presentation;
using Icod.Terminal;
using Xunit;

/// <summary>Verifies the shared listing engine through its injectable command boundary.</summary>
public sealed class DirectoryListingCommandTests {
	/// <summary>Verifies that listing filters require an explicit period, including under -A.</summary>
	[Theory]
	[InlineData( "*.txt", ".hidden.txt" )]
	[InlineData( ".*.txt", "visible.txt" )]
	public async Task FiltersRespectLeadingPeriods( string pattern, string remaining ) {
		var root = CreateTemporaryDirectory();
		try {
			await File.WriteAllTextAsync( System.IO.Path.Combine( root, ".hidden.txt" ), "" );
			await File.WriteAllTextAsync( System.IO.Path.Combine( root, "visible.txt" ), "" );
			var output = new StringWriter();
			var error = new StringWriter();
			var status = await DirectoryListingCommand.RunAsync(
				DirectoryListingProfile.Ls,
				"ls",
				new[] { "-1A", "--ignore", pattern, root },
				TextReader.Null,
				output,
				error,
				presentationProvider: CreatePresentationProvider(),
				environmentProvider: new FakeEnvironmentVariableProvider()
			);
			Assert.Equal( 0, status );
			Assert.Equal( string.Empty, error.ToString() );
			Assert.Equal( remaining, Assert.Single( ReadOutputLines( output ) ) );
		} finally {
			Directory.Delete( root, true );
		}
	}

	/// <summary>Verifies that a wide watch and a one-cell name need five columns with the two-cell gutter.</summary>
	[Fact]
	public async Task CountsUnicodeWidthWhenFittingColumns() {
		var root = CreateTemporaryDirectory();
		try {
			await File.WriteAllTextAsync( System.IO.Path.Combine( root, "a" ), "" );
			await File.WriteAllTextAsync( System.IO.Path.Combine( root, "\u231A" ), "" );
			var output = new StringWriter();
			var status = await DirectoryListingCommand.RunAsync(
				DirectoryListingProfile.Ls,
				"ls",
				new[] { "-C", "--quoting-style=literal", root },
				TextReader.Null,
				output,
				TextWriter.Null,
				presentationProvider: CreatePresentationProvider( 4 ),
				environmentProvider: new FakeEnvironmentVariableProvider()
			);
			Assert.Equal( 0, status );
			Assert.Collection( ReadOutputLines( output ), line => Assert.NotEmpty( line ), line => Assert.NotEmpty( line ) );
		} finally {
			Directory.Delete( root, true );
		}
	}

	/// <summary>Verifies a redirected single-column listing uses one shared engine for files and directories.</summary>
	[Fact]
	public async Task ListsDirectoryContentsWithClassification() {
		var root = CreateTemporaryDirectory();
		try {
			File.WriteAllText( System.IO.Path.Combine( root, "beta.txt" ), "beta" );
			File.WriteAllText( System.IO.Path.Combine( root, "alpha.txt" ), "alpha" );
			Directory.CreateDirectory( System.IO.Path.Combine( root, "nested" ) );
			var output = new StringWriter();
			var error = new StringWriter();

			var exitCode = await DirectoryListingCommand.RunAsync(
				DirectoryListingProfile.Ls,
				"ls",
				new[] { "-1F", "--quoting-style=literal", root },
				new StringReader( string.Empty ),
				output,
				error,
				presentationProvider: CreatePresentationProvider(),
				environmentProvider: new FakeEnvironmentVariableProvider()
			);

			Assert.Equal( 0, exitCode );
			Assert.Equal( string.Empty, error.ToString() );
			Assert.Equal(
				new[] { "alpha.txt", "beta.txt", "nested/" },
				ReadOutputLines( output )
			);
		} finally {
			Directory.Delete( root, true );
		}
	}

	/// <summary>Verifies the vdir profile delegates to metadata-backed long output.</summary>
	[Fact]
	public async Task VDirProfileProducesLongMetadataRows() {
		var root = CreateTemporaryDirectory();
		try {
			File.WriteAllText( System.IO.Path.Combine( root, "item.txt" ), "content" );
			var output = new StringWriter();
			var error = new StringWriter();

			var exitCode = await DirectoryListingCommand.RunAsync(
				DirectoryListingProfile.VDir,
				"vdir",
				new[] { "--quoting-style=literal", root },
				new StringReader( string.Empty ),
				output,
				error,
				presentationProvider: CreatePresentationProvider(),
				environmentProvider: new FakeEnvironmentVariableProvider()
			);

			var lines = ReadOutputLines( output );
			Assert.Equal( 0, exitCode );
			Assert.Equal( string.Empty, error.ToString() );
			Assert.Equal( 2, lines.Count );
			Assert.StartsWith( "total ", lines[ 0 ] );
			Assert.EndsWith( " item.txt", lines[ 1 ] );
		} finally {
			Directory.Delete( root, true );
		}
	}

	/// <summary>Verifies recursive headers retain the complete descended pathname.</summary>
	[Fact]
	public async Task RecursiveHeadersUseDescendedPaths() {
		var root = CreateTemporaryDirectory();
		try {
			var nested = Directory.CreateDirectory( System.IO.Path.Combine( root, "nested" ) ).FullName;
			File.WriteAllText( System.IO.Path.Combine( nested, "leaf.txt" ), "leaf" );
			var output = new StringWriter();
			var error = new StringWriter();

			var exitCode = await DirectoryListingCommand.RunAsync(
				DirectoryListingProfile.Ls,
				"ls",
				new[] { "-R1", "--quoting-style=literal", root },
				new StringReader( string.Empty ),
				output,
				error,
				presentationProvider: CreatePresentationProvider(),
				environmentProvider: new FakeEnvironmentVariableProvider()
			);

			var lines = ReadOutputLines( output );
			Assert.Equal( 0, exitCode );
			Assert.Contains( string.Concat( root, ":" ), lines );
			Assert.Contains( string.Concat( nested, ":" ), lines );
			Assert.Equal( string.Empty, error.ToString() );
		} finally {
			Directory.Delete( root, true );
		}
	}

	/// <summary>Verifies ANSI color controls do not consume terminal column width.</summary>
	[Fact]
	public async Task ColorControlsDoNotConsumeColumnWidth() {
		var root = CreateTemporaryDirectory();
		try {
			File.WriteAllText( System.IO.Path.Combine( root, "a" ), "a" );
			File.WriteAllText( System.IO.Path.Combine( root, "b" ), "b" );
			var output = new StringWriter();
			var error = new StringWriter();
			var environment = new FakeEnvironmentVariableProvider(
				new Dictionary<string, string?> { [ "LS_COLORS" ] = "fi=31" }
			);

			var exitCode = await DirectoryListingCommand.RunAsync(
				DirectoryListingProfile.Ls,
				"ls",
				new[] { "-C", "--color=always", "--quoting-style=literal", root },
				new StringReader( string.Empty ),
				output,
				error,
				presentationProvider: CreatePresentationProvider( 4 ),
				environmentProvider: environment
			);

			Assert.Equal( 0, exitCode );
			Assert.Single( ReadOutputLines( output ) );
			Assert.Equal( string.Empty, error.ToString() );
		} finally {
			Directory.Delete( root, true );
		}
	}

	/// <summary>Verifies reverse ordering does not undo directory-first grouping.</summary>
	[Fact]
	public async Task ReverseOrderingPreservesDirectoryFirstGrouping() {
		var root = CreateTemporaryDirectory();
		try {
			Directory.CreateDirectory( System.IO.Path.Combine( root, "nested" ) );
			File.WriteAllText( System.IO.Path.Combine( root, "alpha.txt" ), "alpha" );
			File.WriteAllText( System.IO.Path.Combine( root, "zeta.txt" ), "zeta" );
			var output = new StringWriter();
			var error = new StringWriter();

			var exitCode = await DirectoryListingCommand.RunAsync(
				DirectoryListingProfile.Ls,
				"ls",
				new[] { "-1Fr", "--group-directories-first", "--quoting-style=literal", root },
				new StringReader( string.Empty ),
				output,
				error,
				presentationProvider: CreatePresentationProvider(),
				environmentProvider: new FakeEnvironmentVariableProvider()
			);

			Assert.Equal( 0, exitCode );
			Assert.Equal( new[] { "nested/", "zeta.txt", "alpha.txt" }, ReadOutputLines( output ) );
			Assert.Equal( string.Empty, error.ToString() );
		} finally {
			Directory.Delete( root, true );
		}
	}

	private static string CreateTemporaryDirectory() {
		var path = System.IO.Path.Combine( System.IO.Path.GetTempPath(), ".icod-listing-" + Guid.NewGuid().ToString( "N" ) );
		Directory.CreateDirectory( path );
		return path;
	}

	private static IReadOnlyList<string> ReadOutputLines( StringWriter output ) {
		return output.ToString()
			.Split( new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries );
	}

	private static OutputPresentationProvider CreatePresentationProvider(
		int width = 80
	) {
		return new OutputPresentationProvider(
			new FakeTerminalControlProvider(),
			new FakeEnvironmentVariableProvider(),
			new OutputPresentationOptions {
				FallbackWidth = width
			}
		);
	}

	private sealed class FakeTerminalControlProvider : ITerminalControlProvider {
		/// <inheritdoc/>
		public TerminalControlResult<TerminalEndpointObservation> Observe(
			TerminalEndpoint endpoint
		) {
			ArgumentNullException.ThrowIfNull( endpoint );
			return TerminalControlResult<TerminalEndpointObservation>.Available(
				new TerminalEndpointObservation(
					false,
					null,
					null,
					TerminalControlCapabilities.None
				)
			);
		}

		/// <inheritdoc/>
		public TerminalControlResult<Icod.TermInfo.TerminalSize> GetSize(
			TerminalEndpoint endpoint
		) {
			ArgumentNullException.ThrowIfNull( endpoint );
			return TerminalControlResult<Icod.TermInfo.TerminalSize>.Unsupported( "not used" );
		}

		/// <inheritdoc/>
		public TerminalControlResult<TerminalModeSnapshot> GetMode(
			TerminalEndpoint endpoint
		) {
			ArgumentNullException.ThrowIfNull( endpoint );
			return TerminalControlResult<TerminalModeSnapshot>.Unsupported( "not used" );
		}

		/// <inheritdoc/>
		public TerminalControlMutationResult SetMode(
			TerminalEndpoint endpoint,
			TerminalModeSnapshot mode,
			TerminalModeApplyTiming timing
		) {
			ArgumentNullException.ThrowIfNull( endpoint );
			ArgumentNullException.ThrowIfNull( mode );
			return TerminalControlMutationResult.Unsupported( "not used" );
		}
	}

	private sealed class FakeEnvironmentVariableProvider : IEnvironmentVariableProvider {
		private readonly IReadOnlyDictionary<string, string?> values;

		/// <summary>Initializes an optional dictionary-backed environment provider.</summary>
		/// <param name="values">Environment values.</param>
		public FakeEnvironmentVariableProvider( IReadOnlyDictionary<string, string?>? values = null ) {
			this.values = values ?? new Dictionary<string, string?>();
		}

		/// <inheritdoc/>
		public string? GetValue( string name ) {
			return this.values.TryGetValue( name, out var value ) ? value : null;
		}
	}
}
