[CmdletBinding()]
param(
    [ValidateSet('Lan.RimWorldDevBridge')]
    [string]$ProjectId = 'Lan.RimWorldDevBridge',
    [Parameter(Mandatory = $true)] [string]$OperationId,
    [Parameter(Mandatory = $true)] [string]$AgentId,
    [Parameter(Mandatory = $true)] [string]$ClientInstanceId,
    [Parameter(Mandatory = $true)] [string]$OutputDirectory,
    [string]$PrebuiltArtifactPath,
    [string]$SourceRoot = (Join-Path $PSScriptRoot '..'),
    [ValidateSet('Debug', 'Release')] [string]$Configuration = 'Release',
    [string]$DeploymentSlot = 'slot-default',
    [string]$TargetFramework = 'net472',
    [string]$RimWorldManagedDir = $env:RIMWORLD_MANAGED_DIR,
    [string]$RimWorldHarmonyPath = $env:RIMWORLD_HARMONY_PATH
)

$ErrorActionPreference = 'Stop'
$script:ExitCode = 0

function Fail-Result([string]$code, [string]$message) {
    $script:ExitCode = 2
    [ordered]@{ ok = $false; status = 'ERROR'; code = $code; message = $message }
}

function Assert-SafeId([string]$value, [string]$name) {
    if ([string]::IsNullOrWhiteSpace($value) -or $value.Length -gt 96 -or
        $value -notmatch '^[A-Za-z0-9][A-Za-z0-9._:-]*$') {
        throw ("{0}_invalid" -f $name)
    }
}

function Get-Root([string]$value, [string]$code) {
    if ([string]::IsNullOrWhiteSpace($value)) { throw $code }
    [IO.Path]::GetFullPath($value)
}

function Test-UnderRoot([string]$root, [string]$path) {
    $fullRoot = ([IO.Path]::GetFullPath($root)).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    $fullPath = [IO.Path]::GetFullPath($path)
    $fullPath.StartsWith($fullRoot, [StringComparison]::OrdinalIgnoreCase)
}

function Get-TextHash([string]$value) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [Text.Encoding]::UTF8.GetBytes($value)
        return ([BitConverter]::ToString($sha.ComputeHash($bytes))).Replace('-', '')
    }
    finally { $sha.Dispose() }
}

