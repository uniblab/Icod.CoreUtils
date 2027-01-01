param(
    [ValidateSet('Debug', 'Staging', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot 'CoreUtilsCommands.ps1')
Import-Module (Join-Path $PSScriptRoot 'CoreUtilsVersion.psm1') -Force

$IsWindowsPlatform = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform(
    [System.Runtime.InteropServices.OSPlatform]::Windows
)
$IsLinuxPlatform = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform(
    [System.Runtime.InteropServices.OSPlatform]::Linux
)

function Get-ProjectProperty {
    param(
        [Parameter(Mandatory = $true)]
        [xml]$Project,

        [Parameter(Mandatory = $true)]
        [string]$Name
    )

    foreach ($group in $Project.Project.PropertyGroup) {
        $property = $group.SelectSingleNode($Name)
        if ($null -ne $property -and 0 -lt $property.InnerText.Length) {
            return $property.InnerText
        }
    }

    throw "Project property '$Name' was not found."
}

function Invoke-DotNet {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$Arguments
    )

    Write-Host "> dotnet $($Arguments -join ' ')"
    & dotnet @Arguments
    if (0 -ne $LASTEXITCODE) {
        throw "dotnet exited with status $LASTEXITCODE."
    }
}

function Get-ExecutablePath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Directory,

        [Parameter(Mandatory = $true)]
        [string]$CommandName
    )

    $fileName = if ($IsWindowsPlatform) {
        "$CommandName.exe"
    } else {
        $CommandName
    }

    $path = Join-Path $Directory $fileName
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Expected executable '$path' was not created."
    }

    return $path
}

function Get-CoreUtilsVersionExitCode {
    param(
        [Parameter(Mandatory = $true)]
        [string]$CommandName
    )

    if ('false' -eq $CommandName) {
        return 1
    }

    return 0
}

function Get-CoreUtilsVersionOutputRequired {
    param(
        [Parameter(Mandatory = $true)]
        [string]$CommandName
    )

    return 'test' -ne $CommandName
}

function Invoke-Tool {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path,

        [string[]]$Arguments = @(),

        [int]$ExpectedExitCode = 0,

        [switch]$RequireOutput
    )

    Write-Host "> $Path $($Arguments -join ' ')"
    $hasOutput = $false
    if ($RequireOutput) {
        $output = @(& $Path @Arguments)
        $exitCode = $LASTEXITCODE
        foreach ($line in $output) {
            Write-Host $line
            if (-not [string]::IsNullOrWhiteSpace("$line")) {
                $hasOutput = $true
            }
        }
    } else {
        & $Path @Arguments
        $exitCode = $LASTEXITCODE
    }

    if ($ExpectedExitCode -ne $exitCode) {
        throw "Tool '$Path' exited with status $exitCode; expected $ExpectedExitCode."
    }
    if ($RequireOutput -and -not $hasOutput) {
        throw "Tool '$Path' produced no output."
    }
}

function Assert-PosixProcessIdentityReplacement {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path,

        [Parameter(Mandatory = $true)]
        [string[]]$Arguments
    )

    Write-Host "> $Path $($Arguments -join ' ') [process identity]"
    $startInfo = [System.Diagnostics.ProcessStartInfo]::new($Path)
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    foreach ($argument in $Arguments) {
        $startInfo.ArgumentList.Add($argument)
    }

    $process = [System.Diagnostics.Process]::Start($startInfo)
    if ($null -eq $process) {
        throw "Unable to start tool '$Path' for process-identity verification."
    }

    try {
        $expectedProcessId = $process.Id
        if (-not $process.WaitForExit(10000)) {
            $process.Kill($true)
            $process.WaitForExit()
            throw "Tool '$Path' did not exit during process-identity verification."
        }

        $output = $process.StandardOutput.ReadToEnd()
        $errorOutput = $process.StandardError.ReadToEnd()
        if (0 -ne $process.ExitCode) {
            throw "Tool '$Path' exited with status $($process.ExitCode) during process-identity verification: $errorOutput"
        }

        [int]$actualProcessId = 0
        if (-not [int]::TryParse($output.Trim(), [ref]$actualProcessId)) {
            throw "Tool '$Path' reported an invalid replacement process ID: '$output'."
        }
        if ($expectedProcessId -ne $actualProcessId) {
            throw "Tool '$Path' supervised process $actualProcessId instead of replacing process $expectedProcessId."
        }
    } finally {
        if (-not $process.HasExited) {
            $process.Kill($true)
            $process.WaitForExit()
        }
        $process.Dispose()
    }
}

