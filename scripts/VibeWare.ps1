#requires -Version 7.0
<#
.SYNOPSIS
    Local development commands for vibeWare.
.EXAMPLE
    pwsh -NoProfile -File ./scripts/VibeWare.ps1 -Command status
#>
[CmdletBinding()]
param(
    [Parameter(Position=0)][string]$Command = 'menu',
    [switch]$Help,
    [Parameter(ValueFromRemainingArguments)][string[]]$Options = @()
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$tasks = [ordered]@{
    'status' = { git status --short --branch }
    'assets' = { Get-ChildItem -Path ./press-kit/assets -File -Recurse | Select-Object -ExpandProperty Name }
    'animation' = { & pwsh -NoProfile -File ./tools/Build-FloppyAnimation.ps1 -WorkDirectory $runPath @Options }
    'licensing' = {
        $project = 'src/VibeWare.Licensing/VibeWare.Licensing.csproj'
        $compilePath = Join-Path $runPath 'compile'
        $buildArtifacts = "-p:ArtifactsPath=$(Join-Path $runPath 'build')"
        try {
            dotnet build $project --configuration Release --output $compilePath $buildArtifacts -p:UseSharedCompilation=false
            $binary = Join-Path $compilePath 'VibeWare.Licensing.dll'
            & (Join-Path $repository 'tools/Sign-LicensingAssembly.ps1') -Path $binary
            $hash = (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash
            $template = Get-Content -LiteralPath 'src/VibeWare.Licensing/VibeWare.Licensing.props.in' -Raw
            $properties = Join-Path $compilePath 'VibeWare.Licensing.props'
            [IO.File]::WriteAllText($properties, $template.Replace('@SHA256@', $hash))
            $output = [IO.Directory]::CreateDirectory((Join-Path $artifactRoot.FullName 'licensing'))
            if ($output.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked licensing output directory.' }
            $destination = Join-Path $output.FullName 'VibeWare.Licensing.dll'
            [IO.File]::Move($binary, $destination, $true)
            [IO.File]::Move($properties, (Join-Path $output.FullName 'VibeWare.Licensing.props'), $true)
            Get-FileHash -LiteralPath $destination -Algorithm SHA256
        } finally {
            dotnet clean $project --configuration Release --output $compilePath $buildArtifacts --verbosity quiet
        }
    }
}
if ($Help -or $Command -eq 'help' -or ($Command -eq 'menu' -and [Console]::IsInputRedirected)) {
    Write-Output "Usage: VibeWare.ps1 -Command <task> [options]"
    Write-Output ($tasks.Keys -join '  ')
    return
}
if ($Command -eq 'menu') {
    while ($true) {
        Write-Host "`n  vibeWare" -ForegroundColor Cyan
        $number = 0
        foreach ($task in $tasks.Keys) {
            Write-Host ('  {0,2}  {1}' -f (++$number), $task)
        }
        $choice = Read-Host '  Select a task (0 to exit)'
        if (!$choice -or $choice -eq '0') { return }
        $index = 0
        if ([int]::TryParse($choice, [ref]$index) -and $index -ge 1 -and $index -le $tasks.Count) {
            $selected = @($tasks.Keys)[$index - 1]
            & pwsh -NoProfile -File $PSCommandPath -Command $selected
            if ($LASTEXITCODE) { Write-Warning "Exit code $LASTEXITCODE" }
        }
    }
}
if (!$tasks.Contains($Command)) { throw "Unknown task: $Command. Use -Help." }

# Each invocation owns a new directory. Never clean a caller's temporary folder.
$artifactRoot = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot '../artifacts'))
if ($artifactRoot.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked artifacts directory.' }
$scratchRoot = [IO.Directory]::CreateDirectory((Join-Path $artifactRoot.FullName 'tmp'))
if ($scratchRoot.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked scratch directory.' }
$runPath = Join-Path $scratchRoot.FullName ([guid]::NewGuid().ToString('N'))
$runDirectory = New-Item -Path $runPath -ItemType Directory -ErrorAction Stop
$originalTempPaths = @{ TMP = $env:TMP; TEMP = $env:TEMP; TMPDIR = $env:TMPDIR }
try {
    foreach ($variableName in $originalTempPaths.Keys) {
        [Environment]::SetEnvironmentVariable($variableName, $runPath, 'Process')
    }

    Push-Location -LiteralPath $repository
    try {
        $selected = $tasks[$Command]
        $PSNativeCommandUseErrorActionPreference = $true
        . $selected
        if (!$?) { throw "$Command failed." }
    } finally {
        Pop-Location
    }
} finally {
    foreach ($variableName in $originalTempPaths.Keys) {
        [Environment]::SetEnvironmentVariable($variableName, $originalTempPaths[$variableName], 'Process')
    }
    $runDirectory.Refresh()
    if ($runDirectory.Exists -and $runDirectory.Parent.FullName -eq $scratchRoot.FullName -and
        $runDirectory.FullName -eq $runPath -and !($runDirectory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        Remove-Item -LiteralPath $runPath -Recurse -Force -ErrorAction Continue
    }
}
