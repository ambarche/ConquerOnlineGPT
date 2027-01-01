from pathlib import Path
import hashlib,json,re,shutil,subprocess,os,sys,datetime

repo=Path(__file__).resolve().parent.parent
output_root=repo/('build-next' if os.environ.get('CE_RELAY_STAGE')=='1' else 'build')
cp=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
base=Path(r'D:\CQ GPT\Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source')
game_base=base/'Albetros.Game'
login_base=base/'Albetros.Login'
tree=repo/'src'/'ClassicEvolution.NativeBaseline'
out=output_root/'ClassicEvolution.Native'
g_rsp=cp/'T68-GuildAttr-20261221'/'Game.rsp'
l_rsp=cp/'Build-v4'/'Login.rsp'
a_rsp=cp/'Launcher.rsp'
if not all(x.is_file() for x in (g_rsp,l_rsp,a_rsp)):
    raise SystemExit('FAIL original RSP source not found')
compiler=Path(r'F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe')
if not compiler.is_file():raise SystemExit('FAIL Roslyn compiler missing')
def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest().upper()
def sources(rsp):
    return [Path(p) for p in re.findall(r'"([^"]+\.cs)"',rsp)]
game_rsp=g_rsp.read_text(encoding='utf-8-sig')
login_rsp=l_rsp.read_text(encoding='utf-8-sig')
launcher_rsp=a_rsp.read_text(encoding='utf-8-sig')
game_sources=sources(game_rsp)
login_sources=sources(login_rsp)
launcher_sources=sources(launcher_rsp)
if len(game_sources)!=146 or len(login_sources)!=11 or len(launcher_sources)!=11:
    raise SystemExit('FAIL source manifest drift: '+str((len(game_sources),len(login_sources),len(launcher_sources))))
specific={'Handler.cs':Path('Handlers/Attack/Handler.cs'),
          'Monster.cs':Path('Objects/Monster.cs'),
          'MonsterThread.cs':Path('Threads/MonsterThread.cs')}
def destination(original,baseline,group):
    if original.name=='Cp03LocalGameCredential.cs' and group=='Login':
        return tree/group/original.name
    try:rel=original.relative_to(baseline)
    except ValueError:
        matches=list(baseline.rglob(original.name))
        if original.name in specific and group=='Game':
            rel=specific[original.name]
        elif len(matches)==1:
            rel=matches[0].relative_to(baseline)
        else:
            raise RuntimeError('Ambiguous overlay source: '+str(original)+' matches='+str(len(matches)))
    return tree/group/rel
changed_since_import=[]
def copy_owned(original,destination):
    # This folder is the only source (AGENTS.md). The old copy outside it is used once,
    # for a file that is not here yet; later edits are reviewed and recorded through Work.ps1 and Git.
    if destination.exists():
        if original.is_file() and sha(destination)!=sha(original):
            changed_since_import.append(destination.relative_to(tree).as_posix())
        return
    if not original.is_file():raise RuntimeError('Missing source: '+str(original))
    destination.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(original,destination)
manifest=[]
game_mapping={}
login_mapping={}
for group,srcs,root in [('Game',game_sources,game_base),('Login',login_sources,login_base)]:
    target_mapping=game_mapping if group=='Game' else login_mapping
    for original in srcs:
        x=original
        # Keep old response-file path for replacement, copy from approved repo-owned tool.
        if x.name=='Cp03LocalGameCredential.cs':
            x=repo/'tools'/'Cp03LocalGameCredential.cs'
        dest=destination(x,root,group)
        if dest in target_mapping.values():raise RuntimeError('Duplicate source destination: '+str(dest))
        copy_owned(x,dest)
        target_mapping[str(original)]=dest
        manifest.append({'group':group,'file':dest.relative_to(tree).as_posix(),
                         'origin':str(original),'sha256':sha(dest)})
launcher_map={}
for x in launcher_sources:
    if not x.is_file():raise RuntimeError('Missing native launcher source: '+str(x))
    dest=tree/'Launcher'/x.name
    if x.name!='Program.Native5987.cs':
        copy_owned(x,dest)
    else:
        if not dest.is_file():
            text=x.read_text(encoding='utf-8-sig')
            # Pin generation is part of this single build pipeline, never hardcoded to old versions.
            old=re.search(r'const string Runtime=@"[^"]+";',text)
            if not old:raise RuntimeError('Original launcher runtime path changed')
            text=text[:old.start()]+'static readonly string Runtime=AppDomain.CurrentDomain.BaseDirectory;'+text[old.end():]
            d=re.search(r'static string Dir\(string role\)\s*\{return Path.Combine\(Runtime,role\);\}',text)
            if not d:raise RuntimeError('Launcher Dir contract changed')
            text=text[:d.start()]+'static string Dir(string role){return Runtime;}'+text[d.end():]
            def change_pin(m):
                arg=m.group(1)
                filename=m.group(2)
                ref='RuntimePins.'+{'Albetros.Game.exe':'GameExe','Albetros.Login.exe':'LoginExe'}.get(filename,re.sub('[^A-Za-z0-9]','',filename))
                if ref not in pin_props:pin_props.append(ref)
                return 'RequireHash('+arg+','+ref+');'
            pin_props=[]
            pat=r'RequireHash\((Path.Combine\(Dir\("[^"]+"\),"([^"]+)"\)),\"[A-F0-9]{64}\"\);'
            text,num=re.subn(pat,change_pin,text)
            if num<10:raise RuntimeError('Expected >=10 embedded startup file hashes, got '+str(num))
            text,n1=re.subn(r'const string ConfigHash="[A-F0-9]{64}";','static readonly string ConfigHash=RuntimePins.SharedConfig;',text)
            text,n2=re.subn(r'const string XmlHash="[A-F0-9]{64}";','static readonly string XmlHash=RuntimePins.SharedConfigXml;',text)
            if n1!=1 or n2!=1:raise RuntimeError('Expected two compile-time config hash literals')
            text,n3=re.subn(r'RequireHash\(exe\+"\.config","[A-F0-9]{64}"\);',
                'RequireHash(exe+".config",role=="Game"?RuntimePins.GameExeConfig:RuntimePins.LoginExeConfig);',text)
            if n3!=1:raise RuntimeError('Expected single executable .config pin')
            dest.parent.mkdir(parents=True,exist_ok=True)
            dest.write_text(text,encoding='utf-8')
        if 'RuntimePins.SharedConfig' not in dest.read_text(encoding='utf-8-sig'):
            raise RuntimeError('Launcher source not generated from baseline pins')
    launcher_map[str(x)]=dest
