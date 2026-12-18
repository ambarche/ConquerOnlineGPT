import os, json, hashlib, struct, csv, re, sys
from collections import defaultdict

BASE = r'D:\CQ GPT\ClientCandidates\5987-FullPlayStage-20261217'
CLIENT = os.path.join(BASE, 'Client')
rows = json.load(open(os.path.join(BASE,'pe-trust-inventory.json'),encoding='utf-8-sig'))
unsigned = [x for x in rows if x['Status']=='NotSigned']
target_by_name = defaultdict(list)
for item in unsigned: target_by_name[item['Name'].lower()].append(item)
roots = {
 '5087':r'D:\CQ GPT\conqer clients\5087 client',
 '5517':r'D:\CQ GPT\conqer clients\5517',
 '5615':r'D:\CQ GPT\conqer clients\5615',
 '6090':r'D:\CQ GPT\conqer clients\6090',
 '5095':r'D:\CQ GPT\ClientCandidates\5095-Evaluation\ClientReadOnly',
 'archived5517':r'D:\CQ GPT\ClientCandidates\Archived5517\selected-reference'
}
matching=defaultdict(list)
read_count=0
def sha_file(p):
    h=hashlib.sha256()
    with open(p,'rb') as f:
        for chunk in iter(lambda:f.read(1024*1024),b''):h.update(chunk)
    return h.hexdigest().upper()
for group,root in roots.items():
    if not os.path.isdir(root):continue
    count=0
    for directory,dirs,files in os.walk(root,followlinks=False):
        dirs[:]=[d for d in dirs if not os.path.islink(os.path.join(directory,d)) and d.lower() != '-newgeneration-']
        for name in files:
            candidates=target_by_name.get(name.lower())
            if not candidates:continue
            p=os.path.join(directory,name)
            try: size=os.path.getsize(p)
            except OSError:continue
            for cand in candidates:
                if size!=cand['Size']:continue
                try:
                    digest=sha_file(p)
                except OSError:continue
                if digest==cand['SHA256'].upper():
                    matching[cand['Relative']].append((group,os.path.relpath(p,root)))
                    count+=1
                    break
    print('SOURCE_SCAN',group,'matching_hits',count,flush=True)
def u16(b,i):
    if i<0 or i+2>len(b):raise ValueError('oob')
    return struct.unpack_from('<H',b,i)[0]
def u32(b,i):
    if i<0 or i+4>len(b):raise ValueError('oob')
    return struct.unpack_from('<I',b,i)[0]
def cstring(b,i,limit=400):
    if i<0 or i>=len(b):return ''
    j=b.find(b'\0',i,min(i+limit,len(b)))
    return b[i:j if j>=0 else min(i+limit,len(b))].decode('latin1','replace')
def imports(path):
    b=open(path,'rb').read()
    if b[:2]!=b'MZ':return [],'not-mz'
    pe=u32(b,60)
    if b[pe:pe+4]!=b'PE\0\0':return [],'not-pe'
    nsec=u16(b,pe+6)
    optional=pe+24
    magic=u16(b,optional)
    if magic==0x10b: dir_start=optional+96;thunk_size=4;ordmask=0x80000000
    elif magic==0x20b: dir_start=optional+112;thunk_size=8;ordmask=0x8000000000000000
    else:return [],'unknown-optional'
    sects=[]
    sectionstart=optional+u16(b,pe+20)
    for j in range(nsec):
        off=sectionstart+j*40
        if off+40>len(b):break
        vsize,va,rs,ptr=struct.unpack_from('<IIII',b,off+8)
        sects.append((va,max(vsize,rs),ptr,rs))
    def offset(rva):
        for va,size,ptr,raw in sects:
            if va<=rva<va+size:
                o=ptr+rva-va
                if o<len(b):return o
        if rva<len(b):return rva
        raise ValueError('rva-outside')
    dllimports=[]
    try:
        imp_rva=u32(b,dir_start+8)
        if not imp_rva:return [],'none'
        imp=offset(imp_rva)
        for j in range(512):
            a=imp+j*20
            if a+20>len(b):break
            original,ts,fc,namer,first=struct.unpack_from('<IIIII',b,a)
            if not any((original,ts,fc,namer,first)):break
            dll=cstring(b,offset(namer))
            lookup=original or first
            funcs=[]
            try:
                t=offset(lookup)
                for k in range(6000):
                    q=t+k*thunk_size
                    if q+thunk_size>len(b):break
                    v=struct.unpack_from('<Q' if thunk_size==8 else '<I',b,q)[0]
                    if v==0:break
                    if v&ordmask:funcs.append('#'+str(v & 0xffff))
                    else:funcs.append(cstring(b,offset(v)+2))
            except (ValueError,struct.error):pass
            dllimports.append((dll,funcs))
    except (ValueError,struct.error) as e:return dllimports,'partial-'+str(e)
    return dllimports,'ok'
