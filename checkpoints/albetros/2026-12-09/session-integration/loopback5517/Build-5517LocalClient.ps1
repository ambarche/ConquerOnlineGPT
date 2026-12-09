param([Parameter(Mandatory=$true)][string]$AuthorityFile)
$ErrorActionPreference='Stop'
$h='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
$src=Join-Path $h 'OpenConquerClient-cd02479394581d3dad23c6094fd39a0fae6af2e3'
$dotnet=Join-Path $h 'dotnet\dotnet.exe'
$project=Join-Path $src 'src\OpenConquer.Client\OpenConquer.Client.csproj'
$authority=(Resolve-Path -LiteralPath $AuthorityFile).Path
$a=Get-Content -LiteralPath $authority -Raw|ConvertFrom-Json
if($a.catalogUri -cne 'https://localhost/realms.json' -or $a.signatureUri -cne 'https://localhost/realms.sig' -or [string]::IsNullOrWhiteSpace($a.publicKeySpki)){throw 'Unexpected authority configuration'}
if(!(Test-Path -LiteralPath (Join-Path (Split-Path $project -Parent) 'obj\project.assets.json'))){throw 'Existing restored assets are missing'}
$output=Join-Path $h ('SessionIntegration06-Client-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
if(Test-Path -LiteralPath $output){throw 'Output already exists'}
Push-Location -LiteralPath $src
try {
  & $dotnet build $project -c Release --no-restore -o $output "-p:OpenConquerCatalogAuthorityFile=$authority" '-p:OpenConquerLocalRealmAuthority=true'
  $exit=$LASTEXITCODE
  if($exit -ne 0){throw "Client build failed: $exit"}
  $dll=Join-Path $output 'OpenConquer.Client.dll'
  if(!(Test-Path -LiteralPath $dll -PathType Leaf)){throw 'Client output missing'}
  $receipt=[ordered]@{ExitCode=$exit;AuthoritySHA256=(Get-FileHash -LiteralPath $authority).Hash;ClientSHA256=(Get-FileHash -LiteralPath $dll).Hash;Output=$output;RuntimeTested=$false}
  [IO.File]::WriteAllText((Join-Path $output 'Session06ClientBuildReceipt.json'),($receipt|ConvertTo-Json),(New-Object System.Text.UTF8Encoding($false)))
  Write-Host "CLIENT BUILD SUCCESS: $output"
}finally{Pop-Location}