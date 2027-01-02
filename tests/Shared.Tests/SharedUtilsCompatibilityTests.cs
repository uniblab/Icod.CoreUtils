namespace Icod.CoreUtils.Shared.Tests;

using Icod.CommandFramework.CommandLine;
using Icod.CommandFramework.Diagnostics;
using Icod.CoreUtils.Shared;
using Xunit;

public sealed class SharedUtilsCompatibilityTests {

	[Fact]
	public async Task FailureReportingSurvivesCancellationAndClosedErrorOutput() {
		using var error = new StringWriter();
		var context = new CommandContext(
			"example", TextReader.Null, TextWriter.Null, error, cancellationToken: new CancellationToken( true )
		);

		await SharedUtils.ReportFailureAsync( context, "failed" );
		Assert.Equal( string.Concat( "example: failed", Environment.NewLine ), error.ToString() );
		error.Close();
		await SharedUtils.ReportFailureAsync( context, "second failure" );
	}

	[Fact]
	public void InformationalOptionsRespectErrorsValuesAndTheChildCommand() {
		var parser = new OptionParser(
			[
				new OptionDefinition( "name", 'n', [ "name" ], OptionValueArity.Required ),
				new OptionDefinition( "help", null, [ "help" ] ),
				new OptionDefinition( "version", null, [ "version" ] )
			],
			new OptionParserSettings { Ordering = OptionOrdering.RequireOrder }
		);

		Assert.Equal( "help", SharedUtils.GetInformationalOption( parser.Parse( [ "--help", "--unknown" ] ) ) );
		Assert.Null( SharedUtils.GetInformationalOption( parser.Parse( [ "--unknown", "--help" ] ) ) );
		Assert.Equal( "version", SharedUtils.GetInformationalOption( parser.Parse( [ "-n", "--help", "--version" ] ) ) );
		Assert.Null( SharedUtils.GetInformationalOption( parser.Parse( [ "child", "--version" ] ) ) );
		Assert.Null( SharedUtils.GetInformationalOption( parser.Parse( [ "--", "--help" ] ) ) );
	}

	[Fact]
	public void BasenamePreservesLegacyBehavior() {
		Assert.Equal( ".", SharedUtils.Basename( string.Empty ) );
		Assert.Equal(
			System.IO.Path.DirectorySeparatorChar.ToString(),
			SharedUtils.Basename(
				System.IO.Path.DirectorySeparatorChar.ToString()
			)
		);
		Assert.Equal(
			"file.txt",
			SharedUtils.Basename(
				System.IO.Path.Combine( "directory", "file.txt" )
			)
		);
	}

	[Fact]
	public void LegacyParseOptionsRetainsExistingContract() {
		var result = SharedUtils.ParseOptions(
			new string[ 4 ] { "-ab", "-n10", "file", "other" },
			"abn:"
		);

		Assert.Contains( 'a', result.flags );
		Assert.Contains( 'b', result.flags );
		Assert.Equal( "10", result.optionValues[ 'n' ] );
		Assert.Equal( new string[ 2 ] { "file", "other" }, result.rest );
	}

	[Fact]
	public void LegacyOptionsPreserveUnknownFlagsAndMissingValues() {
		var result = SharedUtils.ParseOptions( [ "--ax", "-n10", "-n" ], "an:" );
		Assert.True( result.flags.SetEquals( [ '-', 'a', 'x' ] ) );
		Assert.Null( result.optionValues[ 'n' ] );
		Assert.Empty( result.rest );
	}

	[Fact]
	public void LegacyOptionsStopAtTheFirstOperandAndDoNotRewriteValues() {
		var result = SharedUtils.ParseOptions( [ "-n", "--value", "file", "-a", "--" ], "an:" );
		Assert.Empty( result.flags );
		Assert.Equal( "--value", result.optionValues[ 'n' ] );
		Assert.Equal( new[] { "file", "-a", "--" }, result.rest );
	}

	[Fact]
	public void LegacyOptionsHonorExplicitEndOfOptions() {
		var result = SharedUtils.ParseOptions( [ "-ax", "--", "-n" ], "an:" );
		Assert.True( result.flags.SetEquals( [ 'a', 'x' ] ) );
		Assert.Empty( result.optionValues );
		Assert.Equal( "-n", Assert.Single( result.rest ) );
	}

	[Fact]
	public void ParseAssignmentsKeepsLastValueIgnoringCase() {
		var result = SharedUtils.ParseAssignments(
			new string[ 3 ] { "Name=one", "NAME=two", "invalid" }
		);

		Assert.Single( result );
		Assert.Equal( "two", result[ "name" ] );
	}

	[Fact]
	public void SplitByExtendedPatternStartsEachSegmentAtTheMatchingLine() {
		var segments = SharedUtils.SplitByPatternOrLines(
			[ "HEAD1", "ITEM2", "ignored", "HEAD3" ],
			"/^(HEAD|ITEM)[[:digit:]]+$/"
		);

		Assert.Collection(
			segments,
			first => Assert.Empty( first ),
			second => Assert.Equal( new[] { "HEAD1" }, second ),
			third => Assert.Equal( new[] { "ITEM2", "ignored" }, third ),
			last => Assert.Equal( new[] { "HEAD3" }, last )
		);
	}

	[Fact]
	public void EmptyPatternSplitsBeforeEveryLine() {
		var segments = SharedUtils.SplitByPatternOrLines( [ "one", "" ], "//" );
		Assert.Collection(
			segments,
			first => Assert.Empty( first ),
			second => Assert.Equal( new[] { "one" }, second ),
			last => Assert.Equal( new[] { "" }, last )
		);
	}

	[Theory]
	[InlineData( "" )]
	[InlineData( "/missing/" )]
	public void SplitWithoutABoundaryKeepsAllLinesTogether( string token ) {
		string[] lines = [ "a", "b" ];
		Assert.Equal( lines, Assert.Single( SharedUtils.SplitByPatternOrLines( lines, token ) ) );
	}

	[Fact]
	public void InvalidSplitPatternReportsTheToken() {
		var segments = SharedUtils.SplitByPatternOrLines( [ "line" ], "/(/" );
		Assert.Throws<ArgumentException>( "token", () => segments.ToArray() );
	}

	[Fact]
	public void SplitByNumericLineRetainsLegacySegments() {
		var result = SharedUtils.SplitByPatternOrLines(
			new string[ 4 ] { "a", "b", "c", "d" },
			"3"
		).ToArray();

		Assert.Equal( new string[ 2 ] { "a", "b" }, result[ 0 ] );
		Assert.Equal( new string[ 2 ] { "c", "d" }, result[ 1 ] );
	}

}
