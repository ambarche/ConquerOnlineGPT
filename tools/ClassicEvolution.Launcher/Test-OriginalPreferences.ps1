$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
Add-Type -TypeDefinition 'using System;using System.Runtime.InteropServices;public static class CCEPrefsNative { [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h,uint m,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result); [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h); [DllImport("user32.dll")] public static extern int GetDlgCtrlID(IntPtr h); }'
$r='D:\CQ GPT\ClassicEvolution-Launcher-v4\Launcher\OriginalSettingsStage'
$prefs="$r\launcher-preferences.txt"
$scope=[Windows.Automation.TreeScope]::Descendants
function Open-Launcher {
 $script:p=Start-Process "$r\Classic Evolution Launcher.exe" -PassThru
 for($i=0;$i -lt 50;$i++){$p.Refresh();if($p.MainWindowHandle -ne 0){break};Start-Sleep -Milliseconds 200}
 if($p.MainWindowHandle -eq 0){throw 'No launcher window'}
 $script:w=[Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
 Start-Sleep -Milliseconds 1500
}
function Close-Launcher {if($script:p -and !$script:p.HasExited){$null=$script:p.CloseMainWindow();if(!$script:p.WaitForExit(5000)){throw 'Launcher failed to close'}}}
function Find-Control([string]$name){$cond=New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty,$name);$a=$w.FindFirst($scope,$cond);if(!$a){throw "Missing control $name"};return $a}
function Msg([IntPtr]$h,[uint32]$m,[IntPtr]$wparam,[IntPtr]$lparam){$v=[IntPtr]::Zero;$rc=[CCEPrefsNative]::SendMessageTimeout($h,$m,$wparam,$lparam,2,5000,[ref]$v);if($rc -eq [IntPtr]::Zero){throw "Message failed $m"};return $v.ToInt64()}
function Click-Control([string]$name){$a=Find-Control $name;$null=Msg ([IntPtr]$a.Current.NativeWindowHandle) 0xF5 ([IntPtr]::Zero) ([IntPtr]::Zero);Start-Sleep -Milliseconds 150}
function Find-Realm {
 foreach($a in $w.FindAll($scope,[Windows.Automation.Condition]::TrueCondition)){if($a.Current.ClassName -like 'WindowsForms10.COMBOBOX*' -and $a.Current.IsEnabled){return $a}}
 throw 'No realm combo'
}
function Set-Realm([int]$index){$a=Find-Realm;$h=[IntPtr]$a.Current.NativeWindowHandle;$null=Msg $h 0x14E ([IntPtr]$index) ([IntPtr]::Zero);$id=[CCEPrefsNative]::GetDlgCtrlID($h);$null=Msg ([CCEPrefsNative]::GetParent($h)) 0x111 ([IntPtr](65536+($id -band 65535))) $h;Start-Sleep -Milliseconds 150}
function Assert-Prefs([string]$keep,[string]$realm,[string]$auto){$actual=([IO.File]::ReadAllLines($prefs) -join '|');$expected="format=1|keepOpen=$keep|realm=$realm|autoStatus=$auto";if($actual -ne $expected){throw "Preference mismatch $actual expected $expected"}}
function Assert-Ui([int]$realm){
 $b=Find-Realm
 $v=Msg ([IntPtr]$b.Current.NativeWindowHandle) 0x147 ([IntPtr]::Zero) ([IntPtr]::Zero)
 if($v -ne $realm){throw "UI realm mismatch $v expected $realm"}
 if((Find-Control 'Play').Current.IsEnabled){throw 'Play must remain blocked for missing executable'}
}
try{
 Open-Launcher;Click-Control 'Reset preferences';Assert-Prefs 0 local 0;Assert-Ui 0
 Click-Control 'Keep launcher open after Play';Set-Realm 1;Click-Control 'Check server status on startup';Assert-Prefs 1 private 1;Assert-Ui 1
 'GUI_SAVE PASS'
 Close-Launcher;Open-Launcher;Assert-Ui 1
 $labels=$w.FindAll($scope,[Windows.Automation.Condition]::TrueCondition)|ForEach-Object {$_.Current.Name}
 if(!($labels|Where-Object {$_ -like '*169.254.68.168*9959:*'})){throw 'Auto status missing'}
 Click-Control 'Keep launcher open after Play';Assert-Prefs 0 private 1
 Click-Control 'Keep launcher open after Play';Assert-Prefs 1 private 1
 Click-Control 'Check server status on startup';Assert-Prefs 1 private 0
 Click-Control 'Check server status on startup';Assert-Prefs 1 private 1
 'RESTART_AND_AUTO_STATUS PASS'
 $lock=[IO.File]::Open($prefs,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
 try{Click-Control 'Keep launcher open after Play';Assert-Ui 1;Assert-Prefs 1 private 1}finally{$lock.Dispose()}
 Click-Control 'Keep launcher open after Play';Assert-Prefs 0 private 1
 Click-Control 'Keep launcher open after Play';Assert-Prefs 1 private 1
 'LOCKED_SAVE_ROLLBACK PASS'
 Click-Control 'Reset preferences';Assert-Prefs 0 local 0;Assert-Ui 0
 'RESET PASS'
 Close-Launcher
 [IO.File]::WriteAllLines($prefs,[string[]]@('format=1','keepOpen=1','realm=external','autoStatus=1'))
 Open-Launcher;Assert-Ui 0
 $null=Find-Control 'Invalid preferences; safe defaults loaded.'
 'INVALID_FILE_DEFAULTS PASS'
 Click-Control 'Reset preferences';Assert-Prefs 0 local 0
 'INVALID_FILE_RECOVERY PASS'
 Close-Launcher;Open-Launcher;Assert-Ui 0
 Click-Control 'Keep launcher open after Play';Assert-Prefs 1 local 0
 Click-Control 'Check server status on startup';Assert-Prefs 1 local 1
 Click-Control 'Reset preferences';Assert-Prefs 0 local 0
 'FINAL_RESTART PASS'
 'CLIENT_MARKER_EXISTS='+(Test-Path "$r\client-process.txt")
}finally{Close-Launcher}
