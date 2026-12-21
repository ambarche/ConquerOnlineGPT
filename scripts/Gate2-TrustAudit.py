from pathlib import Path
import struct,hashlib,json,os,subprocess,sys

root=Path(r'D:\CQ GPT\conqer clients\-NewGeneration-')
repo=Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
out=repo/'docs'/'inventory'/'cp03-client-trust-batch-20261222.json'
if out.exists():raise SystemExit('Refuse to overwrite existing trust evidence')
names=['Conquer.exe','Chat.dll','GameData.dll','NdSafeDll.dll','RoleView.dll',
       'msvcp60.dll','Microsoft.VC90.MFC\\mfcm90.dll','DataThread.dll','Net.dll',
       'ndist.dll','NDSound.dll','Assist.dll',
       'C3_CORE_DLL.dll','graphic.dll','GraphicData.dll','Role3D.dll','TqPackage.dll','TqPackageWdf.dll']
def pe_imports(f):
    data=f.read_bytes()
    if len(data)<256 or data[:2]!=b'MZ':return {'pe':'INVALID','imports':{}}
    pe=struct.unpack_from('<I',data,0x3c)[0]
    if pe+24>len(data) or data[pe:pe+4]!=b'PE\0\0':return {'pe':'INVALID','imports':{}}
    sects=struct.unpack_from('<H',data,pe+6)[0]; optsize=struct.unpack_from('<H',data,pe+20)[0]
    opt=pe+24; magic=struct.unpack_from('<H',data,opt)[0]
    if magic not in (0x10b,0x20b):return {'pe':'UNRECOGNIZED','imports':{}}
    x64=magic==0x20b
    count=struct.unpack_from('<I',data,opt+(108 if x64 else 92))[0]
    base=opt+(112 if x64 else 96)
    sec_base=opt+optsize
    sections=[]
    for i in range(min(sects,96)):
        o=sec_base+i*40
        if o+40>len(data):break
        virtual_size,va,raw_size,raw_ptr=struct.unpack_from('<IIII',data,o+8)
        sections.append((va,max(virtual_size,raw_size),raw_ptr,raw_size))
    def rva_off(rva):
        for va,size,raw,rawsize in sections:
            if va<=rva<va+size and rva-va<rawsize and raw+(rva-va)<len(data):
                return raw+rva-va
        raise ValueError('unmapped RVA '+hex(rva))
    def cstr(pos):
        if pos<0 or pos>=len(data):raise ValueError('bad string offset')
        end=data.find(b'\0',pos,min(len(data),pos+1000))
        if end<0:raise ValueError('unterminated name')
        return data[pos:end].decode('ascii',errors='replace')
    imports={}
    if count>1:
        irva,isize=struct.unpack_from('<II',data,base+8)
        if irva:
            desc=rva_off(irva)
            for ix in range(256):
                d=desc+ix*20
                if d+20>len(data):break
                thunk,stamp,fwd,nrva,first=struct.unpack_from('<IIIII',data,d)
                if not (thunk or stamp or fwd or nrva or first):break
                dll=cstr(rva_off(nrva)).lower()
                thunk_rva=thunk or first
                offset=rva_off(thunk_rva)
                names=[]
                width=8 if x64 else 4
                for j in range(8192):
                    q=offset+j*width
                    if q+width>len(data):break
                    value=struct.unpack_from('<Q' if x64 else '<I',data,q)[0]
                    if not value:break
                    if value & (1<<(width*8-1)):
                        names.append('#'+str(value&0xffff))
                    else:
                        names.append(cstr(rva_off(value)+2))
                imports[dll]=names
    return {'pe':'PE64' if x64 else 'PE32', 'imports':imports}