# Two programs (docs/DECISION.md, 2026-12-23). ClassicEvolution.Server.exe is for the owner alone: the server files and its own
# window, no file that knows the game client. ClassicEvolution.Launcher.exe is for every player: the client files, none of the server.
# Every source belongs to one of them; only the pins of the client (its name, version and address) belong to both.
server_shared={'IntegratedAlbetrosLifecycle.cs','BoundPort.cs','PrivateEndpoint.cs','BlockedInstallationPins.cs','Program.Native5987.cs','Cp03Smoke.cs'}
player_sources={'Launcher.cs','OriginalBaseline.cs','NewGenerationProfile.cs','NewGenerationInstallation.cs','OriginalRepair.cs','BlockedInstallationPins.cs'}
server_window=tree/'Launcher'/'ServerWindow.cs'
# Updates (part S3): the format of the signed list is in both programs, the key and the giving out only in the server program.
update_list=tree/'Launcher'/'Updates.cs';update_server=tree/'Launcher'/'UpdateServer.cs';update_client=tree/'Launcher'/'LauncherUpdates.cs'
# Players on other PCs (part S5): the passage is in both programs, the door only in the server program, the way to it only in the launcher.
passage=tree/'Launcher'/'Passage.cs';server_door=tree/'Launcher'/'ServerDoor.cs';launcher_road=tree/'Launcher'/'LauncherRoad.cs'
if not all(x.is_file() for x in (server_window,update_list,update_server,update_client,passage,server_door,launcher_road)):raise RuntimeError('Server window, update or passage source missing')
if server_shared|player_sources!={x.name for x in launcher_map.values()} or server_shared&player_sources!={'BlockedInstallationPins.cs'}:
    raise RuntimeError('Sources of the two programs changed')
print('CHANGED_SINCE_IMPORT='+str(len(changed_since_import))+' '+' '.join(changed_since_import))
# Verify exactly one materialized version of each source.
for group in ('Game','Login','Launcher'):
    n=len(list((tree/group).rglob('*.cs')))
    target={'Game':146,'Login':11,'Launcher':18}[group] # 11 of the launcher, ServerWindow.cs, three for the updates and three for players on other PCs
    if n!=target:raise RuntimeError('Unexpected duplicate '+group+' sources: '+str(n))
out.mkdir(parents=True,exist_ok=True)
def rewrite_rsp(text,refs,dest_exe):
    for old,new in refs.items():
        literal='"'+str(old)+'"'
        if literal not in text:raise RuntimeError('Missing RSP source path '+str(old))
        text=text.replace(literal,'"'+str(new)+'"')
    updated,n=re.subn(r'/out:"[^"]+"',lambda m:'/out:"'+str(dest_exe)+'"',text)
    if n!=1:raise RuntimeError('RSP /out count '+str(n))
    return updated
game_exe=out/'Albetros.Game.exe'
login_exe=out/'Albetros.Login.exe'
# The launcher has its own folder without any server file. It is the only one: it starts up to ten games itself, so no test build is left.
launcher_out=output_root/'ClassicEvolution.Launcher';launcher_out.mkdir(parents=True,exist_ok=True)
launcher_exe=launcher_out/'ClassicEvolution.Launcher.exe'
old_test_launcher_exe=launcher_out/'ClassicEvolution.Launcher.Test.exe' # the test build with Play second game, before 2026-12-24
old_launcher_exe=out/'ClassicEvolution.IntegratedLauncher.exe' # the combined program before part S2
server_exe=out/'ClassicEvolution.Server.exe'
bot_exe=out/'ClassicEvolution.Bot.exe'
# The test player with the real game window (BOT8): the launcher's sources with another start, in a folder of its own, never in the player package.
bot_window_out=output_root/'ClassicEvolution.BotWindow';bot_window_out.mkdir(parents=True,exist_ok=True)
bot_window_exe=bot_window_out/'ClassicEvolution.BotWindow.exe'
# Windows lets a running program be renamed. So a build works while the owner's launcher or servers are open, and
# nobody can start an old launcher beside new server files. If the build fails, the old set comes back.
replaced=output_root/'replaced';replaced.mkdir(parents=True,exist_ok=True)
for kept in replaced.iterdir():
    try:kept.unlink()
    except PermissionError:pass # still running
moved={}
def put_back(kind,error,trace):
    for program,kept in reversed(list(moved.items())): # the launcher last, beside a complete old set
        program.unlink(missing_ok=True);kept.rename(program)
    sys.__excepthook__(kind,error,trace)
sys.excepthook=put_back
for program in (launcher_exe,old_test_launcher_exe,old_launcher_exe,server_exe,bot_exe,bot_window_exe,game_exe,login_exe,out/'Client-Address.ps1'): # all that changes and is checked by a program
    if program.exists():
        kept=replaced/(datetime.datetime.now().strftime('%H%M%S%f-')+program.name)
        program.rename(kept);moved[program]=kept
game_rsp_new=rewrite_rsp(game_rsp,game_mapping,game_exe)
login_rsp_new=rewrite_rsp(login_rsp,login_mapping,login_exe)
# Login uses the Game assembly from THIS cumulative compilation.
old=r'/reference:"D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03\Runtime-v3\Game\Albetros.Game.exe"'
if old not in login_rsp_new:raise RuntimeError('Login Game assembly reference drift')
login_rsp_new=login_rsp_new.replace(old,'/reference:"'+str(game_exe)+'"')
login_rsp_file=out/'Login.rsp'
game_rsp_file=out/'Game.rsp'
game_rsp_file.write_text(game_rsp_new,encoding='utf-8')
login_rsp_file.write_text(login_rsp_new,encoding='utf-8')
def compile_unit(unit,rsp):
    p=subprocess.run([str(compiler),'/noconfig','@'+str(rsp)],capture_output=True,text=True)
    (out/(unit+'.build.log')).write_text(p.stdout+p.stderr,encoding='utf-8')
    if p.returncode:
        raise RuntimeError(unit+' build failed: '+(p.stdout+p.stderr)[-650:])
    return sum('warning CS' in line for line in (p.stdout+p.stderr).splitlines())
warn_game=compile_unit('Game',game_rsp_file)
warn_login=compile_unit('Login',login_rsp_file)
if not game_exe.is_file() or not login_exe.is_file():raise RuntimeError('Game/Login build outputs missing')
# Produce ONE build-folder runtime assembly closure from the verified RSP references.
used={}
for rsp in (game_rsp_new,login_rsp_new,launcher_rsp):
    for source in re.findall(r'/reference:"([^"]+)"',rsp):
        ref=Path(source)
        if ref.name in ('Albetros.Game.exe','Albetros.Login.exe'):continue
        if ref.name.lower().startswith(('system.','microsoft.csharp')) or ref.name.lower() in ('mscorlib.dll','system.dll'):
            continue
        if not ref.is_file():raise RuntimeError('Runtime reference missing '+str(ref))
        if ref.name in used and used[ref.name]!=sha(ref):
            raise RuntimeError('Conflicting runtime DLL: '+ref.name+' (halt rather than overwrite)')
        used[ref.name]=sha(ref)
        dest=out/ref.name
        if dest.exists() and sha(dest)!=sha(ref):raise RuntimeError('Existing output DLL mismatch: '+ref.name)
        if not dest.exists():shutil.copy2(ref,dest)
