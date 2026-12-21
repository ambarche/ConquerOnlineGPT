from pathlib import Path
import subprocess,sys,hashlib,json
cp=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
stage=cp/'T68-GuildAttr-20261221'
compiler=Path(r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe')
test=stage/'Build'/'T68.PersistenceFixture.exe'
p=subprocess.run([str(compiler),'/nologo','/target:exe','/warnaserror+','/nowarn:0649','/optimize+',
 '/out:'+str(test),str(stage/'T68.PersistenceFixture.cs')],capture_output=True,text=True)
(stage/'Build'/'T68.FixtureCompile.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode:print('FIXTURE_COMPILE_FAIL '+(p.stdout+p.stderr)[-750:]);sys.exit(1)
p=subprocess.run([str(test)],capture_output=True,text=True)
(stage/'Build'/'T68.PersistenceFixture.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode or 'T68_ASSERTIONS=10/10' not in p.stdout:
 print('FIXTURE_TEST_FAIL '+(p.stdout+p.stderr)[-800:]);sys.exit(1)
csc=Path(r'F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe')
p=subprocess.run([str(csc),'/noconfig','@'+str(stage/'Game.rsp')],capture_output=True,text=True)
(stage/'Build'/'T68.GameBuild.log').write_text(p.stdout+p.stderr,encoding='utf-8')
exe=stage/'Build'/'Albetros.Game.exe'
if p.returncode or not exe.is_file():print('GAME_BUILD_FAIL '+(p.stdout+p.stderr)[-900:]);sys.exit(1)
warnings=[x for x in (p.stdout+p.stderr).splitlines() if 'warning CS' in x]
prev=cp/'T67-GuildDestroy-20261221'
guild_source=prev/'GuildManager.cs'
attr_source=Path(r'D:\CQ GPT\Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game\Structures\GuildAttr.cs')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest().upper()
result={'Unit':'T68','FixtureAssertions':'10/10','GameBuild':'PASS','Warnings':len(warnings),
 'BeforeGuildManagerSHA256':sha(guild_source),'AfterGuildManagerSHA256':sha(stage/'GuildManager.cs'),
 'BeforeGuildAttrSHA256':sha(attr_source),'AfterGuildAttrSHA256':sha(stage/'GuildAttr.cs'),
 'GameSHA256':sha(exe),'ActualMySQL':'NOT_RUN','ActiveServer':'NOT_TOUCHED','NativeClient':'UNCHANGED'}
(stage/'T68.Result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print('T68_GAME_BUILD=PASS')
print('T68_ASSERTIONS=10/10')
print('T68_WARNINGS='+str(len(warnings)))
print('T68_GAME_SHA256='+result['GameSHA256'])
print('NO_LIVE_PROMOTION=YES')
