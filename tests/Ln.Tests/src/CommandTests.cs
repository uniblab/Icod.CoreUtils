namespace Icod.CoreUtils.Ln.Tests;

using Icod.CommandFramework.Diagnostics;
using Icod.CommandFramework.FileSystem.Mutation;
using LnCommand = Icod.CoreUtils.Ln.Command;
using Xunit;

/// <summary>Exercises GNU-compatible <c>ln</c> behavior.</summary>
public sealed class CommandTests {
	/// <summary>Creates a symbolic link whose stored target is relative to the link location.</summary>
	[Fact]
	public async Task CreatesRelativeSymbolicLink() {
		using var temporary = new TemporaryDirectory();
		var source = System.IO.Path.Combine( temporary.Path, "source" );
		var links = System.IO.Path.Combine( temporary.Path, "links" );
		Directory.CreateDirectory( links );
		File.WriteAllText( source, "data" );
		if ( !await CanCreateSymbolicLinksAsync( source, temporary.Path ) ) {
			return;
		}
		var link = System.IO.Path.Combine( links, "item" );
		var error = new StringWriter();
		var status = await LnCommand.RunAsync( new[] { "-s", "-r", source, link }, new CommandContext( "ln", TextReader.Null, TextWriter.Null, error ) );
		Assert.True( status == CommandExitCodes.Success, error.ToString() );
		Assert.Equal( "data", File.ReadAllText( link ) );
		Assert.False( System.IO.Path.IsPathFullyQualified( new FileInfo( link ).LinkTarget! ) );
	}

	/// <summary>Creates multiple links in an explicit target directory.</summary>
	[Fact]
	public async Task CreatesMultipleLinksInTargetDirectory() {
		using var temporary = new TemporaryDirectory();
		var first = System.IO.Path.Combine( temporary.Path, "first" );
		var second = System.IO.Path.Combine( temporary.Path, "second" );
		var target = System.IO.Path.Combine( temporary.Path, "target" );
		File.WriteAllText( first, "1" ); File.WriteAllText( second, "2" ); Directory.CreateDirectory( target );
		var status = await LnCommand.RunAsync( new[] { "-t", target, first, second }, new CommandContext( "ln", TextReader.Null, TextWriter.Null, new StringWriter() ) );
		Assert.Equal( CommandExitCodes.Success, status );
		Assert.Equal( "1", File.ReadAllText( System.IO.Path.Combine( target, "first" ) ) );
		Assert.Equal( "2", File.ReadAllText( System.IO.Path.Combine( target, "second" ) ) );
	}

	/// <summary>Backs up and replaces an existing destination.</summary>
	[Fact]
	public async Task BacksUpExistingDestination() {
		using var temporary = new TemporaryDirectory();
		var source = System.IO.Path.Combine( temporary.Path, "source" );
		var destination = System.IO.Path.Combine( temporary.Path, "destination" );
		File.WriteAllText( source, "new" ); File.WriteAllText( destination, "old" );
		var status = await LnCommand.RunAsync( new[] { "-b", source, destination }, new CommandContext( "ln", TextReader.Null, TextWriter.Null, new StringWriter() ) );
		Assert.Equal( CommandExitCodes.Success, status );
		Assert.Equal( "old", File.ReadAllText( string.Concat( destination, "~" ) ) );
		Assert.Equal( "new", File.ReadAllText( destination ) );
	}

	/// <summary>Tests simple, numbered and existing modes against a gap in the numbered backups.</summary>
	[Theory]
	[InlineData( "--backup=existing", ".~1~" )]
	[InlineData( "--backup=nil", ".~1~" )]
	[InlineData( "--backup=numbered", ".~1~" )]
	[InlineData( "--backup=simple", ".old" )]
	[InlineData( "-bS.old", ".~1~" )]
	public async Task ChoosesBackupWithExistingHigherNumber( string option, string suffix ) {
		using var temporary = new TemporaryDirectory();
		var source = System.IO.Path.Combine( temporary.Path, "source" );
		var destination = System.IO.Path.Combine( temporary.Path, "destination" );
		await File.WriteAllTextAsync( source, "new" );
		await File.WriteAllTextAsync( destination, "old" );
		await File.WriteAllTextAsync( string.Concat( destination, ".~2~" ), "earlier" );
		var status = await LnCommand.RunAsync(
			[ option, "--suffix=.old", source, destination ],
			new CommandContext( "ln", TextReader.Null, TextWriter.Null, new StringWriter() )
		);
		Assert.Equal( CommandExitCodes.Success, status );
		Assert.Equal( "new", await File.ReadAllTextAsync( destination ) );
		Assert.Equal( "old", await File.ReadAllTextAsync( string.Concat( destination, suffix ) ) );
		Assert.Equal( "earlier", await File.ReadAllTextAsync( string.Concat( destination, ".~2~" ) ) );
	}

	/// <summary>Failed backup selection must leave the original link and existing backup intact.</summary>
	[Theory]
	[InlineData( "--backup=invalid" )]
	[InlineData( "--backup=simple" )]
	[InlineData( "--backup=none" )]
	public async Task FailedBackupLeavesDestinationIntact( string option ) {
		using var temporary = new TemporaryDirectory();
		var source = System.IO.Path.Combine( temporary.Path, "source" );
		var destination = System.IO.Path.Combine( temporary.Path, "destination" );
		var backup = string.Concat( destination, "~" );
		await File.WriteAllTextAsync( source, "new" );
		await File.WriteAllTextAsync( destination, "old" );
		await File.WriteAllTextAsync( backup, "earlier" );
		var error = new StringWriter();
		var status = await LnCommand.RunAsync(
			[ option, source, destination ],
			new CommandContext( "ln", TextReader.Null, TextWriter.Null, error )
		);
		Assert.NotEqual( CommandExitCodes.Success, status );
		Assert.NotEmpty( error.ToString() );
		Assert.Equal( "old", await File.ReadAllTextAsync( destination ) );
		Assert.Equal( "earlier", await File.ReadAllTextAsync( backup ) );
	}

	private static async ValueTask<bool> CanCreateSymbolicLinksAsync( string target, string directory ) {
		var probe = System.IO.Path.Combine( directory, string.Concat( ".ln-symlink-probe-", Guid.NewGuid().ToString( "N" ) ) );
		var result = await SystemFileSystemMutationProvider.Instance.CreateSymbolicLinkAsync(
			probe,
			target,
			false,
			FileSystemMutationPrecondition.DestinationMustNotExist()
		);
		if ( result.Succeeded ) {
			File.Delete( probe );
			return true;
		}
		if (
			OperatingSystem.IsWindows()
			&& result.ErrorCode is FileSystemMutationErrorCode.PrivilegeRequired
				or FileSystemMutationErrorCode.AccessDenied
		) {
			return false;
		}
		Assert.True( result.Succeeded, result.Message ?? result.ErrorCode.ToString() );
		return false;
	}
	private sealed class TemporaryDirectory : IDisposable {
		public TemporaryDirectory() { Path = System.IO.Path.Combine( System.IO.Path.GetTempPath(), string.Concat( "Icod-Ln-", Guid.NewGuid().ToString( "N" ) ) ); Directory.CreateDirectory( Path ); }
		public string Path { get; }
		public void Dispose() { try { Directory.Delete( Path, true ); } catch ( IOException ) { } catch ( UnauthorizedAccessException ) { } }
	}
}
