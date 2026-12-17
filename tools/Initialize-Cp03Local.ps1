[CmdletBinding()]
param([switch]$Cleanup)
$ErrorActionPreference='Stop'
$dir=Join-Path $env:LOCALAPPDATA 'ClassicEvolution\CP03'
$file=Join-Path $dir 'ce_cp03_native5987_test.dpapi'
if($Cleanup){if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file};return}
$null=New-Item -ItemType Directory -Force -Path $dir
if((Get-Item -LiteralPath $dir).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'CREDENTIAL_DIRECTORY_REPARSE_POINT'}
if(Test-Path -LiteralPath $file){throw 'CREDENTIAL_ALREADY_EXISTS'}
$secret=Read-Host 'Existing isolated ce_cp03_local password' -AsSecureString
try {
 if($secret.Length -eq 0){throw 'EMPTY_PASSWORD'}
 $cipher=ConvertFrom-SecureString -SecureString $secret
 $acl=New-Object Security.AccessControl.FileSecurity
 $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User
 $acl.SetAccessRuleProtection($true,$false)
 $acl.SetOwner($sid)
 $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($sid,'FullControl','Allow'))
 $stream=[IO.FileStream]::new($file,[IO.FileMode]::CreateNew,[Security.AccessControl.FileSystemRights]::Write,[IO.FileShare]::None,4096,[IO.FileOptions]::None,$acl)
 try {$writer=[IO.StreamWriter]::new($stream);try{$writer.Write($cipher)}finally{$writer.Dispose()}}finally{$stream.Dispose()}
 'DPAPI_CURRENT_USER_STORED'
}finally{$secret.Dispose();$cipher=$null}
