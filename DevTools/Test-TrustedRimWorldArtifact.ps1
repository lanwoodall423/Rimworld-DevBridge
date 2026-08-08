[CmdletBinding()]
param(
    [string]$SourceRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$RimWorldManagedDir = $env:RIMWORLD_MANAGED_DIR,
    [string]$RimWorldHarmonyPath = $env:RIMWORLD_HARMONY_PATH
)

$ErrorActionPreference = 'Stop'
$parent = Join-Path ([IO.Path]::GetTempPath()) 'RimWorldDevBridgeStage4Tests'
if (-not (Test-Path -LiteralPath ([IO.Path]::GetTempPath()))) { throw 'temp_parent_missing' }
$root = Join-Path $parent ([Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root -Force | Out-Null
$provider = Join-Path $SourceRoot 'DevTools\Build-TrustedRimWorldArtifact.ps1'

function Invoke-Provider([string]$Output, [string]$Operation, [string]$Prebuilt = '',
    [string]$Slot = 'slot-default', [string]$Managed = $RimWorldManagedDir) {
    $arguments = @('-ProjectId', 'Lan.RimWorldDevBridge', '-OperationId', $Operation,
        '-AgentId', 'stage4-test-agent', '-ClientInstanceId', 'stage4-test-client',
        '-OutputDirectory', $Output, '-SourceRoot', $SourceRoot,
        '-RimWorldManagedDir', $Managed, '-RimWorldHarmonyPath', $RimWorldHarmonyPath,
        '-DeploymentSlot', $Slot)
    if (-not [string]::IsNullOrWhiteSpace($Prebuilt)) {
        $arguments += @('-PrebuiltArtifactPath', $Prebuilt)
    }
    $previousErrorAction = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $lines = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $provider @arguments 2>&1 |
            ForEach-Object { [string]$_ })
    }
    finally { $ErrorActionPreference = $previousErrorAction }
    if ($lines.Count -eq 0) { throw 'provider_no_result' }
    for ($index = $lines.Count - 1; $index -ge 0; $index--) {
        if ($lines[$index].TrimStart().StartsWith('{')) { return ($lines[$index] | ConvertFrom-Json) }
    }
    throw ('provider_result_invalid:' + ($lines -join '|'))
}

try {
    $firstRoot = Join-Path $root 'clean-build'
    $first = Invoke-Provider $firstRoot 'stage4-build-a'
    if ($first.ok -ne $true -or [string]::IsNullOrWhiteSpace($first.manifest.sourceRevision) -or
        [string]::IsNullOrWhiteSpace($first.manifest.dirtySourceFingerprint)) { throw 'clean_build_invalid' }
    $repeat = Invoke-Provider $firstRoot 'stage4-build-a'
    if ($repeat.code -ne 'build_output_already_exists') { throw 'stale_output_not_rejected' }

    $prebuiltRoot = Join-Path $root 'prebuilt-build'
    $prebuiltSource = Join-Path $firstRoot 'builds\stage4-build-a'
    $prebuiltTarget = Join-Path $prebuiltRoot 'prebuilt'
    New-Item -ItemType Directory -Path $prebuiltTarget -Force | Out-Null
    Copy-Item -Path (Join-Path $prebuiltSource '*') -Destination $prebuiltTarget -Recurse -Force
    $prebuilt = Invoke-Provider $prebuiltRoot 'stage4-build-a' $prebuiltTarget
    if ($prebuilt.code -ne 'prebuilt_artifact_validated') { throw 'prebuilt_validation_failed' }
    $changed = Invoke-Provider $prebuiltRoot 'stage4-build-a' $prebuiltTarget 'slot-changed'
    if ($changed.code -ne 'prebuilt_deploymentSlot_mismatch') { throw 'changed_request_accepted' }

    $failed = Invoke-Provider (Join-Path $root 'compiler-failure') 'stage4-build-failure' '' 'slot-default' (Join-Path $root 'missing-managed')
    if ($failed.code -ne 'build_failed') { throw 'compiler_failure_not_structured' }
    Write-Output 'trustedArtifact=PASS clean=PASS prebuilt=PASS stale=PASS compilerFailure=PASS'
}
finally {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
