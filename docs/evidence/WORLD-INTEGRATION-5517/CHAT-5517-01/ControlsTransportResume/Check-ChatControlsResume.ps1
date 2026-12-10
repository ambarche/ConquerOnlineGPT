$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$base=Join-Path $b 'Candidate-ChatIntegratedQA'
$stage=Join-Path $b 'Candidate-ChatControlsResume'
$probe=Join-Path $b 'ChatControlsResumeProbe'
if(Test-Path $stage){throw 'candidate exists'}
Copy-Item -LiteralPath $base -Destination $stage -Recurse
Copy-Item -LiteralPath "$b\Source\src\OpenConquer.Client\bin\Release\net10.0\OpenConquer.Client.dll" -Destination "$stage\OpenConquer.Client.dll" -Force
New-Item -ItemType Directory $probe -Force | Out-Null
$t=[IO.File]::ReadAllText("$b\ChatIntegratedProbe\ChatIntegratedProbe.csproj").Replace('Candidate-ChatIntegratedQA','Candidate-ChatControlsResume')
[IO.File]::WriteAllText("$probe\ChatControlsResumeProbe.csproj",$t)
$p=[IO.File]::ReadAllText("$b\ChatIntegratedProbe\Program.cs")
$p=$p.Replace('Console.WriteLine($"CLIENT TOTAL {n} PASS");',@'
var add=new WorldServicesView();
int attempts=0;
bool AddClick(int x,int y,string[]? rec=null)=>add.ClickChatControl(x,y,()=>attempts++,()=>{},rec,"Hero");
Check(art.Images.ContainsKey("TalkBtnAdd1"),"original Add sprite decoded");
Check(!add.SaveRecipient("Hero"),"broadcast Add rejected");
add.SelectChannel(2001);
Check(!add.SaveRecipient("Hero"),"empty Add rejected");
foreach(char c in "Hero")add.Text(c);
Check(!add.SaveRecipient("Hero"),"self Add rejected");
add=new WorldServicesView();
add.SelectChannel(2001);
foreach(char c in "Friend")add.Text(c);
Check(AddClick(149,6)&&add.RecipientChoices([]).SequenceEqual(new[]{"Friend"}),"Add stores entered recipient");
Check(add.SaveRecipient("Hero")&&add.RecipientChoices(new[]{"FRIEND","Other"}).SequenceEqual(new[]{"Friend","Other"}),"saved/recent case-insensitive dedup");
AddClick(18,7,new[]{"Other"});
Check(add.ChatPopupOpen&&add.RecentOpen,"recipient popup visible");
add.Text('x');
Check(add.Recipient=="Friend","popup prevents hidden recipient edits");
Check(AddClick(600,7)&&attempts==0&&!add.ChatPopupOpen,"popup outside click cannot send");
add.SelectChannel(2000);
Check(!add.SaveRecipient("Hero"),"Add never changes broadcast channel");
Check(new WorldServicesView().RecipientChoices([]).Length==0,"recipient list not shared across world sessions");
Console.WriteLine($"CLIENT TOTAL {n} PASS");
'@)
[IO.File]::WriteAllText("$probe\Program.cs",$p)
$d='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\dotnet.exe'
Push-Location $probe
try{& $d run -c Release 2>&1 | Tee-Object "$b\ChatControlsResumeProbe.log";if($LASTEXITCODE){throw 'probe failed'}}finally{Pop-Location}
Get-FileHash -LiteralPath "$stage\OpenConquer.Client.dll" | Select-Object Hash
