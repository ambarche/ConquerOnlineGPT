[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root='D:\CQ GPT'
$repo=Join-Path $root 'GIT-ConquerOnlineGPT\ConquerOnlineGPT'
$source=Join-Path $root 'Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game\Packet\Strings\[1004] Talk.cs'
$fixture=Join-Path $repo 'checkpoints\albetros\2026-12-04\NativeGameplayChatFixture.cs'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$stage=Join-Path $root 'Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03\Chat5517-Fixture'
$utf=New-Object Text.UTF8Encoding($false)
if((Get-FileHash -LiteralPath $source).Hash -ne 'EF8EB1327CAE640569E2BFF883B66DBEE2679A9BFEC0336E0BEB5BA6505F9CDD'){throw 'T08_CURRENT_TALK_SOURCE_CHANGED'}
$gameRsp=[IO.File]::ReadAllText((Join-Path $root 'Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03\Combat5517-Respawn5517\Game.rsp'))
if(!$gameRsp.Contains('"'+$source+'"')){throw 'T08_NOT_CUMULATIVE_SOURCE'}
$actual=[IO.File]::ReadAllText($source)
$copy=[IO.File]::ReadAllText($fixture)
foreach($name in 'TryReadChatStrings','TryDecodeNativeGameplayChat','EncodeNativeGameplayChat'){
 $re='(?ms)^[ \t]{8,9}(?:private|internal) static [^\r\n]+\b'+[regex]::Escape($name)+'\([^\r\n]*\)\s*\{.*?^        \}'
 $a=[regex]::Matches($actual,$re)
 $b=[regex]::Matches($copy,$re)
 if($a.Count -ne 1 -or $b.Count -ne 1){throw "T08_METHOD_MISSING_$name"}
 $normA=$a[0].Value.TrimStart().Replace([string][char]13,'')
 $normB=$b[0].Value.TrimStart().Replace([string][char]13,'')
 if($normA -ne $normB){throw "T08_FIXTURE_SNAPSHOT_DIFFERS_$name"}
}
$null=New-Item -Path $stage -ItemType Directory -Force
$exe=Join-Path $stage 'NativeGameplayChatFixture.exe'
$out=@(& $compiler '/noconfig' '/target:exe' ('/out:'+$exe) $fixture 2>&1)
if($LASTEXITCODE -ne 0){$out|Select-Object -Last 12;throw 'T08_COMPILE_FAILED'}
$tested=@(& $exe 2>&1)
if($LASTEXITCODE -ne 0 -or !(($tested -join ' ') -match 'NATIVE_GAMEPLAY_CHAT_FIXTURE_PASS (\d+)')){$tested|Select-Object -Last 10;throw 'T08_FIXTURE_FAILED'}
$checks=[int]$Matches[1]
if($checks -lt 18){throw 'T08_TOO_FEW_CHECKS'}
$receipt=[ordered]@{Unit='T08';Status='PASS';Checks=$checks;SourceSHA256=(Get-FileHash -LiteralPath $source).Hash;VerifiedMethods=@('TryReadChatStrings','TryDecodeNativeGameplayChat','EncodeNativeGameplayChat');Scope='Native5987 chat wire codec only, not end-to-end 5517 whisper gameplay';NetworkContact=$false;Client='UNCHANGED'}
[IO.File]::WriteAllText((Join-Path $stage 'T08-result.json'),($receipt|ConvertTo-Json -Depth 3),$utf)
Write-Output "T08_NATIVE_CHAT_FIXTURE_PASS_$checks"
