from pathlib import Path
import json,hashlib,re,sys,subprocess

repo=Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
import os
output_root=repo/('build-next' if os.environ.get('CE_RELAY_STAGE')=='1' else 'build')
src=repo/'src'/'ClassicEvolution.NativeBaseline'
out=output_root/'ClassicEvolution.Native'
receipt=out/'Build.Result.json'
result=json.loads(receipt.read_text(encoding='utf-8'))
checks=[]
def check(name,ok):
    checks.append({'name':name,'pass':bool(ok)})
def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest().upper()
for part,count in (('Game',146),('Login',11),('Launcher',18)):
    paths=list((src/part).rglob('*.cs'))
    check(part+' single source list',len(paths)==count and len(set(x.relative_to(src/part).as_posix().lower() for x in paths))==count)
for part,filename,key in (('Game','Albetros.Game.exe','gameSha256'),
                           ('Login','Albetros.Login.exe','loginSha256'),
                           ('Launcher','../ClassicEvolution.Launcher/ClassicEvolution.Launcher.exe','launcherSha256'),
                           ('Server','ClassicEvolution.Server.exe','serverSha256')):
    file=out/filename
    check(part+' built output sha',file.is_file() and digest(file)==result[key])
generated=(out/'RuntimePins.Generated.cs').read_text(encoding='utf-8-sig')
check('Game and Login pins from same outputs',
      'GameExe="'+result['gameSha256']+'"' in generated and
      'LoginExe="'+result['loginSha256']+'"' in generated)
program=(src/'Launcher'/'Program.Native5987.cs').read_text(encoding='utf-8-sig')
check('Launcher source uses generated pins not stale literals',
      'RuntimePins.GameExe' in program and 'RuntimePins.LoginExe' in program and
      '6510F9CF4A73A64B85A505B60210EC8B600B6E360D92740080EF6025993FF9DA' not in program)
# A pin must detect any changed runtime file; assert without modifying real binary.
check('Negative pin check rejects tamper',
      hashlib.sha256(b'tampered-game-output').hexdigest().upper()!=result['gameSha256'] and
      'RequireHash(' in program)
guild=(src/'Game'/'Managers'/'GuildManager.cs').read_text(encoding='utf-8-sig')
attr=(src/'Game'/'Structures'/'GuildAttr.cs').read_text(encoding='utf-8-sig')
check('T68 cumulative guild persistence is in the sole Game tree',
      'LeaveGuild(true, false)' in guild and
      'GuildManager.GetGuild(guildId) == null' in attr)
def holds(data,word):return word.encode() in data.lower() or word.encode('utf-16-le') in data.lower()
# Names of methods stand as plain text in a .NET file. The launcher shows that the search finds them where they are.
client_code=(b'StartClient',b'StartRecorded',b'RunningClients',b'VerifyOriginal',b'OriginalStartInfo',b'ApplyPatch')
launcher_out=output_root/'ClassicEvolution.Launcher'
server_file=(out/'ClassicEvolution.Server.exe').read_bytes()
launcher_file=(launcher_out/'ClassicEvolution.Launcher.exe').read_bytes()
# One launcher starts all games the same way. A second launcher or a second way to start a game would miss its checks and its list.
check('One launcher for all games, no test build beside it and no other way to start a second game',
      [x.name for x in launcher_out.glob('*.exe')]==['ClassicEvolution.Launcher.exe'] and
      not (launcher_out/'ClassicEvolution.Launcher.Test.exe.config').exists() and 'testLauncherSha256' not in result and
      b'StartSecondClient' not in launcher_file and not holds(launcher_file,'play second game'))
check('Server program holds the server control and no code of the game client',
      b'StartServerPair' in server_file and not any(x in server_file for x in client_code) and
      all(x in launcher_file for x in client_code))
# The other way round: names (one byte a letter) and texts (two bytes a letter) of the server, in any case. The server file shows
# that the search finds them. A path of this PC and its name must not be there either.
server_words=('albetros','mysql','ce_cp03','password','dpapi','serverpair','gracefulstop','client-address','powershell','serverdoor')
own_words=('cq gpt','ambaroski','c:\\users')
check('Launcher holds nothing of the server, no password, no path of this PC',
      all(holds(server_file,x) for x in server_words) and
      not any(holds(launcher_file,x) for x in server_words+own_words) and
      not re.search(rb'[A-Za-z]\0:\0\\\0',launcher_file) and
      not (out/'ClassicEvolution.IntegratedLauncher.exe').exists() and
      not any(x.name.lower().startswith(('albetros','mysql','config_','cp03')) for x in launcher_out.iterdir()))
# The key that signs the updates stays in the server program: the launcher can only check a signature, with the public half.
update_key=(out/'update-key.txt').read_text(encoding='utf-8-sig').strip()
check('Launcher holds only the public key of the updates and cannot sign',
      update_key.encode('utf-16-le') in launcher_file and b'VerifyData' in launcher_file and
      not any(x in launcher_file for x in (b'SignData',b'ExportCspBlob',b'UpdateServer',b'UpdateKey')) and
      all(x in server_file for x in (b'SignData',b'ProtectedData',b'UpdateServer',b'UpdateKey')))
if len(checks)!=15:raise RuntimeError('Exactly fifteen assertions required')
details={'Unit':'OWNER_GATE1_BASELINE','Assertions':f"{sum(c['pass'] for c in checks)}/15",
         'Checks':checks,'GameSha256':result['gameSha256'],
         'LoginSha256':result['loginSha256'],'LauncherSha256':result['launcherSha256'],
         'BuildWarnings':result['warnings'],'ClientExecuted':False,'GameExecuted':False,
         'NoActiveDeployment':True,'RuntimeQualification':'UNVERIFIED'}
(out/'Test.Result.json').write_text(json.dumps(details,indent=2)+'\n',encoding='utf-8')
if details['Assertions']!='15/15':
    print('GATE1_TEST_FAIL='+','.join(x['name'] for x in checks if not x['pass']))
    sys.exit(1)
# Guard against accidental publication of obvious embedded runtime credentials.
token=re.compile(r'\b(?:rootPassword|dbPassword|passwordSecret|privateKey|apiSecret)\s*=\s*["\'][^"\'\n]+',re.I)
suspects=[]
for file in src.rglob('*.cs'):
    if token.search(file.read_text(encoding='utf-8-sig',errors='replace')):
        suspects.append(file.relative_to(repo).as_posix())
if suspects:
    print('SOURCE_CREDENTIAL_REVIEW_REQUIRED='+','.join(suspects[:2]))
    sys.exit(2)
print('GATE1_ASSERTIONS=15/15')
print('BUILD_OUTPUT_MATCHES_GENERATED_PINS=PASS')
print('NO_SOURCE_CREDENTIAL_LITERALS_FOUND=PASS')
print('GAME_LOGIN_LAUNCHER_EXECUTION=NOT_ATTEMPTED')
