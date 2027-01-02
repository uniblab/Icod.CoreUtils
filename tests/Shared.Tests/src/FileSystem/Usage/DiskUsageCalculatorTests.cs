namespace Icod.CoreUtils.Shared.Tests.FileSystem.Usage;

using Icod.CommandFramework.FileSystem.Metadata;
using Icod.CommandFramework.FileSystem.Mutation;
using Icod.CommandFramework.FileSystem.Traversal;
using Icod.CoreUtils.Shared.FileSystem.Usage;
using Xunit;

/// <summary>Verifies shared disk-usage accounting over the system providers.</summary>
public sealed class DiskUsageCalculatorTests {
	/// <summary>Checks hard-link accounting across operands, explicit counting and reset.</summary>
	[Fact]
	public async Task CountsHardLinksOnceAcrossOperandsUnlessRequested() {
		using var workspace = Icod.CommandFramework.Temporary.TemporaryWorkspace.Create();
		var source = workspace.CreateFile();
		var alias = System.IO.Path.Combine( workspace.RootPath, "alias" );
		await File.WriteAllBytesAsync( source, new byte[ 73 ] );
		var link = await SystemFileSystemMutationProvider.Instance.CreateHardLinkAsync(
			alias,
			source,
			PathDereferenceMode.FollowEligiblePathIndirection
		);
		Assert.True( link.Succeeded, link.Message );
		try {
			var calculator = new DiskUsageCalculator(
				SystemFileSystemMetadataProvider.Instance,
				SystemReadOnlyFileSystemProvider.Instance
			);
			var once = new DiskUsageCalculationOptions { ApparentSize = true };
			var all = new DiskUsageCalculationOptions { ApparentSize = true, CountLinks = true };

			Assert.Equal( 73UL, await CalculateAsync( source, once ) );
			Assert.Equal( 0UL, await CalculateAsync( alias, once ) );
			Assert.Equal( 73UL, await CalculateAsync( alias, all ) );
			calculator.ResetHardLinkState();
			Assert.Equal( 73UL, await CalculateAsync( alias, once ) );

			async Task<ulong> CalculateAsync( string path, DiskUsageCalculationOptions options ) {
				var result = await calculator.CalculateAsync( path, options );
				Assert.Empty( result.Diagnostics );
				return Assert.Single( result.Entries ).Value;
			}
		} finally {
			File.Delete( alias );
		}
	}

	/// <summary>Verifies apparent-size accounting for a literal file is exact.</summary>
	[Fact]
	public async Task ReportsExactApparentSizeForFile() {
		var path = System.IO.Path.Combine( System.IO.Path.GetTempPath(), string.Concat( "icod-du-file-", Guid.NewGuid().ToString( "N" ) ) );
		try {
			await File.WriteAllBytesAsync( path, new byte[ 73 ] );
			var calculator = new DiskUsageCalculator(
				SystemFileSystemMetadataProvider.Instance,
				SystemReadOnlyFileSystemProvider.Instance
			);

			var calculation = await calculator.CalculateAsync( path, new DiskUsageCalculationOptions { ApparentSize = true } );

			var entry = Assert.Single( calculation.Entries );
			Assert.Equal( 73UL, entry.Value );
			Assert.Equal( 0, entry.Depth );
			Assert.False( entry.IsDirectory );
			Assert.Empty( calculation.Diagnostics );
		} finally {
			File.Delete( path );
		}
	}


	/// <summary>Verifies apparent-size directory totals contain only regular files and undereferenced links.</summary>
	[Fact]
	public async Task ApparentDirectorySizeExcludesDirectoryMetadata() {
		var root = System.IO.Path.Combine( System.IO.Path.GetTempPath(), string.Concat( "icod-du-apparent-tree-", Guid.NewGuid().ToString( "N" ) ) );
		Directory.CreateDirectory( root );
		try {
			await File.WriteAllBytesAsync( System.IO.Path.Combine( root, "payload.bin" ), new byte[ 41 ] );
			var calculator = new DiskUsageCalculator(
				SystemFileSystemMetadataProvider.Instance,
				SystemReadOnlyFileSystemProvider.Instance
			);

			var calculation = await calculator.CalculateAsync(
				root,
				new DiskUsageCalculationOptions { ApparentSize = true }
			);

			var rootEntry = Assert.Single( calculation.Entries, entry => entry.Depth == 0 && entry.IsDirectory );
			Assert.Equal( 41UL, rootEntry.Value );
			Assert.Empty( calculation.Diagnostics );
		} finally {
			Directory.Delete( root, true );
		}
	}

	/// <summary>Checks relative paths, bracket ranges and hidden names in the same traversal.</summary>
	[Fact]
	public async Task ExcludesMatchingRelativePathsAndHiddenNames() {
		using var workspace = Icod.CommandFramework.Temporary.TemporaryWorkspace.Create();
		var root = workspace.RootPath;
		var nested = Directory.CreateDirectory( System.IO.Path.Combine( root, "sub" ) );
		try {
			await File.WriteAllBytesAsync( System.IO.Path.Combine( root, "item1" ), new byte[ 3 ] );
			await File.WriteAllBytesAsync( System.IO.Path.Combine( nested.FullName, "item1" ), new byte[ 5 ] );
			await File.WriteAllBytesAsync( System.IO.Path.Combine( nested.FullName, ".skip" ), new byte[ 7 ] );
			var calculator = new DiskUsageCalculator(
				SystemFileSystemMetadataProvider.Instance,
				SystemReadOnlyFileSystemProvider.Instance
			);
			var calculation = await calculator.CalculateAsync(
				root,
				new DiskUsageCalculationOptions { ApparentSize = true, ExcludePatterns = [ "sub/item[1-3]", "*.skip" ] }
			);
			Assert.Empty( calculation.Diagnostics );
			Assert.Equal( 3UL, Assert.Single( calculation.Entries, entry => entry.Depth == 0 ).Value );
		} finally {
			nested.Delete( recursive: true );
			File.Delete( System.IO.Path.Combine( root, "item1" ) );
		}
	}

	/// <summary>Verifies exclusions suppress matching descendants and preserve a root result.</summary>
	[Fact]
	public async Task AppliesExclusionPatterns() {
		var root = System.IO.Path.Combine( System.IO.Path.GetTempPath(), string.Concat( "icod-du-tree-", Guid.NewGuid().ToString( "N" ) ) );
		Directory.CreateDirectory( root );
		try {
			await File.WriteAllTextAsync( System.IO.Path.Combine( root, "keep.txt" ), "keep" );
			await File.WriteAllTextAsync( System.IO.Path.Combine( root, "skip.tmp" ), "skip" );
			var calculator = new DiskUsageCalculator(
				SystemFileSystemMetadataProvider.Instance,
				SystemReadOnlyFileSystemProvider.Instance
			);

			var calculation = await calculator.CalculateAsync(
				root,
				new DiskUsageCalculationOptions { ApparentSize = true, ExcludePatterns = new[] { "*.tmp" } }
			);

			Assert.DoesNotContain( calculation.Entries, entry => entry.Path.EndsWith( "skip.tmp", StringComparison.Ordinal ) );
			Assert.Contains( calculation.Entries, entry => entry.Path.EndsWith( "keep.txt", StringComparison.Ordinal ) );
			Assert.Contains( calculation.Entries, entry => entry.Depth == 0 && entry.IsDirectory );
		} finally {
			Directory.Delete( root, true );
		}
	}
}