function Read-ToolSettingsFromPackage {
    param(
        [Parameter(Mandatory = $true)]
        [string]$PackagePath,

        [Parameter(Mandatory = $true)]
        [string]$TargetFramework
    )

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($PackagePath)
    try {
        $settingsPath = "tools/$TargetFramework/any/DotnetToolSettings.xml"
        $entry = $archive.Entries | Where-Object {
            $_.FullName -eq $settingsPath
        } | Select-Object -First 1
        if ($null -eq $entry) {
            throw "Package '$PackagePath' does not contain '$settingsPath'."
        }

        $reader = [System.IO.StreamReader]::new($entry.Open())
        try {
            [xml]$settings = $reader.ReadToEnd()
        } finally {
            $reader.Dispose()
        }

        $commands = @($settings.DotNetCliTool.Commands.Command)
        if (0 -eq $commands.Count) {
            throw "Package '$PackagePath' declares no .NET tool commands."
        }

        return @{
            Archive = $archive
            Commands = $commands
        }
    } catch {
        $archive.Dispose()
        throw
    }
}

function Assert-ToolPackage {
    param(
        [Parameter(Mandatory = $true)]
        [string]$PackagePath,

        [Parameter(Mandatory = $true)]
        [string]$TargetFramework,

        [Parameter(Mandatory = $true)]
        [string]$ExpectedCommand,

        [Parameter(Mandatory = $true)]
        [string[]]$RequiredFiles
    )

    $result = Read-ToolSettingsFromPackage -PackagePath $PackagePath -TargetFramework $TargetFramework
    $archive = $result.Archive
    try {
        if (1 -ne $result.Commands.Count) {
            throw "Package '$PackagePath' declares $($result.Commands.Count) commands; expected exactly one."
        }

        $command = $result.Commands[0]
        if ($ExpectedCommand -ne "$($command.Name)") {
            throw "Package '$PackagePath' declares command '$($command.Name)'; expected '$ExpectedCommand'."
        }
        if ('dotnet' -ne "$($command.Runner)") {
            throw "Command '$($command.Name)' in '$PackagePath' uses unexpected runner '$($command.Runner)'."
        }

        foreach ($fileName in $RequiredFiles) {
            $entryPath = "tools/$TargetFramework/any/$fileName"
            if (-not ($archive.Entries | Where-Object {
                $_.FullName -eq $entryPath
            } | Select-Object -First 1)) {
                throw "Package '$PackagePath' does not contain '$entryPath'."
            }
        }
    } finally {
        $archive.Dispose()
    }
}

