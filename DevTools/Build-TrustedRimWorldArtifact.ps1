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
        $_.Name -notin @('build.manifest.json', 'artifact.manifest.json', 'artifact.manifest.txt') -and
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

function Get-OutputEntries($outputs) {
    if ($null -eq $outputs) { return @() }
    if ($outputs -is [System.Collections.IDictionary]) {
        return @($outputs.GetEnumerator() | ForEach-Object {
            [pscustomobject]@{ Name = [string]$_.Key; Value = [string]$_.Value }
        })
    }
    return @($outputs.psobject.Properties | ForEach-Object {
        [pscustomobject]@{ Name = [string]$_.Name; Value = [string]$_.Value }
    })
}

function Get-ArtifactFingerprint($manifest) {
    $outputs = (Get-OutputEntries $manifest.outputs | Sort-Object Name | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ';'
    $assemblies = if ($manifest.assemblies) {
        ($manifest.assemblies | Sort-Object relativePath | ForEach-Object {
            "$($_.assemblyName)|$($_.assemblyVersion)|$($_.moduleVersionId)|$($_.sha256)|$($_.relativePath)"
        }) -join "`n"
    } else { '' }
    Get-TextHash (($manifest.sourceRevision, $manifest.dirtySourceFingerprint,
        $manifest.configuration, $manifest.targetFramework, $manifest.dependencyFingerprint,
        $manifest.modFingerprint, $manifest.modLoadOrderFingerprint, $manifest.deploymentSlot,
        $manifest.operationId, $manifest.agentId, $manifest.loadedAssemblyFingerprint,
        $manifest.provenance, $manifest.buildProvider, $manifest.toolchainFingerprint,
        $manifest.buildFingerprint, $outputs, $assemblies) -join "`n")
}

function Get-LoadedAssemblyFingerprint([string]$root, $outputs) {
    $assemblies = @()
    foreach ($output in Get-OutputEntries $outputs | Sort-Object Name) {
        if ([IO.Path]::GetExtension($output.Name) -ne '.dll') { continue }
        $path = Join-Path $root $output.Name
        try {
            $name = [Reflection.AssemblyName]::GetAssemblyName($path)
            $loaded = [Reflection.Assembly]::ReflectionOnlyLoadFrom($path)
            $assemblies += [ordered]@{
                assemblyName = $name.Name; assemblyVersion = [string]$name.Version
                moduleVersionId = [string]$loaded.ManifestModule.ModuleVersionId
                sha256 = $output.Value; relativePath = $output.Name
            }
        }
        catch { }
    }
    $script:LoadedAssemblyMetadata = @($assemblies)
    if ($assemblies.Count -gt 0) {
        return Get-TextHash (($assemblies | Sort-Object relativePath | ForEach-Object {
            "$($_.assemblyName)|$($_.assemblyVersion)|$($_.moduleVersionId)|$($_.sha256)|$($_.relativePath)"
        }) -join "`n")
    }
    return Get-TextHash ("no-assemblies`n" + ((Get-OutputEntries $outputs | Sort-Object Name | ForEach-Object {
        "$($_.Name)=$($_.Value)"
    }) -join "`n"))
}

function Write-ArtifactManifestText([string]$root, $manifest) {
    $lines = @(
        "schemaVersion=1", "projectId=$($manifest.projectId)", "operationId=$($manifest.operationId)",
        "agentId=$($manifest.agentId)", "clientInstanceId=$($manifest.clientInstanceId)",
        "sourceRevision=$($manifest.sourceRevision)", "dirtySourceFingerprint=$($manifest.dirtySourceFingerprint)",
        "configuration=$($manifest.configuration)", "targetFramework=$($manifest.targetFramework)",
        "dependencyFingerprint=$($manifest.dependencyFingerprint)", "modFingerprint=$($manifest.modFingerprint)",
        "modLoadOrderFingerprint=$($manifest.modLoadOrderFingerprint)", "deploymentSlot=$($manifest.deploymentSlot)",
        "buildProvider=$($manifest.buildProvider)", "toolchainFingerprint=$($manifest.toolchainFingerprint)",
        "buildFingerprint=$($manifest.buildFingerprint)", "loadedAssemblyFingerprint=$($manifest.loadedAssemblyFingerprint)",
        "artifactFingerprint=$($manifest.artifactFingerprint)", "provenance=$($manifest.provenance)"
    )
    foreach ($output in $manifest.outputs.GetEnumerator() | Sort-Object Name) { $lines += "output=$($output.Name)|$($output.Value)" }
    Set-Content -LiteralPath (Join-Path $root 'artifact.manifest.txt') -Value $lines -Encoding UTF8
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
    $dotnet = (Get-Command dotnet -ErrorAction Stop).Source
    $toolchainFingerprint = Get-TextHash (($dotnet, (& $dotnet --version 2>$null)) -join '|')
    $dependencyFingerprint = Get-TextHash (($RimWorldManagedDir, $RimWorldHarmonyPath) -join '|')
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
        foreach ($name in @('projectId', 'operationId', 'agentId', 'clientInstanceId', 'sourceRevision', 'dirtySourceFingerprint',
            'configuration', 'targetFramework', 'dependencyFingerprint', 'deploymentSlot', 'buildProvider',
            'toolchainFingerprint', 'buildFingerprint', 'provenance')) {
            if ([string]$manifest.$name -ne [string](@{ operationId = $OperationId; agentId = $AgentId; clientInstanceId = $ClientInstanceId; sourceRevision = $snapshot.sourceRevision; dirtySourceFingerprint = $snapshot.dirtySourceFingerprint; deploymentSlot = $DeploymentSlot }[$name])) {
                $expected = switch ($name) {
                    'projectId' { $ProjectId }
                    'configuration' { $Configuration }
                    'targetFramework' { $TargetFramework }
                    'dependencyFingerprint' { $dependencyFingerprint }
                    'buildProvider' { 'dotnet-registered-project' }
                    'toolchainFingerprint' { $toolchainFingerprint }
                    'provenance' { "trusted-build|$ProjectId|$OperationId|$AgentId|$ClientInstanceId" }
                    'buildFingerprint' { Get-TextHash (($snapshot.sourceRevision, $snapshot.dirtySourceFingerprint, $Configuration, $TargetFramework, $dependencyFingerprint, $toolchainFingerprint) -join "`n") }
                    default { @{ operationId = $OperationId; agentId = $AgentId; clientInstanceId = $ClientInstanceId; sourceRevision = $snapshot.sourceRevision; dirtySourceFingerprint = $snapshot.dirtySourceFingerprint; deploymentSlot = $DeploymentSlot }[$name] }
                }
                if ([string]$manifest.$name -ne [string]$expected) { throw ('prebuilt_' + $name + '_mismatch') }
            }
        }
        $actualOutputs = Get-OutputMap $artifactRoot
        $expectedOutputs = @{}
        $manifest.outputs.psobject.Properties | ForEach-Object { $expectedOutputs[$_.Name] = [string]$_.Value }
        if ($actualOutputs.Count -ne $expectedOutputs.Count) { throw 'prebuilt_output_set_mismatch' }
        if (-not $expectedOutputs.Contains($registration.outputName) -or $expectedOutputs.Count -ne 1) { throw 'prebuilt_output_set_mismatch' }
        foreach ($key in $expectedOutputs.Keys) {
            if (-not $actualOutputs.Contains($key) -or $actualOutputs[$key] -ne $expectedOutputs[$key]) { throw 'prebuilt_output_hash_mismatch' }
        }
        $declaredLoaded = [string]$manifest.loadedAssemblyFingerprint
        $actualLoaded = Get-LoadedAssemblyFingerprint $artifactRoot $actualOutputs
        $manifest.assemblies = @($script:LoadedAssemblyMetadata)
        $manifest.loadedAssemblyFingerprint = $actualLoaded
        if ($declaredLoaded -ne [string]$actualLoaded) { throw 'prebuilt_loaded_fingerprint_mismatch' }
        $computedArtifact = Get-ArtifactFingerprint $manifest
        if ([string]$manifest.artifactFingerprint -ne [string]$computedArtifact) { throw 'prebuilt_artifact_fingerprint_mismatch' }
        $result = [ordered]@{ ok = $true; status = 'OK'; code = 'prebuilt_artifact_validated'; manifest = $manifest; artifactRoot = $artifactRoot }
    }
    else {
        $projectPath = Join-Path $repoRoot $registration.projectPath.Replace('/', '\')
        if (-not (Test-Path -LiteralPath $projectPath -PathType Leaf)) { throw 'registered_project_missing' }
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
                modFingerprint = ''; modLoadOrderFingerprint = ''; deploymentSlot = $DeploymentSlot
                buildProvider = 'dotnet-registered-project'; buildFingerprint = ''
                producingOperationId = $OperationId; producingAgentId = $AgentId
                provenance = "trusted-build|$ProjectId|$OperationId|$AgentId|$ClientInstanceId"
                outputs = $outputs; assemblies = @()
            }
            $manifest.loadedAssemblyFingerprint = Get-LoadedAssemblyFingerprint $buildRoot $outputs
            $manifest.assemblies = @($script:LoadedAssemblyMetadata)
            $manifest.buildFingerprint = Get-TextHash (($manifest.sourceRevision, $manifest.dirtySourceFingerprint,
                $manifest.configuration, $manifest.targetFramework, $manifest.dependencyFingerprint,
                $manifest.toolchainFingerprint) -join "`n")
            $manifest.artifactFingerprint = Get-ArtifactFingerprint $manifest
            $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $buildRoot 'artifact.manifest.json') -Encoding UTF8
            Write-ArtifactManifestText $buildRoot $manifest
            $result = [ordered]@{ ok = $true; status = 'OK'; code = 'trusted_build_succeeded'; manifest = $manifest; artifactRoot = $buildRoot }
        }
    }
}
catch {
    $result = Fail-Result ([string]$_.Exception.Message) 'Trusted build or prebuilt artifact validation failed.'
}

$result | ConvertTo-Json -Depth 12 -Compress
if ($script:ExitCode -ne 0) { exit $script:ExitCode }
