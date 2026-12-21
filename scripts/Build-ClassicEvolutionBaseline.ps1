[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$build=Join-Path $PSScriptRoot 'Run-ClassicEvolutionBaselineBuild.py'
$test=Join-Path $PSScriptRoot 'Test-ClassicEvolutionBaseline.py'
if(-not(Test-Path -LiteralPath $build) -or -not(Test-Path -LiteralPath $test)){throw 'Approved build/test script missing'}
& py -3.13 $build
if($LASTEXITCODE -ne 0){throw 'ONE native baseline build failed; no runtime or launcher promotion'}
& py -3.13 $test
if($LASTEXITCODE -ne 0){throw 'ONE native baseline checks failed; no runtime or launcher promotion'}
Write-Output 'NATIVE_BASELINE_BUILD_AND_TEST_PASS; NO_CLIENT_OR_SERVER_STARTED'
