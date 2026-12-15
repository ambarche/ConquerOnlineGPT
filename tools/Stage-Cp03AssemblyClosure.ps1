# Stage only the already-reviewed CP03 server assemblies. No deployment or execution.
[CmdletBinding()]
param([string]$ValidationRoot = 'D:\CQ GPT\Albetros-Validation')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$session = Join-Path $ValidationRoot 'SessionIntegration-20261209'
$manifestPath = Join-Path $ValidationRoot 'FinalLauncherIntegrationQualification-20261206\IntegrationManifest.review.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$receipt = Get-Content -LiteralPath (Join-Path $session 'PairStagingReceipt.json') -Raw | ConvertFrom-Json
$inputs = Get-Content -LiteralPath (Join-Path $session 'SessionBuildInputs.json') -Raw | ConvertFrom-Json
$stage = Join-Path $session 'PairStaging-20261209\Candidate'
$plan = @{}
function Add-Assembly([string]$Role,[string]$Source,[string]$Name,[string]$Hash) {
    if ($Role -notin @('Game','Login') -or $Name -ne [IO.Path]::GetFileName($Name) -or
        [IO.Path]::GetExtension($Name) -notin @('.dll','.exe') -or $Hash -notmatch '^[A-Fa-f0-9]{64}$') {
        throw "Invalid reviewed assembly mapping: $Role/$Name"
    }
    $key = "$Role/$Name"
    if ($plan.ContainsKey($key)) { throw "Duplicate mapping: $key" }
    $plan[$key] = [pscustomobject]@{ Role=$Role; Name=$Name; Source=$Source; Hash=$Hash;
        Destination=(Join-Path (Join-Path $stage $Role) $Name) }
}
foreach ($row in $receipt.StagedPairFiles) {
    Add-Assembly $row.Role $row.Staged $row.File $row.CandidateSHA256
    if ((Get-FileHash -LiteralPath $row.Rollback).Hash -ne $row.RollbackSHA256) { throw "Rollback mismatch: $($row.File)" }
}
foreach ($row in $manifest.files) {
    $name = [IO.Path]::GetFileName($row.destination)
    if (!$plan.ContainsKey("$($row.role)/$name")) {
        Add-Assembly $row.role $row.source $name $row.candidateSha256
    }
}
foreach ($row in @($manifest.preserveStaticDependencies) + @($manifest.dynamicCandidates)) {
    $name = [IO.Path]::GetFileName($row.path)
    if (!$plan.ContainsKey("$($row.role)/$name")) {
        Add-Assembly $row.role $row.path $name $row.sha256
    }
}
# Validate every source and any existing stage destination before writing.
foreach ($row in $plan.Values) {
    if ((Get-FileHash -LiteralPath $row.Source).Hash -ne $row.Hash) { throw "Source mismatch: $($row.Role)/$($row.Name)" }
    if (Test-Path -LiteralPath $row.Destination) {
        if ((Get-FileHash -LiteralPath $row.Destination).Hash -ne $row.Hash) { throw "Existing stage mismatch: $($row.Role)/$($row.Name)" }
    }
}
$framework = @('mscorlib.dll','Microsoft.CSharp.dll','System.dll','System.Core.dll','System.Configuration.dll',
    'System.Data.dll','System.Data.DataSetExtensions.dll','System.Drawing.dll','System.Numerics.dll',
    'System.Windows.Forms.dll','System.Xml.dll','System.Xml.Linq.dll')
$directCount = 0
foreach ($row in $inputs.Rows) {
    if ($row.Kind -eq 'Source') { continue }
    $name = [IO.Path]::GetFileName($row.LocalPath)
    if ($framework -contains $name) { continue }
    $key = "$($row.Role)/$name"
    if (!$plan.ContainsKey($key)) {
        # BenchmarkTool is absent from the old runtime review but pinned in the exact compiler inputs.
        if ($key -ne "Game/BenchmarkTool.dll" -or $row.Kind -ne "Reference") { throw "Direct reference missing from review: $key" }
        Add-Assembly $row.Role $row.LocalPath $name $row.ExpectedSHA256
        $extra = $plan[$key]
        if ((Get-FileHash -LiteralPath $extra.Source).Hash -ne $extra.Hash) { throw "Source mismatch: $key" }
        if ((Test-Path -LiteralPath $extra.Destination) -and (Get-FileHash -LiteralPath $extra.Destination).Hash -ne $extra.Hash) { throw "Existing stage mismatch: $key" }
    }
    $expected = if ($row.Kind -eq 'GeneratedGameReference') { (Get-FileHash -LiteralPath $row.LocalPath).Hash } else { $row.ExpectedSHA256 }
    if ($plan[$key].Hash -ne $expected) { throw "Direct reference mismatch: $key" }
    $directCount++
}
$copied = 0
foreach ($row in ($plan.Values | Sort-Object Role,Name)) {
    if (!(Test-Path -LiteralPath $row.Destination)) {
        Copy-Item -LiteralPath $row.Source -Destination $row.Destination -ErrorAction Stop
        $copied++
    }
    if ((Get-FileHash -LiteralPath $row.Destination).Hash -ne $row.Hash) { throw "Stage verification failed: $($row.Name)" }
}
[pscustomobject]@{ Result='ASSEMBLY_STAGE_PASS'; Assemblies=$plan.Count; Copied=$copied;
    DirectNonFrameworkReferences=$directCount; ConfigsCopied=0; RuntimeStarted=$false;
    RightsComplete=$manifest.rightsComplete; DeploymentAllowed=$false } | ConvertTo-Json -Compress
