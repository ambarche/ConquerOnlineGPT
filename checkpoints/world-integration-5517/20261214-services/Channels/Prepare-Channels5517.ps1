$ErrorActionPreference='Stop'
$base=$PSScriptRoot
$w=Join-Path $base 'Integrated5517-20261214E'
$from=$w
$to=Join-Path $base 'Integrated5517-20261214F'
if((Test-Path $to) -or (Test-Path "$base\Candidate-Integrated5517-20261214F") -or (Test-Path "$base\Start-IntegratedChannels5517Sandbox.ps1")){throw 'Existing candidate or launcher'}
if((Get-FileHash "$from\CandidateReceipt.json").Hash -ne '4D8CF8652F6AA6BD04A16221922A59F4AA0559510C51270C50E25439741E2064'){throw 'Parent drift'}
foreach($dir in 'Before','Server','ProbeProject','Catalog','Logs','Patch'){New-Item -ItemType Directory -Path "$to\$dir" -Force|Out-Null}
foreach($d in 'Input'){
 & robocopy.exe "$from\$d" "$to\$d" /E /COPY:DAT /R:1 /W:1 /XJ /NFL /NDL /NJH /NJS /NP|Out-Null
 if($LASTEXITCODE -ge 8){throw "Copy failed $d"}
}
foreach($f in 'Server\Albetros.Game.exe','Server\StartAlbetros.Loopback5517.exe','ProbeProject\Program.cs','ProbeProject\VisualProbe.csproj','Before\Start-NpcHudMonsterVitalsSandbox.ps1','Apply-Integrated5517.ps1'){Copy-Item -LiteralPath "$from\$f" -Destination "$to\$f";if((Get-FileHash "$from\$f").Hash -ne (Get-FileHash "$to\$f").Hash){throw "Copy drift $f"}}
Copy-Item "$base\STATUS.md" "$to\Before\STATUS.md"
Copy-Item "$from\CandidateReceipt.json" "$to\Before\CandidateReceipt-E.json"
"BRANCH_COPY_PASS $to"
$orig="$base\ChatRealmRegression\Program.cs"
if((Get-FileHash $orig).Hash -ne '64AF1A97DCB8544633836B874BBAE6392B099D03558D77E2E3210F967B0E60D0'){throw 'Regression helper drift'}
$source=[IO.File]::ReadAllText($orig)
function Fragment([string]$start,[string]$stop){
 $a=$source.IndexOf($start,[StringComparison]::Ordinal)
 $b=$source.IndexOf($stop,$a,[StringComparison]::Ordinal)
 if($a -lt 0 -or $b -le $a){throw "Missing helper $start"}
 $source.Substring($a,$b-$a)
}
$helpers=(Fragment 'using System.Buffers.Binary;' '    private static async Task<int> Main(').Replace('class Program','class ChannelParticipants')
$helpers+=Fragment '    private static async Task<LoginAccountExchangeResult> AuthenticateAsync' '    private static async Task FoundAndRecruitAsync'
$helpers+=Fragment '    private static byte[] Team(' '    private static byte[] Family('
$helpers+=Fragment '    private static byte[] Packet(' '    private static async Task CheckChannelAsync'
$helpers+=$source.Substring($source.IndexOf('    private static void Require(', [StringComparison]::Ordinal))
$helpers=$helpers.Replace('private static async Task<Actor> AdmitAsync','internal static async Task<Actor> AdmitAsync').Replace('private static byte[] Team(','internal static byte[] Team(').Replace('private sealed class Actor','internal sealed class Actor').Replace('private sealed record Observation','internal sealed record Observation').Replace('private static readonly MethodInfo ReadResourceVersion','internal static readonly MethodInfo ReadResourceVersion')
[IO.File]::WriteAllText("$to\ProbeProject\ChannelParticipants.cs",$helpers,[Text.UTF8Encoding]::new($false))
$launcher="$base\Start-IntegratedText5517Sandbox.ps1"
if((Get-FileHash $launcher).Hash -ne '03F3E11F75F41D79F05EF0FE3174B6C20DD4FEEACD54435351CE8C7E3995967D'){throw 'Sandbox parent drift'}
Copy-Item $launcher "$to\Before\Start-IntegratedText5517Sandbox.ps1"
"CHANNEL_ACTORS_PASS $((Get-FileHash "$to\ProbeProject\ChannelParticipants.cs").Hash)"
