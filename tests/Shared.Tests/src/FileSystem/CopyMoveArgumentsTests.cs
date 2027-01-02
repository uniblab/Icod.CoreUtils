namespace Icod.CoreUtils.Shared.Tests.FileSystem;

using Icod.CommandFramework.FileSystem.RecursiveMutation;
using Icod.CommandFramework.FileSystem.TransactionalReplacement;
using Icod.CommandFramework.FileSystem.Traversal;
using Icod.CoreUtils.Shared.FileSystem;
using Icod.CoreUtils.Shared.FileSystem.CopyMove;
using Xunit;

/// <summary>Exercises shared command parsing without performing filesystem mutations.</summary>
public sealed class CopyMoveArgumentsTests {
	[Theory]
	[InlineData( CopyMoveOperationKind.Copy )]
	[InlineData( CopyMoveOperationKind.Move )]
	public void ClusteredOptionsRetainOrderAndEndMarker( CopyMoveOperationKind operation ) {
		var parsed = Parse( operation, "source", "-ifbS.old", "--backup=numbered", "--", "-destination" );

		Assert.Equal( "source", Assert.Single( parsed.Sources ) );
		Assert.Equal( "-destination", parsed.Destination );
		Assert.Equal( operation, parsed.Options.Operation );
		Assert.Equal( CopyMoveDestinationMode.Auto, parsed.Options.DestinationMode );
		Assert.Equal( CopyMoveOverwriteMode.Replace, parsed.Options.OverwriteMode );
		Assert.Equal( TransactionalReplacementBackupMode.Numbered, parsed.Options.BackupMode );
		Assert.Equal( ".old", parsed.Options.BackupSuffix );
	}

	[Theory]
	[InlineData( CopyMoveOperationKind.Copy )]
	[InlineData( CopyMoveOperationKind.Move )]
	public void ExplicitTargetKeepsAllSourcesAndOptionalValuesStayAttached( CopyMoveOperationKind operation ) {
		var parsed = Parse( operation, "--backup", "first", "-t", "directory", "second", "-fni" );

		Assert.Equal( new[] { "first", "second" }, parsed.Sources );
		Assert.Equal( "directory", parsed.Destination );
		Assert.Equal( CopyMoveDestinationMode.TargetDirectory, parsed.Options.DestinationMode );
		Assert.Equal( TransactionalReplacementBackupMode.Existing, parsed.Options.BackupMode );
		Assert.Equal( CopyMoveOverwriteMode.Interactive, parsed.Options.OverwriteMode );
		parsed.Options.Validate();
	}

	[Fact]
	public void CopyPreservationAndLinkPolicyFollowArgumentOrder() {
		var parsed = Parse( CopyMoveOperationKind.Copy, "-LaH", "--no-preserve=links", "--reflink", "source", "destination" );

		Assert.True( parsed.Options.Recursive );
		Assert.False( parsed.Options.PreserveHardLinks );
		Assert.Equal( RecursiveMetadataFields.All & ~RecursiveMetadataFields.HardLinks, parsed.Options.MetadataFields );
		Assert.Equal( SymbolicLinkTraversalMode.RootsOnly, parsed.Options.SymbolicLinkMode );
		Assert.Equal( CopyMoveReflinkPolicy.Always, parsed.Options.ReflinkPolicy );
		Assert.Equal( "source", Assert.Single( parsed.Sources ) );
		Assert.Equal( "destination", parsed.Destination );
	}

	[Fact]
	public void MoveRetainsRecursiveMetadataAndNoCopyFallback() {
		var parsed = Parse( CopyMoveOperationKind.Move, "--no-copy", "source", "destination" );

		Assert.True( parsed.Options.Recursive );
		Assert.True( parsed.Options.PreserveHardLinks );
		Assert.True( parsed.Options.NoCopyFallback );
		Assert.Equal( RecursiveMetadataFields.All, parsed.Options.MetadataFields );
	}

	[Theory]
	[InlineData( CopyMoveOperationKind.Copy, "--no-copy", "unrecognized option '--no-copy'" )]
	[InlineData( CopyMoveOperationKind.Move, "--archive", "unrecognized option '--archive'" )]
	[InlineData( CopyMoveOperationKind.Copy, "--force=yes", "option '--force' does not allow an argument" )]
	[InlineData( CopyMoveOperationKind.Move, "-S", "option requires an argument -- 'S'" )]
	[InlineData( CopyMoveOperationKind.Copy, "--backup=sim", "invalid backup type 'sim'" )]
	public void RejectsInvalidOptionsWithoutDuplicatingProgramPrefix( CopyMoveOperationKind operation, string option, string expected ) {
		var error = Assert.Throws<ArgumentException>( () => Parse( operation, option ) );
		Assert.Equal( expected, error.Message );
	}

	[Theory]
	[InlineData( "off", TransactionalReplacementBackupMode.None )]
	[InlineData( "never", TransactionalReplacementBackupMode.Simple )]
	[InlineData( "t", TransactionalReplacementBackupMode.Numbered )]
	[InlineData( "nil", TransactionalReplacementBackupMode.Existing )]
	public void AliasesSelectTheCorrespondingRetentionPolicy( string alias, TransactionalReplacementBackupMode expected ) {
		var policy = BackupControl.CreatePolicy( BackupControl.Parse( alias )!.Value, "~" );
		policy.Validate();
		Assert.Equal( expected, policy.Mode );
		Assert.Equal(
			expected == TransactionalReplacementBackupMode.None
				? TransactionalReplacementBackupRetention.DiscardAfterSuccess
				: TransactionalReplacementBackupRetention.RetainAfterSuccess,
			policy.Retention
		);
	}

	[Fact]
	public void OnlyOptedInCommandsAcceptUnambiguousControlPrefixes() {
		Assert.Null( BackupControl.Parse( "sim" ) );
		Assert.Equal( TransactionalReplacementBackupMode.Simple, BackupControl.Parse( "sim", allowAbbreviation: true ) );
		Assert.Null( BackupControl.Parse( "n", allowAbbreviation: true ) );
		Assert.Null( BackupControl.Parse( "", allowAbbreviation: true ) );
	}

	private static CopyMoveArguments Parse( CopyMoveOperationKind operation, params string[] arguments ) =>
		CopyMoveArguments.Parse( operation, arguments, static ( _, _, _ ) => ValueTask.FromResult( false ) );
}