# Configs are machine-specific, copied ONLY into the isolated build, no in-place active edits.
original=Path(r'D:\CQ GPT\Albetros1.1 source')
computer=os.environ.get('COMPUTERNAME','AMBAROSKI')
# Everything the two servers read at run time: the isolated test realm ce_cp03_native5987_test,
# never the active one. build\ is not in Git.
runtime=cp/'Runtime-v3'/'Game'
for name in (f'config_{computer}.cfg',f'{computer}.cfg.xml','cp03-db-scope.cfg'):
    shutil.copy2(runtime/name,out/name)
for f in runtime.glob('*.dll'):
    if not (out/f.name).exists():shutil.copy2(f,out/f.name)
    if sha(out/f.name)!=sha(f):raise RuntimeError('Existing output DLL mismatch: '+f.name)
for folder in ('Map','Misc','NPCs'):
    data=[f for f in (runtime/folder).rglob('*') if f.is_file()]
    if not data:raise RuntimeError('Server data missing: '+folder)
    for f in data:
        dest=out/f.relative_to(runtime);a=f.stat();b=dest.stat() if dest.is_file() else None
        if b is None or (a.st_size,a.st_mtime_ns)!=(b.st_size,b.st_mtime_ns):
            dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(f,dest)
# The game password of cp03test, encrypted for the owner's Windows account. Copied, never opened.
account=cp/'Runtime-v4'/'Login'/'cp03-test-account.dpapi'
if account.is_file():shutil.copy2(account,out/account.name)
else:(out/account.name).unlink(missing_ok=True)
print('GAME_ACCOUNT cp03test='+('READY' if account.is_file() else 'MISSING, run tools\\Invoke-Cp03TestAccount.ps1'))
configs=['Albetros.Game.exe.config','Albetros.Login.exe.config']
for name in configs:
    role='Login' if name.startswith('Albetros.Login') else 'Game'
    f=original/f'Albetros.{role}'/'bin'/'Debug'/name
    if not f.is_file():raise RuntimeError('Private runtime config missing: '+str(f))
    dest=out/name
    if dest.exists() and sha(dest)!=sha(f):raise RuntimeError('Output config mismatch: '+name)
    if not dest.exists():shutil.copy2(f,dest)
# The server program opens the database itself and needs the same library versions as the servers. The launcher only needs Windows' .NET.
shutil.copy2(out/'Albetros.Game.exe.config',out/(server_exe.name+'.config'))
(launcher_out/(launcher_exe.name+'.config')).write_text('<?xml version="1.0" encoding="utf-8"?>\n<configuration>\n  <startup>\n'
    '    <supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8" />\n  </startup>\n</configuration>\n',encoding='utf-8')
# Pin the existing owner-verified V10 manifest; never generate a manifest
# from arbitrary client files because that would approve untrusted content.
v10_manifest=cp/'Build-v10-BatchVerify-20261218'/'original-client-manifest.txt'
v10_locator=cp/'Build-v10-BatchVerify-20261218'/'new-generation-local.txt'
verified_manifest_sha='0A78EC63D968DE55D2F870B6C9E38C666FAFE40DF41DE9CDD0F33C3A4F67D263'
if sha(v10_manifest)!=verified_manifest_sha:
    raise RuntimeError('Approved V10 manifest SHA changed; fail closed')
staged_client=Path('D:/CQ GPT/ClientCandidates/5987-PEQualifiedStage-20261218/Client')
if v10_locator.read_text(encoding='utf-8-sig').strip()!=str(staged_client):
    raise RuntimeError('Owner V10 staged-client locator changed')
if sha(staged_client.parent/'original-client-manifest.txt')!=verified_manifest_sha:
    raise RuntimeError("Staged client manifest differs from approved V10")
# What the 5987 client shows in shops that the server also has, and the item types behind it. The files are taken from
# the client copy only after their hashes match the manifest; build\\ is not in Git.
pinned={l.split(b'|',1)[1].decode('utf-8-sig').lower():l[:64].decode() for l in v10_manifest.read_bytes().splitlines()}
# The owner's launcher installs his signed updates in this same client copy. Exactly those bytes are accepted here too and stay
# there; the launcher checks the signature of this list each time.
installed_update=staged_client/'update-state'/'installed.txt'
updated={}
if installed_update.is_file():
    for l in installed_update.read_text(encoding='utf-8').split('\n')[3:-2]:
        size,digest,path=l.split('|',2);updated[path.lower()]=digest
def client_ini(name):
    f=staged_client/'ini'/name
    if sha(f) not in (pinned['ini\\'+name.lower()],updated.get('ini\\'+name.lower())):raise RuntimeError('Client file differs from the manifest: '+name)
    return f.read_bytes()
def shop_lists(text):
    lists={};current=None
    for line in text.splitlines():
        m=re.match(r'\s*ID\s*=\s*(\d+)',line)
        if m:current=lists.setdefault(int(m.group(1)),[]);continue
        m=re.match(r'\s*(?:Item\d+\s*=\s*)?(\d{5,8})',line)
        if m and current is not None and int(m.group(1)) not in current:current.append(int(m.group(1)))
    return lists
server_shops=shop_lists((out/'Misc'/'Shop.dat').read_text('latin1'))
server_mall=shop_lists((out/'Misc'/'emoneyshop.ini').read_text('latin1'))
shop_sources={}
for name in ('Shop.dat','emoneyshopv2.ini'):
    key='ini\\'+name.lower()
    source=next((f for f in (staged_client.parent/'owner-ini'/name,staged_client/'ini'/name)
                 if f.is_file() and sha(f)==pinned[key]),None)
    if source is None:raise RuntimeError('Missing original shop: '+name)
    shop_sources[name]=source.read_bytes()
client_shops=shop_lists(shop_sources['Shop.dat'].decode('latin1'))
client_shops[2888]=shop_lists(shop_sources['emoneyshopv2.ini'].decode('latin1'))[2888]
# FG3/MA1: check the guide's distinct item IDs. Test-NativeItems checks prices and VIP levels.
import configparser
forge_guide=configparser.ConfigParser(interpolation=None,comment_prefixes=('//',';','#'))
forge_guide.read_string(client_ini('equipguideshop.ini').decode('latin1'))
forge_types=set()
for page in range(forge_guide.getint('EquipGuideShopInfo','Num')):
    row=forge_guide[str(page)]
    for slot in range(row.getint('ItemAmount')):
        forge_types.add(row.getint('ItemTypeId'+str(slot)))
