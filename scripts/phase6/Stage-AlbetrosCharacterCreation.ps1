param(
 [Parameter(Mandatory=$true)][string]$GameRoot,
 [Parameter(Mandatory=$true)][string]$Stage
)
$ErrorActionPreference='Stop'
if(Test-Path -LiteralPath $Stage){throw 'Stage already exists; use a fresh directory.'}
$GameRoot=(Resolve-Path -LiteralPath $GameRoot).Path
$Stage=[IO.Path]::GetFullPath($Stage)
if($Stage.StartsWith($GameRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Stage must be outside live game directory.'}
function Replace-One([string]$s,[string]$pattern,[string]$replacement){
 $rx=[regex]::new($pattern)
 if($rx.Matches($s).Count -ne 1){throw "Unexpected source layout: $pattern"}
 return $rx.Replace($s,[System.Text.RegularExpressions.MatchEvaluator]{param($m) $replacement},1)
}
$handlerPath=Join-Path $GameRoot 'Packet\PacketHandler.cs'
$dbPath=Join-Path $GameRoot 'Database\Database.cs'
$h=[IO.File]::ReadAllText($handlerPath)
$h=$h.Replace([string][char]13,'')
$db=[IO.File]::ReadAllText($dbPath).Replace([string][char]13,'')
$h=Replace-One $h '(?m)^        public Player user;$' "        public Player user;`n        private bool pendingCharacterCreation;"
$h=Replace-One $h '(?m)^(\s*)case 1001:\n\s*\{\n\s*byte PacketType = packet\[4\];// packet reader[ \t]*$' @'
                        case 1001:
                            {
                                if (!pendingCharacterCreation || user.UID == 0 || packet.Length < 13)
                                    return;
                                byte PacketType = packet[4];
'@
$h=Replace-One $h '(?m)^(\s*)CreatePlayerPacket msg = ptr;\n\s*user.Name = msg.FirstName;$' @'
                                                if (packet.Length < 100 || BitConverter.ToUInt16(packet, 0) < 92)
                                                    return;
                                                CreatePlayerPacket msg = ptr;
                                                user.Name = msg.FirstName;
'@
$h=Replace-One $h '(?ms)^[ \t]*if\(user\.Create\(msg\)\).*?^[ \t]*Console\.WriteLine\("Failed making char"\);' @'
                                                // Consume the creation opportunity before persistence.
                                                pendingCharacterCreation = false;
                                                if (user.Create(msg) && Database.CreatePlayer(user))
                                                {
                                                    var response = new TalkPacket("SYSTEM", "ALLUSERS", "ANSWER_OK", string.Empty, 0xffffff, ChatType.Register);
                                                    user.Send(response);
                                                    // Re-enter through the existing authenticated login path.
                                                    user.Disconnect(false);
                                                    return;
                                                }
                                                user.SendPopupMsg("Character creation failed. Please log in again.");
                                                user.Disconnect(false);
                                                return;
'@
$h=Replace-One $h '(?m)^                        case 1052://login request\n                            \{$' @'
                        case 1052://login request
                            {
                                pendingCharacterCreation = false;
'@
$h=Replace-One $h '(?m)^([ \t]*var response = new TalkPacket\("SYSTEM", "ALLUSERS", "NEW_ROLE", string.Empty, 0xffffff, ChatType.Entrance\);)$' @'
                                    pendingCharacterCreation = true;
                                    var response = new TalkPacket("SYSTEM", "ALLUSERS", "NEW_ROLE", string.Empty, 0xffffff, ChatType.Entrance);
'@
$db=Replace-One $db '(?m)^([ \t]*)\.Insert\("Reborns", 2\)$' '                    .Insert("Reborns", 0)'
New-Item -ItemType Directory -Path $Stage | Out-Null
$stagedHandler=Join-Path $Stage 'PacketHandler.cs'
$stagedDb=Join-Path $Stage 'Database.cs'
[IO.File]::WriteAllText($stagedHandler,$h)
[IO.File]::WriteAllText($stagedDb,$db)
[xml]$proj=Get-Content -LiteralPath (Join-Path $GameRoot 'Albetros.Game.csproj')
$ns=New-Object System.Xml.XmlNamespaceManager($proj.NameTable)
$ns.AddNamespace('p',$proj.DocumentElement.NamespaceURI)
$bin=Join-Path $GameRoot 'bin\Debug'
$refs=@('Albetros.Core.dll','Albetros.Encryption.dll','msvcrt.dll','BenchmarkTool.dll','DMapLoader.dll','IronPython.dll','ManagedOpenSsl.dll','Microsoft.Scripting.dll','MySqlHandler.dll','NHibernate.dll')
$argsList=@('/nologo','/target:exe','/platform:x86','/unsafe','/define:DEBUG,TRACE','/out:"'+(Join-Path $Stage 'Albetros.Game.exe')+'"')
foreach($ref in $refs){$p=Join-Path $bin $ref; if(!(Test-Path -LiteralPath $p)){throw "Missing reference $ref"}; $argsList+='/r:"'+$p+'"'}
foreach($ref in @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Xml.Linq.dll','System.Data.DataSetExtensions.dll','Microsoft.CSharp.dll','System.Data.dll','System.Xml.dll')){$argsList+='/r:'+$ref}
foreach($node in $proj.SelectNodes('//p:Compile',$ns)){
 $p=Join-Path $GameRoot $node.Include
 if($p -eq $handlerPath){$p=$stagedHandler}
 if($p -eq $dbPath){$p=$stagedDb}
 if(!(Test-Path -LiteralPath $p)){throw "Missing source $p"}
 $argsList+='"'+$p+'"'
}
$rsp=Join-Path $Stage 'compile.rsp'
[IO.File]::WriteAllLines($rsp,[string[]]$argsList)
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $csc "@$rsp" 2>&1 | Out-File (Join-Path $Stage 'build.log')
$exitCode=$LASTEXITCODE
"BUILD_EXIT=$exitCode"
if($exitCode -ne 0){Get-Content -LiteralPath (Join-Path $Stage 'build.log') -Tail 20;exit $exitCode}
Get-FileHash -Algorithm SHA256 -LiteralPath $stagedHandler,$stagedDb,(Join-Path $Stage 'Albetros.Game.exe') | Format-List Hash,Path
