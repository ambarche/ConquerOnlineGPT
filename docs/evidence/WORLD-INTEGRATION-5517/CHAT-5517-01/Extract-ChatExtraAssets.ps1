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
$want=@{[uint32]2852820617='TalkBtnLog';[uint32]4193493257='TalkBtnAct';[uint32]3660055866='TalkBtnAdd1'}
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
foreach($name in $found.Keys){$p=Join-Path $dest ($name+'.dds');$data=[IO.File]::ReadAllBytes($p);"{0} {1}x{2} {3}" -f $name,[BitConverter]::ToUInt32($data,16),[BitConverter]::ToUInt32($data,12),(Get-FileHash -LiteralPath $p).Hash}