if forge_types!={1088001,1088000,730001,730003,730006,1200005,723694,723695,700073}:
    raise RuntimeError('Review changed 5987 Forge offers')
if 1200005 not in client_shops[2888]:client_shops[2888].append(1200005)
server_shops[2888]=server_mall[2888]
more={k:[i for i in v if i not in server_shops[k]] for k,v in client_shops.items() if k in server_shops}
(out/'Misc'/'Client5987Shops.txt').write_text(''.join(' '.join(map(str,[k]+v))+'\n' for k,v in sorted(more.items()) if v),encoding='ascii')
# Walls of the maps as this client has them; the server refuses any other set (Kernel.NativeMapsHash).
import native_maps
maps_hash=re.search(r'NativeMapsHash = "([0-9A-F]{64})"',(tree/'Game'/'Kernel.cs').read_text(encoding='utf-8-sig')).group(1)
if not native_maps.verified(out/'Native5987Maps',maps_hash):
    made=native_maps.write(staged_client,pinned,out/'Map'/'Map'/'smap',out/'Native5987Maps')
    if made!=maps_hash:raise RuntimeError('Maps of the client gave '+made+', Kernel.cs expects '+maps_hash)
print('CLIENT_MAPS=PASS '+str(sum(line.startswith('map/smap/') for line in (out/'Native5987Maps'/'maps.txt').read_text('ascii').splitlines())))
# itemtype.dat: the cipher of the client, seed 9527 (docs/SOURCE_MAP.md), with a period of 128 bytes.
def transform_dat(raw,encode=False):
    plain=bytearray(len(raw));seed=9527
    for i in range(128):
        seed=(seed*214013+2531011)&0xffffffff;k=((seed>>16)&0x7fff)%256;r=i%8
        if encode:
            table=bytes(( ((c<<r)|(c>>(8-r))) & 255 ) ^ k for c in range(256))
        else:
            table=bytes((((c^k)<<(8-r))|((c^k)>>r))&255 for c in range(256))
        plain[i::128]=raw[i::128].translate(table)
    return plain
def client_dat(name):
    return transform_dat(client_ini(name))
plain=client_dat('itemtype.dat')
# MA1: patch only ToughDrill's emoney_price in the same staged item table as TS1.
def mall_drill(data,price=b'1890'):
    lines=data.split(b'\n')
    ids=[i for i,row in enumerate(lines) if row.startswith(b'1200005@@')]
    if len(ids)!=1:raise RuntimeError('Expected a single ToughDrill row')
    fields=lines[ids[0]].split(b'@@')
    if len(fields)<58 or fields[37] not in (b'1990',b'1890'):
        raise RuntimeError('Review ToughDrill mall price')
    fields[37]=price
    lines[ids[0]]=b'@@'.join(fields)
    return b'\n'.join(lines)
# TS1. Preserve the original encoding and line endings. ShopFile.AddClientTypes reads field 47.
def gate_update(data):
    gates={str(i).encode() for i in range(1060020,1060025)}
    lines=data.split(b'\n')
    seen=set()
    for n,line in enumerate(lines):
        gate=bytes(line.partition(b'@@')[0])
        if gate not in gates:continue
        fields=line.split(b'@@')
        if gate in seen or len(fields)<58 or fields[47] not in (b'10',b'5',b'0'):
            raise RuntimeError('Unexpected 5987 city gate row: '+gate.decode())
        seen.add(gate)
        fields[47]=b'5'
        lines[n]=b'@@'.join(fields)
    if seen!=gates:raise RuntimeError('Missing 5987 city gate')
    patched=b'\n'.join(lines)
    encoded=transform_dat(patched,True)
    if transform_dat(encoded)!=patched:raise RuntimeError('City gate update did not round trip')
    return encoded
# The staged client may already have MA1. Restore the old price only in the TS1 fixture.
(output_root/'TS1-before-MA1.dat').write_bytes(gate_update(mall_drill(plain,b'1990')))
plain=mall_drill(plain)
gate_file=out/'Misc'/'CityGateItemtype.dat'
gate_file.write_bytes(gate_update(plain))
# RC1: 5987 Control.Ani comments name the legacy keys requested by Conquer.exe.
# Accept the original or our exact append after the owner installs the update.
control=(staged_client/'ani'/'Control.Ani').read_bytes()
aliases=b'\r\n'
for button in (b'AllBtn',b'OtherBtn'):
    block=re.findall(rb'(?m)^\[Xinshop_'+button+rb'\](\r?\nFrameAmount=3\r?\nFrame0=[^\r\n]+\r?\nFrame1=[^\r\n]+\r?\nFrame2=[^\r\n]+\r?\n)',control)
    if len(block)!=1:raise RuntimeError('Unexpected 5987 shop frames')
    aliases+=b'[Shop_'+button+b']'+block[0]+b'\r\n'
base=control.removesuffix(aliases)
if hashlib.sha256(base).hexdigest().upper()!=pinned[r'ani\control.ani']:
    raise RuntimeError('Unexpected 5987 Control.Ani')
