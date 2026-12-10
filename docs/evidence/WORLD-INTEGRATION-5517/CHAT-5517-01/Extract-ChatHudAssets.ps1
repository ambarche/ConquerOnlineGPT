$ErrorActionPreference='Stop'
$dest=Join-Path $PSScriptRoot 'ChatHudAssets'
New-Item -ItemType Directory -Path $dest -Force | Out-Null
$f=[IO.File]::OpenRead('D:\CQ GPT\5517 client\data.wdf')
$r=[IO.BinaryReader]::new($f)
$found=@{}
try {
$m=$r.ReadUInt32();$n=$r.ReadUInt32();$o=$r.ReadUInt32()
if($m -ne 0x57444650 -or $n -gt 100000 -or [long]$o+16L*$n -gt $f.Length){throw 'Unsupported WDF'}
$f.Position=$o
$want=@{[uint32]2220267943='DialogTalk1';[uint32]3942927733='DialogTalk2';[uint32]740158125='DialogTalk3';[uint32]3568259125='DialogTalk4';[uint32]136835502='TalkBtnSend';[uint32]2970247970='TalkBtnClear';[uint32]1394589445='TalkBtnG';[uint32]2012007081='TalkBtnS';[uint32]3719578286='TalkBtnD';[uint32]539331154='TalkBtnB';[uint32]389358390='TalkBtnH';[uint32]2908809990='TalkBtnF';[uint32]3144749573='TalkBtnList'}
for($i=0;$i -lt $n;$i++){
$uid=$r.ReadUInt32();$pos=$r.ReadUInt32();$len=$r.ReadUInt32();$reserved=$r.ReadUInt32()
if($want.ContainsKey($uid)){
$back=$f.Position
if($len -lt 128 -or $len -gt 4194304 -or [long]$pos+$len -gt $o){throw 'Bad entry'}
$f.Position=$pos;$data=$r.ReadBytes($len)
if([BitConverter]::ToUInt32($data,0) -ne 0x20534444){throw 'Not DDS'}
$name=$want[$uid]
if($found.ContainsKey($name)){throw 'Duplicate entry'}
$found[$name]=$true
[IO.File]::WriteAllBytes((Join-Path $dest ($name+'.dds')),$data)
$f.Position=$back
}}
if($found.Count -ne $want.Count){throw 'Missing artwork'}
}finally{$r.Dispose();$f.Dispose()}
Get-ChildItem $dest -Filter *.dds | Get-FileHash -Algorithm SHA256 | Format-Table -AutoSize