hook_mark=('setwindowshookex','unhookwindowshookex','callnexthookex','setwineventhook','detour','hookproc','setwindowlongptr')
inject_mark=('createremotethread','writeprocessmemory','virtualallocex','virtualprotectex','queueuserapc','ntcreatethreadex','rtlcreateuserthread','setthreadcontext','ntwritevirtualmemory','ntqueueapcthread','ntmapviewofsection')
process_mark=('createprocess','openprocess','readprocessmemory','terminateprocess','createtoolhelp32snapshot','process32first','process32next','shellExecute','enumprocesses','getprocessid')
network_mark=('wsastartup','connect','socket','bind','listen','accept','send','recv','gethostbyname','getaddrinfo','internetopen','internetconnect','httpopenrequest','httpsendrequest','winhttpconnect','winhttprequest','gethostbyaddr')
dynamic_mark=('loadlibrary','getprocaddress','virtualprotect','getmodulehandle','freelibrary')
exepath=os.path.join(CLIENT,'Conquer.exe')
exe=open(exepath,'rb').read().lower()
exe_i,exe_parse=imports(exepath)
exe_imported={name.lower() for name,funcs in exe_i}
report=[]
for item in unsigned:
    path=os.path.join(CLIENT,item['Relative'])
    imps,status=imports(path)
    api=[(dll+'!'+fn) for dll,funcs in imps for fn in funcs]
    lowered=[fn.lower() for dll,funcs in imps for fn in funcs]
    risk_hook=sorted({api[j] for j,fn in enumerate(lowered) if any(marker in fn for marker in hook_mark)})
    risk_inj=sorted({api[j] for j,fn in enumerate(lowered) if any(marker in fn for marker in inject_mark)})
    risk_proc=sorted({api[j] for j,fn in enumerate(lowered) if any(marker in fn for marker in process_mark)})
    risk_net=sorted({api[j] for j,fn in enumerate(lowered) if any(marker in fn for marker in network_mark)})
    risk_dyn=sorted({api[j] for j,fn in enumerate(lowered) if any(marker in fn for marker in dynamic_mark)})
    dllname=item['Name'].lower()
    direct=dllname in exe_imported
    asc=dllname.encode('ascii','ignore') in exe
    utf=dllname.encode('utf-16le') in exe
    matches=matching.get(item['Relative'],[])
    distinct=sorted({source for source,_ in matches})
    banned=item['Name'].lower() in ('csv1hook.dll','csv3hook.dll','-newgeneration-.exe')
    allowed=len(distinct)>=2 and not risk_hook and not risk_inj and not banned and status=='ok'
    row=dict(item,ConquerImport=direct,ConquerString=asc or utf,PEImportParse=status,SourceCount=len(distinct),Sources=','.join(distinct),SourceMatches=';'.join(a+':'+b for a,b in matches),HookImports=';'.join(risk_hook),InjectionImports=';'.join(risk_inj),ProcessImports=';'.join(risk_proc),NetworkImports=';'.join(risk_net),DynamicImports=';'.join(risk_dyn),ImportedDLLs=';'.join(x for x,f in imps),EligibleUnsignedPin=allowed,Banned=banned)
    report.append(row)
    print('AUDIT',item['Relative'],'src',','.join(distinct) or '-', 'ref',('import' if direct else 'string' if asc or utf else '-'),'HOOK',len(risk_hook),'INJECT',len(risk_inj),'PROCESS',len(risk_proc),'NETWORK',len(risk_net),'eligible',int(allowed),flush=True)
fields=list(report[0].keys())
with open(os.path.join(BASE,'unsigned-pe-audit.csv'),'w',encoding='utf-8',newline='') as f:
    writer=csv.DictWriter(f,fields);writer.writeheader();writer.writerows(report)
with open(os.path.join(BASE,'unsigned-pe-audit.json'),'w',encoding='utf-8') as f:json.dump(report,f,indent=2)
with open(os.path.join(BASE,'conquer-pe-imports.txt'),'w',encoding='utf-8') as f:
    f.write('Parser '+exe_parse+'\n')
    for dll,funcs in exe_i:f.write(dll+': '+', '.join(funcs)+'\n')
print('CONQUER_IMPORT_DLLS',','.join(sorted(exe_imported)))
print('ELIGIBLE',sum(x['EligibleUnsignedPin'] for x in report),'UNSIGNED',len(report))
