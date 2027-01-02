param(
    [string]$ArtifactDirectory = 'artifacts'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
Import-Module (Join-Path $PSScriptRoot 'CoreUtilsVersion.psm1') -Force

if (-not [System.IO.Path]::IsPathRooted($ArtifactDirectory)) {
    $ArtifactDirectory = Join-Path $repositoryRoot $ArtifactDirectory
}
$ArtifactDirectory = [System.IO.Path]::GetFullPath($ArtifactDirectory)
if (-not (Test-Path -LiteralPath $ArtifactDirectory -PathType Container)) {
    throw "Artifact directory '$ArtifactDirectory' does not exist."
}

$version = Get-CoreUtilsVersion -RepositoryRoot $repositoryRoot
$packagePath = Join-Path $ArtifactDirectory "Icod.CoreUtils.$version.nupkg"
if (-not (Test-Path -LiteralPath $packagePath -PathType Leaf)) {
    throw "Expected package '$packagePath' was not produced."
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($packagePath)
try {
    $nuspecEntries = @($archive.Entries | Where-Object {
        $_.FullName.EndsWith('.nuspec', [System.StringComparison]::OrdinalIgnoreCase)
    })
    if (1 -ne $nuspecEntries.Count) {
        throw "Package '$packagePath' must contain exactly one .nuspec; found $($nuspecEntries.Count)."
    }

    $reader = [System.IO.StreamReader]::new($nuspecEntries[0].Open())
    try {
        [xml]$nuspec = $reader.ReadToEnd()
    } finally {
        $reader.Dispose()
    }

    $metadata = $nuspec.package.metadata
    if ('Icod.CoreUtils' -ne "$($metadata.id)") {
        throw "Package '$packagePath' declares id '$($metadata.id)'; expected 'Icod.CoreUtils'."
    }
    if ($version -ne "$($metadata.version)") {
        throw "Package '$packagePath' declares version '$($metadata.version)'; expected '$version'."
    }

    $projectPath = Join-Path $repositoryRoot 'coreutils/Icod.CoreUtils.Router.csproj'
    [xml]$project = Get-Content -LiteralPath $projectPath -Raw
    $properties = $project.SelectSingleNode("/Project/PropertyGroup[PackageId='Icod.CoreUtils']")
    $expected = @{
        readme = 'README.md'
        authors = $properties.Authors
        copyright = $properties.Copyright
        license = $properties.PackageLicenseExpression
    }
    foreach ($name in $expected.Keys) {
        $node = $metadata.SelectSingleNode("*[local-name()='$name']")
        if ($null -eq $node -or [string]::IsNullOrWhiteSpace($expected[$name]) -or $node.InnerText -cne $expected[$name]) {
            throw "Package '$packagePath' must declare $name '$($expected[$name])'."
        }
    }
    if ($metadata.license.GetAttribute('type') -cne 'expression') {
        throw "Package '$packagePath' must declare an SPDX license expression."
    }

    $readmes = @($archive.Entries | Where-Object { $_.FullName -eq 'README.md' })
    if (1 -ne $readmes.Count -or $readmes[0].FullName -cne 'README.md') {
        throw "Package '$packagePath' must contain exactly one README.md at the root."
    }
    $sourceHash = Get-FileHash -LiteralPath (Join-Path $repositoryRoot 'README.md') -Algorithm SHA256
    $stream = $readmes[0].Open()
    try {
        $packedHash = Get-FileHash -InputStream $stream -Algorithm SHA256
    } finally {
        $stream.Dispose()
    }
    if ($sourceHash.Hash -ne $packedHash.Hash) {
        throw "Package '$packagePath' README.md differs from the repository README.md."
    }

    $toolPath = 'tools/net10.0/any'
    # NuGet patch releases can share an assembly version. Check the resolved package version.
    $manifest = $archive.GetEntry("$toolPath/coreutils.deps.json")
    if ($null -eq $manifest) {
        throw "Package '$packagePath' is missing the router dependency manifest."
    }
    $reader = [System.IO.StreamReader]::new($manifest.Open())
    try {
        $dependencies = ConvertFrom-Json -InputObject ($reader.ReadToEnd())
    } finally {
        $reader.Dispose()
    }
    [xml]$props = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Directory.Build.props') -Raw
    $foundations = [ordered]@{
        'Icod.CommandFramework' = $props.SelectSingleNode('/Project/PropertyGroup/IcodCommandFrameworkVersion').InnerText.Trim()
        'Icod.Expressions' = $props.SelectSingleNode('/Project/PropertyGroup/IcodExpressionsVersion').InnerText.Trim()
    }
    foreach ($name in $foundations.Keys) {
        if ($null -eq $archive.GetEntry("$toolPath/$name.dll")) {
            throw "Package '$packagePath' is missing the $name runtime assembly."
        }
        $expected = "$name/$($foundations[$name])"
        $resolved = @($dependencies.libraries.PSObject.Properties.Name | Where-Object { $_ -like "$name/*" })
        if (1 -ne $resolved.Count -or $resolved[0] -ne $expected) {
            throw "Expected $expected in '$packagePath', found '$($resolved -join ', ')'."
        }
    }
} finally {
    $archive.Dispose()
}

Write-Host "Validated Icod.CoreUtils $version, package metadata, root README.md, Icod.CommandFramework $($foundations['Icod.CommandFramework']) and Icod.Expressions $($foundations['Icod.Expressions'])."