function Write-LocalNuGetConfig {
    param(
        [Parameter(Mandatory = $true)]
        [string]$PackageDirectory,

        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    $escapedPath = [System.Security.SecurityElement]::Escape($PackageDirectory)
    $content = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$escapedPath" />
  </packageSources>
</configuration>
"@

    [System.IO.File]::WriteAllText(
        $Path,
        $content,
        [System.Text.UTF8Encoding]::new($false)
    )
}

$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$routerProjectPath = Join-Path $repositoryRoot 'coreutils/Icod.CoreUtils.Router.csproj'
$solutionPath = Join-Path $repositoryRoot 'Icod.CoreUtils.sln'
$projectMap = Get-CoreUtilsProjectMap
$commandNames = @($projectMap.Keys)

[xml]$routerProject = Get-Content -LiteralPath $routerProjectPath -Raw
$targetFramework = Get-ProjectProperty -Project $routerProject -Name 'TargetFramework'
$routerPackageId = Get-ProjectProperty -Project $routerProject -Name 'PackageId'
$routerVersion = Get-CoreUtilsVersion -RepositoryRoot $repositoryRoot

$validationRoot = Join-Path $repositoryRoot 'artifacts/distribution-validation'
$packageDirectory = Join-Path $validationRoot 'packages'
$routerToolPath = Join-Path $validationRoot 'router-tool'
$nugetConfigPath = Join-Path $validationRoot 'NuGet.Config'
$standaloneOutputPath = Join-Path $repositoryRoot "bin/$Configuration/$targetFramework"

if (Test-Path -LiteralPath $validationRoot) {
    Remove-Item -LiteralPath $validationRoot -Recurse -Force
}
New-Item -ItemType Directory -Path $packageDirectory -Force | Out-Null

Push-Location $repositoryRoot
try {
    Invoke-DotNet -Arguments @('restore', $solutionPath)
    Invoke-DotNet -Arguments @(
        'build',
        $solutionPath,
        '-c', $Configuration,
        '--no-restore',
        '-p:ContinuousIntegrationBuild=true'
    )
    Invoke-DotNet -Arguments @(
        'test',
        $solutionPath,
        '-c', $Configuration,
        '--no-build',
        '--logger', 'trx'
    )

    foreach ($commandName in $commandNames) {
        $standaloneExecutable = Get-ExecutablePath `
            -Directory $standaloneOutputPath `
            -CommandName $commandName
        $expectedVersionExitCode = Get-CoreUtilsVersionExitCode -CommandName $commandName
        $requireVersionOutput = Get-CoreUtilsVersionOutputRequired -CommandName $commandName
        Invoke-Tool `
            -Path $standaloneExecutable `
            -Arguments @('--version') `
            -ExpectedExitCode $expectedVersionExitCode `
            -RequireOutput:$requireVersionOutput
    }

    Invoke-DotNet -Arguments @(
        'pack',
        $routerProjectPath,
        '-c', $Configuration,
        '-o', $packageDirectory,
        '-p:ContinuousIntegrationBuild=true'
    )

    $routerPackagePath = Join-Path $packageDirectory "$routerPackageId.$routerVersion.nupkg"
    if (-not (Test-Path -LiteralPath $routerPackagePath -PathType Leaf)) {
        throw "Router package '$routerPackagePath' was not produced."
    }

    $requiredPackageFiles = @('coreutils.dll', 'Icod.Expressions.dll')
    foreach ($commandName in $commandNames) {
        $requiredPackageFiles += "$commandName.dll"
    }
    if ($IsLinuxPlatform) {
        $requiredPackageFiles += 'libicodstdbuf.so'
    }

    Assert-ToolPackage `
        -PackagePath $routerPackagePath `
        -TargetFramework $targetFramework `
        -ExpectedCommand 'coreutils' `
        -RequiredFiles $requiredPackageFiles

    Write-LocalNuGetConfig -PackageDirectory $packageDirectory -Path $nugetConfigPath

    Invoke-DotNet -Arguments @(
        'tool', 'install', $routerPackageId,
        '--version', $routerVersion,
        '--tool-path', $routerToolPath,
        '--configfile', $nugetConfigPath
    )

    $routerShim = Get-ExecutablePath -Directory $routerToolPath -CommandName 'coreutils'
    Invoke-Tool `
        -Path $routerShim `
        -Arguments @('--version') `
        -RequireOutput

    foreach ($commandName in $commandNames) {
        $expectedVersionExitCode = Get-CoreUtilsVersionExitCode -CommandName $commandName
        $requireVersionOutput = Get-CoreUtilsVersionOutputRequired -CommandName $commandName
        Invoke-Tool `
            -Path $routerShim `
            -Arguments @($commandName, '--version') `
            -ExpectedExitCode $expectedVersionExitCode `
            -RequireOutput:$requireVersionOutput
    }

    if (-not $IsWindowsPlatform) {
        $identityCommandArguments = @(
            '/bin/sh',
            '-c',
            'printf ''%s'' "$$"'
        )
        foreach ($commandName in @('env', 'nice', 'nohup')) {
            Assert-PosixProcessIdentityReplacement `
                -Path $routerShim `
                -Arguments (@($commandName) + $identityCommandArguments)
        }
    }

    if ($IsLinuxPlatform) {
        $standaloneStdBuf = Get-ExecutablePath `
            -Directory $standaloneOutputPath `
            -CommandName 'stdbuf'
        Invoke-Tool `
            -Path $standaloneStdBuf `
            -Arguments @('-o0', '/bin/true')
        Invoke-Tool `
            -Path $routerShim `
            -Arguments @('stdbuf', '-o0', '/bin/true')
        Assert-PosixProcessIdentityReplacement `
            -Path $routerShim `
            -Arguments (@('stdbuf', '-o0') + $identityCommandArguments)
    }

    Write-Host ''
    Write-Host 'Distribution verification completed successfully.'
    Write-Host "  Tool package: $routerPackagePath"
    Write-Host "  Standalone executables: $standaloneOutputPath"
} finally {
    Pop-Location
}