function Get-FileHashUpper([string]$path) {
    (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToUpperInvariant()
}

function Get-SourceSnapshot([string]$root) {
    $source = Join-Path $root 'Source\RimWorldDevBridge'
    if (-not (Test-Path -LiteralPath $source -PathType Container)) { throw 'source_root_missing' }
    $items = @(Get-ChildItem -LiteralPath $source -File -Recurse | Where-Object {
        $_.FullName -notmatch '\\(bin|obj)(\\|$)'
    } | Sort-Object FullName)
    $parts = @()
    foreach ($item in $items) {
        $relative = $item.FullName.Substring($root.Length).TrimStart('\', '/').Replace('\', '/')
        $parts += "$relative=$(Get-FileHashUpper $item.FullName)"
    }
    $content = $parts -join "`n"
    $gitStatus = ''
    try {
        $git = Get-Command git -ErrorAction Stop
        $gitStatus = @(& $git.Source -C $root status --porcelain --untracked-files=no 2>$null) -join "`n"
    }
    catch { $gitStatus = 'git-unavailable' }
    [ordered]@{
        sourceRevision = 'content-' + (Get-TextHash $content).ToLowerInvariant()
        dirtySourceFingerprint = if ([string]::IsNullOrWhiteSpace($gitStatus)) { 'clean' }
            else { 'dirty-' + (Get-TextHash ($gitStatus + "`n" + $content)).ToLowerInvariant() }
        files = $items
    }
}

function Get-OutputMap([string]$root) {
    $files = @(Get-ChildItem -LiteralPath $root -File -Recurse | Where-Object {
        $_.Name -notin @('build.manifest.json', 'artifact.manifest.json') -and
        $_.FullName -notmatch '\\(bin|obj)(\\|$)'
    } | Sort-Object FullName)
    $map = [ordered]@{}
    foreach ($file in $files) {
        $relative = $file.FullName.Substring($root.Length).TrimStart('\', '/').Replace('\', '/')
        if ($relative.Contains('..') -or [IO.Path]::IsPathRooted($relative)) { throw 'artifact_relative_path_invalid' }
        if ($map.Contains($relative)) { throw 'artifact_duplicate_output' }
        $map[$relative] = Get-FileHashUpper $file.FullName
    }
    $map
}

function Get-ArtifactFingerprint($manifest) {
    $outputs = ($manifest.outputs.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ';'
    Get-TextHash (($manifest.projectId, $manifest.operationId, $manifest.agentId,
        $manifest.clientInstanceId, $manifest.sourceRevision, $manifest.dirtySourceFingerprint,
        $manifest.configuration, $manifest.targetFramework, $manifest.toolchainFingerprint,
        $manifest.dependencyFingerprint, $manifest.deploymentSlot, $manifest.loadedAssemblyFingerprint,
        $outputs) -join "`n")
}

try {
    Assert-SafeId $OperationId 'operation_id'
    Assert-SafeId $AgentId 'agent_id'
    Assert-SafeId $ClientInstanceId 'client_instance_id'
    Assert-SafeId $DeploymentSlot 'deployment_slot'
    $repoRoot = Get-Root $SourceRoot 'source_root_invalid'
    $requestedOutput = Get-Root $OutputDirectory 'build_output_root_invalid'
    $registryPath = Join-Path $repoRoot 'Build\registered-builds.json'
    $registry = Get-Content -LiteralPath $registryPath -Raw | ConvertFrom-Json
    $registration = @($registry.projects | Where-Object { $_.projectId -eq $ProjectId }) | Select-Object -First 1
    if ($null -eq $registration) { throw 'build_provider_unregistered' }
    if ($TargetFramework -ne $registration.targetFramework) { throw 'build_framework_invalid' }
    $snapshot = Get-SourceSnapshot $repoRoot
    $buildRoot = Join-Path $requestedOutput ('builds\' + $OperationId)
    if (Test-Path -LiteralPath $buildRoot) {
        if (@(Get-ChildItem -LiteralPath $buildRoot -Force).Count -gt 0) { throw 'build_output_already_exists' }
    }
    New-Item -ItemType Directory -Path $buildRoot -Force | Out-Null

    if (-not [string]::IsNullOrWhiteSpace($PrebuiltArtifactPath)) {
        $artifactRoot = Get-Root $PrebuiltArtifactPath 'prebuilt_artifact_root_invalid'
        if (-not (Test-UnderRoot $requestedOutput $artifactRoot)) { throw 'prebuilt_artifact_outside_output_root' }
        $manifestPath = Join-Path $artifactRoot 'artifact.manifest.json'
        if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) { throw 'prebuilt_manifest_missing' }
        $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
        foreach ($name in @('operationId', 'agentId', 'clientInstanceId', 'sourceRevision', 'dirtySourceFingerprint', 'deploymentSlot')) {
            if ([string]$manifest.$name -ne [string](@{ operationId = $OperationId; agentId = $AgentId; clientInstanceId = $ClientInstanceId; sourceRevision = $snapshot.sourceRevision; dirtySourceFingerprint = $snapshot.dirtySourceFingerprint; deploymentSlot = $DeploymentSlot }[$name])) {
                throw ('prebuilt_' + $name + '_mismatch')
            }
        }
        $actualOutputs = Get-OutputMap $artifactRoot
        $expectedOutputs = @{}
        $manifest.outputs.psobject.Properties | ForEach-Object { $expectedOutputs[$_.Name] = [string]$_.Value }
        if ($actualOutputs.Count -ne $expectedOutputs.Count) { throw 'prebuilt_output_set_mismatch' }
        foreach ($key in $expectedOutputs.Keys) {
            if (-not $actualOutputs.Contains($key) -or $actualOutputs[$key] -ne $expectedOutputs[$key]) { throw 'prebuilt_output_hash_mismatch' }
        }
        $result = [ordered]@{ ok = $true; status = 'OK'; code = 'prebuilt_artifact_validated'; manifest = $manifest; artifactRoot = $artifactRoot }
    }
    else {
        $projectPath = Join-Path $repoRoot $registration.projectPath.Replace('/', '\')
        if (-not (Test-Path -LiteralPath $projectPath -PathType Leaf)) { throw 'registered_project_missing' }
        $dotnet = (Get-Command dotnet -ErrorAction Stop).Source
        $buildArgs = @('build', $projectPath, '-c', $Configuration, "-p:DevBridgeGameOutputRoot=$buildRoot")
        if (-not [string]::IsNullOrWhiteSpace($RimWorldManagedDir)) { $buildArgs += "-p:RimWorldManagedDir=$RimWorldManagedDir" }
        if (-not [string]::IsNullOrWhiteSpace($RimWorldHarmonyPath)) { $buildArgs += "-p:RimWorldHarmonyPath=$RimWorldHarmonyPath" }
        $buildLines = @(& $dotnet @buildArgs 2>&1 | ForEach-Object { [string]$_ })
        if ($LASTEXITCODE -ne 0) {
            $diagnostics = @($buildLines | Where-Object { $_ -match '(?i)(error|warning)' } | Select-Object -Last 128 | ForEach-Object {
                [ordered]@{ severity = if ($_ -match '(?i)error') { 'error' } else { 'warning' }; code = 'compiler_output'; message = $_ }
            })
            $result = [ordered]@{ ok = $false; status = 'ERROR'; code = 'build_failed'; diagnostics = $diagnostics }
        }
        else {
            $outputs = Get-OutputMap $buildRoot
            if (-not $outputs.Contains($registration.outputName)) { throw 'build_output_missing' }
            $manifest = [ordered]@{
                schemaVersion = 1; projectId = $ProjectId; operationId = $OperationId; agentId = $AgentId
                clientInstanceId = $ClientInstanceId; sourceRevision = $snapshot.sourceRevision
                dirtySourceFingerprint = $snapshot.dirtySourceFingerprint; configuration = $Configuration
                targetFramework = $TargetFramework; toolchainFingerprint = Get-TextHash (($dotnet, (& $dotnet --version 2>$null)) -join '|')
                dependencyFingerprint = Get-TextHash (($RimWorldManagedDir, $RimWorldHarmonyPath) -join '|')
                deploymentSlot = $DeploymentSlot; outputs = $outputs; loadedAssemblyFingerprint = Get-TextHash (($outputs.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ';')
            }
            $manifest.artifactFingerprint = Get-ArtifactFingerprint $manifest
            $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $buildRoot 'artifact.manifest.json') -Encoding UTF8
            $result = [ordered]@{ ok = $true; status = 'OK'; code = 'trusted_build_succeeded'; manifest = $manifest; artifactRoot = $buildRoot }
        }
    }
}
catch {
    $result = Fail-Result ([string]$_.Exception.Message) 'Trusted build or prebuilt artifact validation failed.'
}

$result | ConvertTo-Json -Depth 12 -Compress
if ($script:ExitCode -ne 0) { exit $script:ExitCode }