files=[]
for name in names:
    f=root/name
    if not f.is_file():
        files.append({'file':name,'exists':False});continue
    digest=hashlib.sha256(f.read_bytes()).hexdigest().upper()
    try:pe=pe_imports(f)
    except Exception as e:pe={'pe':'PARSE_ERROR','imports':{},'error':str(e)[:100]}
    allimports=[n for vals in pe['imports'].values() for n in vals]
    targets=['OpenProcess','CreateToolhelp32Snapshot','WriteProcessMemory','CreateRemoteThread','SetWindowsHookExA','SetWindowsHookExW','TerminateProcess','LoadLibraryA','LoadLibraryW','GetProcAddress',
             'SetWindowsHookA','SetWindowsHookW','UnhookWindowsHookEx','CallNextHookEx']
    hits=[v for v in targets if v.lower() in {a.lower() for a in allimports}]
    files.append({'file':name,'exists':True,'sha256':digest,'bytes':f.stat().st_size,'pe':pe['pe'],
       'importModules':sorted(pe['imports']),
       'sensitiveImports':hits,'imports':pe['imports'] if name.lower() in ('net.dll','datathread.dll','conquer.exe') else {}})
pws=r'''
$ErrorActionPreference='Stop'
$root='D:\CQ GPT\conqer clients\-NewGeneration-'
$paths=@(
'Conquer.exe','Chat.dll','GameData.dll','NdSafeDll.dll','RoleView.dll',
'msvcp60.dll','Microsoft.VC90.MFC\mfcm90.dll','DataThread.dll','Net.dll',
'ndist.dll','NDSound.dll','Assist.dll','C3_CORE_DLL.dll','graphic.dll',
'GraphicData.dll','Role3D.dll','TqPackage.dll','TqPackageWdf.dll')
$extra=@('C:\Windows\SysWOW64\msvcp60.dll','C:\Windows\System32\msvcp60.dll')
$extra+=@(Get-ChildItem 'C:\Windows\WinSxS' -Directory -Filter '*vc90.mfc*' -ErrorAction SilentlyContinue | ForEach-Object {Join-Path $_.FullName 'mfcm90.dll'})
$res=@()
foreach($rel in $paths+$extra) {
 $p=if([IO.Path]::IsPathRooted($rel)){$rel}else{Join-Path $root $rel}
 if(-not(Test-Path -LiteralPath $p)){continue}
 $sig=Get-AuthenticodeSignature -LiteralPath $p
 $ver=(Get-Item -LiteralPath $p).VersionInfo
 $signer=$sig.SignerCertificate
 $res+=[pscustomobject]@{file=$rel;signature=[string]$sig.Status;statusMessage=$sig.StatusMessage;
    signerSubject=if($signer){$signer.Subject}else{''};
    signerNotAfter=if($signer){$signer.NotAfter.ToString('o')}else{''};
    version=$ver.FileVersion; product=$ver.ProductName}
}
$res|ConvertTo-Json -Depth 4 -Compress
'''
r=subprocess.run(['powershell.exe','-NoProfile','-Command',pws],capture_output=True,text=True)
if r.returncode!=0:raise SystemExit('FAILED signature audit: '+r.stderr[-500:])
raw=json.loads(r.stdout.strip())
sigrows=raw if isinstance(raw,list) else [raw]
byname={x['file'].lower():x for x in sigrows}
for row in files:
    extra=byname.get(row['file'].lower())
    if extra:
        row['signature']=extra['signature'];row['signerSubject']=extra['signerSubject'];row['signerNotAfter']=extra['signerNotAfter'];row['fileVersion']=extra['version']
result={'source':'Original -NewGeneration- read only','signatureMethod':'Get-AuthenticodeSignature',
  'importParser':'PE import directory on disk, not executed; dynamic imports unresolved',
  'files':files,
  'microsoftRuntimeAlternatives':[x for x in sigrows if x['file'].lower().startswith('c:\\')],
  'noCopiesChanged':True,'verifyFiles':'NOT_RUN','liveClient':'NOT_STARTED'}
out.write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
by={x['file'].lower():x for x in files}
for x in names:
    row=by[x.lower()]
    print(x+' | '+row.get('signature','MISSING')+' | '+row.get('pe','MISSING')+
          ' | '+','.join(row.get('sensitiveImports',[]))[:90])
print('RUNTIME_ALTERNATIVES='+str(len(result['microsoftRuntimeAlternatives'])))
print('DIRECT_CONQUER_IMPORTS='+','.join(by['conquer.exe']['importModules'][:30]))
print('EVIDENCE='+str(out))
