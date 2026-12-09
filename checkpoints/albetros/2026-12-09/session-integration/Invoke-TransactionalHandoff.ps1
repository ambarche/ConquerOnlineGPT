$ErrorActionPreference='Stop'
$d=$PSScriptRoot
$inputs=Get-Content -Raw -LiteralPath (Join-Path $d 'HandoffRegressionInputs.json')|ConvertFrom-Json
function AssertPin($p,$hash){
 if(!(Test-Path -LiteralPath $p -PathType Leaf) -or (Get-FileHash -LiteralPath $p).Hash -ne $hash){throw "Missing or changed input: $p"}
}
$mPath=Join-Path $d 'SessionBuildInputs.json'
AssertPin $mPath $inputs.BuildManifestSHA256
$m=Get-Content -Raw -LiteralPath $mPath|ConvertFrom-Json
AssertPin $m.CompilerPath $m.CompilerSHA256
$src=Join-Path $d 'TransactionalHandoffRegression.cs'
AssertPin $src $inputs.SourceSHA256
foreach($dep in $inputs.Dependencies){AssertPin $dep.Path $dep.SHA256}
$run=Join-Path (Join-Path $d 'TransactionalRuns') ((Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $run -Force|Out-Null
$utf=New-Object System.Text.UTF8Encoding($false)
foreach($dep in $inputs.Dependencies){
 $to=Join-Path $run (Split-Path $dep.Path -Leaf)
 if(!(Test-Path -LiteralPath $to)){Copy-Item -LiteralPath $dep.Path -Destination $to}
 AssertPin $to $dep.SHA256
}
$config=@"
<?xml version="1.0" encoding="utf-8"?>
<hibernate-configuration xmlns="urn:nhibernate-configuration-2.2">
 <session-factory>
  <property name="connection.driver_class">NHibernate.Driver.MySqlDataDriver</property>
  <property name="dialect">NHibernate.Dialect.MySQLDialect</property>
  <property name="proxyfactory.factory_class">NHibernate.ByteCode.LinFu.ProxyFactoryFactory, NHibernate.ByteCode.LinFu</property>
 </session-factory>
</hibernate-configuration>
"@
[IO.File]::WriteAllText((Join-Path $run ($env:COMPUTERNAME+'.cfg.xml')),$config,$utf)
$exe=Join-Path $run 'TransactionalHandoffRegression.exe'
$rsp=Join-Path $run 'TransactionalHandoffRegression.rsp'
$lines=@('/nostdlib+','/langversion:7.3','/platform:x86','/target:exe',('/out:"'+$exe+'"'))
foreach($ref in $m.Rows|Where-Object {$_.Role -eq 'Login' -and $_.Kind -eq 'Reference'}){
 AssertPin $ref.LocalPath $ref.ExpectedSHA256
 $lines+='/reference:"'+$ref.LocalPath+'"'
}
$lines+='"'+$src+'"'
[IO.File]::WriteAllLines($rsp,[string[]]$lines,$utf)
$compileExit=$null;$testExit=$null
Push-Location -LiteralPath $run
try{
 & $m.CompilerPath /noconfig ('@'+$rsp)
 $compileExit=$LASTEXITCODE
 if($compileExit -ne 0 -or !(Test-Path -LiteralPath $exe)){throw "Fixture compilation failed: $compileExit"}
 # Interactive masked prompt; no credentials on the command line or in files.
 & $exe
 $testExit=$LASTEXITCODE
 if($testExit -ne 0){throw "Transactional fixture failed: $testExit"}
}finally{
 [IO.File]::WriteAllText((Join-Path $run 'TransactionalReceipt.json'),([ordered]@{CompileExit=$compileExit;TestExit=$testExit;SourceSHA256=$inputs.SourceSHA256;Database='ce_handoff_regression_20261209';Scope='Dedicated account table only';Status=if($compileExit -eq 0 -and $testExit -eq 0){'PASS'}else{'FAILED_OR_INCOMPLETE'}}|ConvertTo-Json),$utf)
 Pop-Location
 Write-Host "Receipt: $run\TransactionalReceipt.json"
}