shop_art=out/'Misc'/'ShopControl.Ani'
shop_art.write_bytes(base+aliases)
kinds={138,139,144,145,148,511,611,612,613,617}
wanted={i for v in more.values() for i in v}
wanted.update(forge_types)  # FG3 offers do not automatically become mall stock.
wanted.update({711444,720985})  # WT1 quest types only, no new shop entries
rows=[l for l in plain.decode('gbk','replace').splitlines() if l.split('@@',1)[0].isdigit() and
      (int(l.split('@@',1)[0]) in wanted or int(l.split('@@',1)[0])//1000 in kinds)]
if len(rows)<2800:raise RuntimeError('The item types of the client could not be read')
(out/'Misc'/'Client5987Itemtypes.txt').write_text('\n'.join(rows)+'\n',encoding='utf-8')
# IT1: names only. Never import extra gameplay rows or overwrite Albetros stats.
display_names = [fields[0]+'@@'+fields[1] for line in plain.decode('gbk','replace').splitlines()
                 for fields in [line.split('@@',2)] if len(fields)==3 and fields[0].isdigit() and fields[1]]
(out/'Misc'/'Client5987Names.txt').write_text('\n'.join(display_names)+'\n',encoding='utf-8')
# The bonus of +1 to +12 for the same kinds. Without 511: the original rule gives scythes the rows of 555, which the database has.
additions=[l for l in client_ini('ItemAdd.ini').decode('ascii').splitlines() if l[:6].isdigit() and int(l[:3]) in kinds-{511}]
if len(additions)!=3960:raise RuntimeError('The plus bonus of the client could not be read: '+str(len(additions)))
(out/'Misc'/'Client5987ItemAdditions.txt').write_text('\n'.join(additions)+'\n',encoding='ascii')
# Chances of the Forging window, "id@@kind@@level@@quality@@hundredths of a percent": 7 and 8 level, 9 quality (Composition.cs).
rates=[l.split('@@')[1:5] for l in client_dat('item_value_type.dat').decode('latin1').splitlines() if re.match(r'\d+@@[789]@@\d+@@\d+@@\d+',l)]
if {r[0] for r in rates}!={'7','8','9'}:raise RuntimeError('The upgrade chances of the client could not be read: '+str(len(rates)))
(out/'Misc'/'Client5987UpgradeRates.txt').write_text(''.join(' '.join(str(int(re.match(r'\d+',v).group())) for v in r)+'\n' for r in rates),encoding='ascii')
print('CLIENT_SHOPS=PASS shops='+str(sum(1 for v in more.values() if v))+' items='+str(len(wanted))+' types='+str(len(rows)))
# The owner authorized deletion of EXACTLY these five staged files.
# Derive from the existing SHA-qualified V10 manifest, never from an untrusted
# file walk. Deny any additional removal or file-list disagreement at Verify.
approved_absent={
    'msvcp60.dll','microsoft.vc90.mfc\\mfcm90.dll',
    'ndist.dll','ndsound.dll','net.dll'
}
# The owner's own Conquer.exe takes the place of the patch 5986 file (docs/DECISION.md, 2026-12-22).
patch_conquer=b'79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223'
owner_conquer=re.search(r'EntryHash="([A-F0-9]{64})"',(tree/'Launcher'/'BlockedInstallationPins.cs').read_text(encoding='utf-8-sig')).group(1).encode()
replaced=0
if sha(staged_client/'Conquer.exe')!=owner_conquer.decode():
    raise RuntimeError("The client copy does not hold the owner's Conquer.exe")
# His Conquer.exe is the one of patch 5986, but the GUI.ini in his folder belongs to another version: it has no place for
# window 634 (Forging) and window 335 (+N), so Forging opened with size 0. The two files come from the official patch 5986
# on this PC, the same place as its Conquer.exe. His own two are kept beside the client copy, in owner-ini.
patch_ini=Path('D:/CQ GPT/ClientCandidates/5987-Repair-Isolated-20261217/5986/ini')
patch_gui={'GUI.ini':'18740E8BC83778E9128816C74084343DD73E4FF05ADB948BB5156AFD4E72BBFA',
           'GUI800X600.ini':'0A917CDF3AA4A920A187A3BE34DCEC63B11FCA6E05FAD222F98055FE339A4A02'}
for name,want in patch_gui.items():
    if sha(patch_ini/name)!=want:raise RuntimeError('Patch 5986 file changed: '+name)
    if sha(staged_client/'ini'/name) not in (want,pinned['ini\\'+name.lower()],updated.get('ini\\'+name.lower())):raise RuntimeError('Client file differs from the manifest: '+name)
gui_lines={'ini\\'+name.lower():want for name,want in patch_gui.items()}
# The makers of the client gave up their address newgenerationco.com. It now shows the page of a stranger, with scripts, inside the
# window of the game (Bulletin Board, "Script Error"). In the client copy these files open an empty page instead; the owner's
# own files stay beside the copy, in owner-ini. When he has a page of his own, its address goes here.
dead_page,own_page=b'http://newgenerationco.com/',b'about:blank'
page_files={}
# Keep the complete catalogue above for GM commands. Filter only the player files.
rules=(tree/'Game'/'Structures'/'Itemtype.cs').read_text('utf-8-sig').split('class ClosedClasses',1)[1]
closed=re.search(r'bool Closed\s*=\s*(true|false);',rules)[1]=='true'
def closed_set(field):
    return set(map(int,re.findall(r'\d+',re.search(field+r'\s*=.*?\{([^}]+)',rules)[1])))
closed_kinds,closed_packs=closed_set('Kinds'),closed_set('Packs')
prof_items=set()
for line in plain.decode('gbk','replace').splitlines():
    cols=line.split('@@',3)
    if len(cols)>2 and cols[0].isdigit() and cols[2].isdigit() and 60<=int(cols[2])<90:
        prof_items.add(int(cols[0]))
def hidden(i):
    return i//1000 in closed_kinds or i in closed_packs or i in prof_items
def filter_shop(section):
    count=0
    def retain(m):
        nonlocal count
        if hidden(int(m[2])):return b''
        count+=1
        return b'Item'+str(count-1).encode()+m[1]
    result=re.sub(rb'(?m)^[ \t]*Item\d+([ \t]*=[ \t]*(\d+)[^\n]*\n?)',retain,section)
    if result==section:return section
    result,n=re.subn(rb'(?m)^ItemAmount=\d+',b'ItemAmount='+str(count).encode(),result)
    if n!=1:raise RuntimeError('Shop count missing')
    return result
def visible_shops(name,data):
    if name=='Shop.dat':
        return b''.join(map(filter_shop,re.split(rb'(?m)(?=^\[Shop\d+\])',data)))
    return re.sub(rb'(?m)^[ \t]*(\d{5,8})\b[^\n]*\n?',lambda m:b'' if hidden(int(m[1])) else m[0],data)
for name,original in shop_sources.items():
    key='ini\\'+name.lower()
    filtered=visible_shops(name,original)
    data=filtered if closed else original
    # IC1: 03:45:34 client log, Item2152153 has no ItemMinIcon and the
    # server cannot sell it. Promote the same mall's hot gem in slot zero.
    # Leave stock, prices and the other eight recommendations intact.
    previous_mall=None
    if name=='emoneyshopv2.ini':
        hot=re.search(rb'(?m)^(700073 item\|hot)[ \t]*\r?$',data)
        if not hot:raise RuntimeError('Missing mall hot gem')
        data,n=re.subn(rb'(?m)^Item0=2152153 item\|new Market~Both X-Men~New~Item(?=\r?$)',
                       b'Item0='+hot[1],data)
        if n!=1:raise RuntimeError('Unexpected mall recommendation')
        previous_mall=hashlib.sha256(data).hexdigest().upper()  # exact pre-MA1 IC1 output from pinned inputs
        # MA1: insert one ASCII line in the base mall, preserving the original byte encoding and line endings.
        stock,marker,rest=data.partition(b'[recommend]')
        if not marker or not stock.startswith(b'ID=2888') or re.search(rb'(?m)^1200005\b',stock):
            raise RuntimeError('Unexpected 5987 mall layout')
        stock,n=re.subn(rb'(?m)^(1088001 item[^\r\n]*)(\r?\n)',
                        rb'\g<1>\g<2>' + b'1200005 item Use~in~Forging~on~the~Socket~page.' + rb'\2',stock)
        if n!=1:raise RuntimeError('Missing or repeated mall Meteor')
        data=stock+marker+rest
    digest=hashlib.sha256(data).hexdigest().upper()
    target=staged_client/'ini'/name
    if sha(target) not in (pinned[key],hashlib.sha256(filtered).hexdigest().upper(),previous_mall,digest,updated.get(key)):
        raise RuntimeError('Client file differs from the manifest: '+name)
    if sha(target)==updated.get(key) and closed and visible_shops(name,target.read_bytes())!=target.read_bytes():
        raise RuntimeError('Signed update needs filtered shop rows: '+name)
    gui_lines[key]=digest
    page_files[name]=(data,digest)
import bulletin
vip_files={'StrRes.ini':bulletin.vip_help,'Cn_Res.ini':bulletin.labyrinth}
for name in ('OperateWeb.ini','Common.ini','Compatible.ini','flashLogin.ini',*vip_files):
    want=pinned['ini\\'+name.lower()]
    source=next((f for f in (staged_client.parent/'owner-ini'/name,staged_client/'ini'/name) if f.is_file() and sha(f)==want),None)
    if source is None:raise RuntimeError("The owner's file is missing: "+name)
    data=source.read_bytes()
    if dead_page not in data:raise RuntimeError('No address in '+name)
    clean=data.replace(dead_page,own_page)
    data=vip_files[name](data) if name in vip_files else clean
    digest=hashlib.sha256(data).hexdigest().upper()
    key='ini\\'+name.lower()
    current=sha(staged_client/'ini'/name)
    # A signed override takes precedence at installation. Never silently ship obsolete help.
    if name in vip_files and current==updated.get(key) and current!=digest:
        raise RuntimeError('Signed update needs the current VIP help: '+name)
    previous=hashlib.sha256(clean).hexdigest().upper() if name=='Cn_Res.ini' else want
    # Accept the exact previous B5 help only as input to the VP5 upgrade.
    b5={'StrRes.ini':'249318DAFADA04D90E9ED2209C6BAD8046689D6FE9CE59E3088347B5A0AF0D00',
        'Cn_Res.ini':'824FD300CD1D2280F552D376E3DBD82996514FADA91DB44FD219BABB41B8431A'}
    # CT1 can also upgrade the exact pre-socket B5 output.
    before_socket = 'EC384088959C009E76D29EF0A4B1D4AEB00C784B98089276973422E1C3380F21' if name=='Cn_Res.ini' else want
    if current not in (want,digest,previous,updated.get(key),b5.get(name),before_socket):
        raise RuntimeError('Client file differs from the manifest: '+name)
    page_files[name]=(data,digest)
    gui_lines[key]=digest
# Every player gets this list. The V10 list also names the owner's old logs, his characters with their realm (Log\realm\number) and his
# ini\GameSetup.ini with the accounts. The launcher never checks these (WrittenByGame in Updates.cs), so their lines are left out.
# The other settings of that rule name nobody and stay: the package for a player needs them.
written_rule=re.search(r'@"(\\A\(ini\\\\\(GameSetup[^"]+)\\z"',update_list.read_text(encoding='utf-8-sig'))
if not written_rule:raise RuntimeError('The rule for the files of the player was not found in Updates.cs')
written_by_game=re.compile(written_rule.group(1)+r'\Z',re.I)
private_lines=0
original_lines=v10_manifest.read_bytes().splitlines(keepends=True)
kept=[]
removed=set()
for line in original_lines:
    fields=line.rstrip(b'\r\n').split(b'|',1)
    if len(fields)!=2 or len(fields[0])!=64:
        raise RuntimeError('V10 manifest record malformed')
    rel=fields[1].decode('utf-8-sig').lower()
    if rel in approved_absent:
        if rel in removed:raise RuntimeError('Duplicate approved deleted path')
        removed.add(rel)
        if (staged_client/fields[1].decode('utf-8-sig')).exists():
            raise RuntimeError('Owner-staged removal not yet done: '+rel)
    elif rel=='conquer.exe':
        if fields[0].upper()!=patch_conquer:raise RuntimeError('V10 manifest has another Conquer.exe')
        kept.append(owner_conquer+line[64:]);replaced+=1
    elif rel in gui_lines:
        kept.append(gui_lines.pop(rel).encode()+line[64:])
    elif written_by_game.match(rel) and (rel=='ini\\gamesetup.ini' or not rel.startswith('ini\\')):
        private_lines+=1
    else:
        kept.append(line)
if replaced!=1:raise RuntimeError('Conquer.exe must be in the V10 manifest exactly once')
if gui_lines:raise RuntimeError('Not in the V10 manifest: '+', '.join(gui_lines))
if private_lines!=21:raise RuntimeError('The V10 manifest holds 15 logs, 5 character files and GameSetup.ini of the owner, found: '+str(private_lines))
if removed!=approved_absent:
    raise RuntimeError('Approved staged-delete manifest set changed: '+str(approved_absent-removed))
derived=b''.join(kept)
manifest_out=launcher_out/'original-client-manifest.txt'
manifest_out.write_bytes(derived)
locator_out=launcher_out/'new-generation-local.txt'
if locator_out.exists() and sha(locator_out)!=sha(v10_locator):
    raise RuntimeError('Owner V10 locator drift in ONE build folder')
if not locator_out.exists():shutil.copy2(v10_locator,locator_out)

# Enforce documented private adapter (read-only config validation).
cfg=(out/f'config_{computer}.cfg').read_text(encoding='utf-8-sig')
if any(x not in cfg for x in ('String:Game.IP = 169.254.68.168','String:Database.User = ce_cp03_local',
                             'String:Database.Name = ce_cp03_native5987_test')):
    raise RuntimeError('Test realm config mismatch, not building unsafe launcher')
file_hashes={
 'GameExe':sha(game_exe),'LoginExe':sha(login_exe),
 'AlbetrosCoredll':sha(out/'Albetros.Core.dll'),
 'AlbetrosEncryptiondll':sha(out/'Albetros.Encryption.dll'),
 'MySqlHandlerdll':sha(out/'MySqlHandler.dll'),
 'DMapLoaderdll':sha(out/'DMapLoader.dll'),
 'BouncyCastleCryptographydll':sha(out/'BouncyCastle.Cryptography.dll'),
 'SharedConfig':sha(out/f'config_{computer}.cfg'),
 'SharedConfigXml':sha(out/f'{computer}.cfg.xml'),
 'GameExeConfig':sha(out/'Albetros.Game.exe.config'),
 'LoginExeConfig':sha(out/'Albetros.Login.exe.config')}
file_hashes['ApprovedClientManifest']=sha(manifest_out)
# Start Server asks to run this one with administrator rights, so the launcher checks its hash first.
shutil.copy2(repo/'scripts'/'Client-Address.ps1',out/'Client-Address.ps1')
file_hashes['ClientAddressps1']=sha(out/'Client-Address.ps1')
# Verify existing copied launcher Program has no stale literal pins and all keys are resolved.
pinned_source=(tree/'Launcher'/'Program.Native5987.cs').read_text(encoding='utf-8-sig')
required=set(re.findall(r'RuntimePins\.([A-Za-z0-9]+)',pinned_source))
if not required.issubset(file_hashes.keys()):
    raise RuntimeError('Cannot generate all launcher runtime pins: '+str(required-set(file_hashes.keys())))
generated='internal static class RuntimePins {\n'+''.join(
    ' internal const string '+key+'="'+value+'";\n' for key,value in sorted(file_hashes.items()))+'}\n'
pins=out/'RuntimePins.Generated.cs'
pins.write_text(generated,encoding='utf-8')
def compile_program(unit,exe,names,changes,extra):
    # The same options for all, but each program only gets its own sources, references and pins.
    text=rewrite_rsp(launcher_rsp,launcher_map,exe).rstrip('\n')+'\n'
    for source in launcher_map.values():
        if source.name in names:continue
        line='"'+str(source)+'"\n'
        if text.count(line)!=1:raise RuntimeError('Launcher RSP source line changed: '+source.name)
        text=text.replace(line,'')
    for pattern,new in changes:
        text,n=re.subn(pattern,lambda m:new,text,flags=re.M)
        if n!=1:raise RuntimeError('Launcher RSP option changed: '+pattern)
    rsp=out/(unit+'.rsp');rsp.write_text(text+''.join(x+'\n' for x in extra),encoding='utf-8')
    warnings=compile_unit(unit,rsp)
    if not exe.is_file():raise RuntimeError(unit+' output absent')
    return warnings
# The test player. No launcher sources, database references or player package entries. The build runs only its check, without network.
bot_pins=out/'BotPins.Generated.cs'
bot_pins.write_text('internal static class BotPins { internal const string Game="'+sha(game_exe)+'"; }\n',encoding='ascii')
bot_sources=[tree/'Bot'/name for name in ('BotLogin.cs','BotWire.cs','BotWorld.cs','BotPlayer.cs','BotCheck.cs','BotPlan.cs','BotAccountRule.cs')]
bot_sources.extend(tree/'Login'/name for name in ('Native5987Frames.cs','Native5987Session.cs','Srp6.cs'))
bot_refs=[Path(x) for x in re.findall(r'/reference:"([^"]+)"',login_rsp_new)
          if Path(x).name in ('mscorlib.dll','System.dll','System.Core.dll','System.Numerics.dll')]
if len(bot_refs)!=4:raise RuntimeError('Bot framework reference drift')
bot_refs.extend([game_exe,out/'BouncyCastle.Cryptography.dll',out/'Albetros.Core.dll',out/'Albetros.Encryption.dll'])
bot_options=['/nostdlib+','/unsafe+','/platform:x86','/target:exe','/deterministic+','/out:"'+str(bot_exe)+'"']
bot_options.extend('/reference:"'+str(x)+'"' for x in bot_refs)
bot_options.extend('"'+str(x)+'"' for x in bot_sources+[bot_pins])
bot_rsp=out/'Bot.rsp'
bot_rsp.write_text('\n'.join(bot_options)+'\n',encoding='utf-8')
warn_bot=compile_unit('Bot',bot_rsp)
shutil.copyfile(repo/'tests'/'bot'/'basic.txt',out/'basic.txt')
subprocess.run([str(bot_exe),'--check'],cwd=out,timeout=60,check=True)
no_database=[(r'^/reference:"[^"\n]+\\MySql\.Data\.dll"\n',''),(r'^/reference:"[^"\n]+\\System\.Data\.dll"\n','')]
# BOT8. The public key of the updates comes from the server program at each start, because the server program holds the hash of this one.
for source in (manifest_out,locator_out):shutil.copyfile(source,bot_window_out/source.name)
shutil.copyfile(launcher_out/(launcher_exe.name+'.config'),bot_window_out/(bot_window_exe.name+'.config'))
bot_window_pins=out/'BotWindowPins.Generated.cs'
bot_window_pins.write_text('internal static class RuntimePins {\n internal const string ApprovedClientManifest="'+file_hashes['ApprovedClientManifest']+'";\n}\n',encoding='ascii')
# Pin the standalone address entry point before either player executable exists.
play_helper=out/'PlayAddress.exe'
play_warn=compile_program('PlayAddress',play_helper,{'BlockedInstallationPins.cs'},no_database+[(r',INTEGRATED_ALBETROS$','')],
    ['/define:PLAY_HELPER']+['"'+str(x)+'"' for x in (bot_window_pins,passage,launcher_road)])
play_pin=out/'PlayPin.Generated.cs'
play_pin.write_text('internal static class PlayPin { internal const string Sha256="'+sha(play_helper)+'"; }\n',encoding='ascii')
play_extra=['"'+str(play_pin)+'"','/resource:"'+str(play_helper)+'",PlayAddress']
warn_bot_window=compile_program('BotWindow',bot_window_exe,player_sources,no_database+[(r',INTEGRATED_ALBETROS$',''),(r'^/main:Launcher$','/main:BotWindow')],
    ['"'+str(x)+'"' for x in (bot_window_pins,update_list,update_client,passage,launcher_road,tree/'Bot'/'BotWindow.cs')]+play_extra)
subprocess.run([str(bot_window_exe),'--check'],cwd=bot_window_out,timeout=60,check=True) # starts no game
# The server program starts exactly these test players and no other file (Bot/BotStart.cs).
bot_start=tree/'Bot'/'BotStart.cs';bot_pin=out/'BotTestPin.Generated.cs'
bot_pin.write_text('internal static class BotTestPin { internal const string Bot="'+sha(bot_exe)+'",Window="'+sha(bot_window_exe)+'"; }\n'
                   'internal static class GateUpdatePin { internal const string Hash="'+sha(gate_file)+'", Shop="'+sha(shop_art)+'"; }\n',encoding='ascii')
warn_server=compile_program('Server',server_exe,server_shared,[(r'^/main:Launcher$','/main:ServerWindow')],['"'+str(pins)+'"','"'+str(server_window)+'"',
    '"'+str(update_list)+'"','"'+str(update_server)+'"','"'+str(passage)+'"','"'+str(server_door)+'"','"'+str(bot_start)+'"','"'+str(tree/'Bot'/'BotPlan.cs')+'"','"'+str(tree/'Bot'/'BotAccountRule.cs')+'"','"'+str(bot_pin)+'"',
    '/reference:"C:\\Program Files (x86)\\Reference Assemblies\\Microsoft\\Framework\\.NETFramework\\v4.8\\System.Security.dll"'])
# The public half of the key that signs the updates. The server program makes the key once and keeps it for the owner's Windows account;
# it refuses when update-key.txt of an earlier build names another key, because then the launchers of the players could not update any more.
asked=subprocess.run([str(server_exe),'--update-key'],timeout=120)
if asked.returncode:raise RuntimeError('The key of the updates is '+('another one than before' if asked.returncode==2 else 'not available, see launch-native5987.log'))
update_key=(out/'update-key.txt').read_text(encoding='utf-8-sig').strip()
live_key=repo/'build'/out.name/'update-key.txt'
if output_root.name=='build-next' and live_key.exists() and live_key.read_text(encoding='utf-8-sig').strip()!=update_key:
    raise RuntimeError('Staged update key differs from the installed server')
if not re.fullmatch(r'[A-Za-z0-9+/]{400,800}={0,2}',update_key):raise RuntimeError('The public key of the updates is invalid')
# The launcher gets the hash of the list of the client files and this public key; the other pins name the server files.
player_pins=out/'LauncherPins.Generated.cs'
player_pins.write_text('internal static class RuntimePins {\n internal const string ApprovedClientManifest="'+
    file_hashes['ApprovedClientManifest']+'";\n}\ninternal static class UpdatePin {\n internal const string PublicKey="'+update_key+'";\n}\n',encoding='utf-8')
player_extra=['"'+str(x)+'"' for x in (player_pins,update_list,update_client,passage,launcher_road)]
warn_launcher=play_warn+compile_program('Launcher',launcher_exe,player_sources,no_database+[(r',INTEGRATED_ALBETROS$','')],player_extra+play_extra)
if output_root.name=='build-next':
    # Mirror the installed result, including signed overrides, without touching the owner copy.
    preview=output_root/'Client'/'ini'
    preview.mkdir(parents=True,exist_ok=True)
    files={name:((patch_ini/name).read_bytes(),want) for name,want in patch_gui.items()}
    files.update(page_files)
    before={}
    for name,(data,want) in files.items():
        current=staged_client/'ini'/name
        before[name]=sha(current)
        signed=updated.get('ini\\'+name.lower())
        if sha(current)==signed:
            data,want=current.read_bytes(),signed
        (preview/name).write_bytes(data)
        if sha(preview/name)!=want:raise RuntimeError('Staged copy failed: '+name)
    (preview.parent/'before.json').write_text(json.dumps(before),encoding='utf-8')
else:
    # Last, when nothing else can fail: the client copy gets the two files that the new launcher expects.
    for name,want in patch_gui.items():
        target=staged_client/'ini'/name
        if sha(target) in (want,updated.get('ini\\'+name.lower())):continue
        own=staged_client.parent/'owner-ini'/name;own.parent.mkdir(exist_ok=True)
        if not own.is_file() or sha(own)!=sha(target): # the target still is his own file; an interrupted copy is made again
            part=own.with_name(name+'.part');shutil.copy2(target,part);os.replace(part,own)
        new=staged_client.parent/(name+'.new');shutil.copy2(patch_ini/name,new);os.replace(new,target)
        if sha(target)!=want:raise RuntimeError('Copy failed: '+name)
    for name,(data,want) in page_files.items():
        target=staged_client/'ini'/name
        if sha(target) in (want,updated.get('ini\\'+name.lower())):continue
        own=staged_client.parent/'owner-ini'/name;own.parent.mkdir(exist_ok=True)
        if not own.is_file() or (name not in shop_sources and name not in vip_files and sha(own)!=sha(target)):
            part=own.with_name(name+'.part');shutil.copy2(target,part);os.replace(part,own)
        new=staged_client.parent/(name+'.new');new.write_bytes(data);os.replace(new,target)
        if sha(target)!=want:raise RuntimeError('Copy failed: '+name)
print('CLIENT_WINDOWS=PASS GUI.ini of patch 5986, no page of a stranger')
# What the combined program needed beside the servers; the launcher has its own set in its folder.
for name in (old_launcher_exe.name+'.config','original-client-manifest.txt','new-generation-local.txt','TestLauncher.rsp','TestLauncher.build.log'):(out/name).unlink(missing_ok=True)
(launcher_out/(old_test_launcher_exe.name+'.config')).unlink(missing_ok=True)
result={
    'unit':'ONE_NATIVE_BASELINE','sourceRoot':str(tree),'buildRoot':str(out),
    'gameSources':len(game_sources),'loginSources':len(login_sources),
    'launcherSources':len(player_sources)+4,'Game':'PASS','Login':'PASS','Launcher':'PASS','Server':'PASS',
    'Bot':'PASS','botSha256':sha(bot_exe),'botSources':len(bot_sources),
    'warnings':{'Game':warn_game,'Login':warn_login,'Launcher':warn_launcher,'Server':warn_server,'Bot':warn_bot,'BotWindow':warn_bot_window},
    'botWindowSha256':sha(bot_window_exe),
    'serverSources':len(server_shared)+7,'serverSha256':sha(server_exe),
    'gameSha256':sha(game_exe),'loginSha256':sha(login_exe),
    'launcherSha256':sha(launcher_exe),'pinMatch':True,
    'ConfigSha256':file_hashes['SharedConfig'],
    'NoActivePromotion':True,'NoClientRun':True,'NoDatabaseMutation':True,
    'LiveLogin':'UNVERIFIED','SourceProvenanceLicense':'UNVERIFIED'
}
(out/'Build.Result.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
manifest_path=repo/'docs'/'inventory'/'cp03-native-cumulative-source-manifest-20261222.json'
manifest_path.write_text(json.dumps({'sourceRoot':str(tree),'sourceFiles':manifest},indent=2)+'\n',encoding='utf-8')
print('ONE_TREE=PASS GAME_SOURCE='+str(len(game_sources))+' LOGIN_SOURCE='+str(len(login_sources))+' LAUNCHER_SOURCE='+str(len(player_sources)+4)+' SERVER_SOURCE='+str(len(server_shared)+7))
print('ONE_BUILD=PASS GAME='+result['gameSha256'][:14]+' LOGIN='+result['loginSha256'][:14])
print('LAUNCHER_AUTO_PINS=PASS '+result['launcherSha256'][:14])
print('WARNINGS Game='+str(warn_game)+' Login='+str(warn_login)+' Launcher='+str(warn_launcher)+' Server='+str(warn_server))
print('NO_ACTIVE_CLIENT_SERVER_SQL_CHANGES=YES')
