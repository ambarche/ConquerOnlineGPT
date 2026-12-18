import struct,os
base=r'D:\CQ GPT'
paths={
'5987':base+r'\ClientCandidates\5987-FullPlayStage-20261217\Client\Assist.dll',
'5517':base+r'\conqer clients\5517\Assist.dll',
'5615':base+r'\conqer clients\5615\Assist.dll',
'6090':base+r'\conqer clients\6090\Assist.dll'}
def exports(path):
 b=open(path,'rb').read()
 if b[:2]!=b'MZ':return {}
 pe=struct.unpack_from('<I',b,60)[0]
 opt=pe+24
 n=struct.unpack_from('<H',b,pe+6)[0]
 sectpos=opt+struct.unpack_from('<H',b,pe+20)[0]
 magic=struct.unpack_from('<H',b,opt)[0]
 d=opt+(96 if magic==0x10b else 112)
 sects=[]
 for i in range(n):
  off=sectpos+i*40
  sects.append(struct.unpack_from('<IIII',b,off+8))
 def off(rva):
  for vsize,va,rawsize,ptr in sects:
   if va<=rva<va+max(vsize,rawsize):return ptr+rva-va
  if rva<len(b):return rva
  raise ValueError('invalid rva')
 rva,size=struct.unpack_from('<II',b,d)
 if not rva:return {}
 ex=off(rva)
 _,stamp,major,minor,nameRva,baseOrdinal,funcCount,nameCount,funcTable,nameTable,ordTable=struct.unpack_from('<IIHHIIIIIII',b,ex)
 funcoff=off(funcTable)
 mapping={}
 named=set()
 for j in range(nameCount):
  nrva=struct.unpack_from('<I',b,off(nameTable)+4*j)[0]
  start=off(nrva);end=b.find(b'\0',start)
  name=b[start:end].decode('latin1')
  idx=struct.unpack_from('<H',b,off(ordTable)+2*j)[0]
  addr=struct.unpack_from('<I',b,funcoff+4*idx)[0]
  mapping[name]=(baseOrdinal+idx,hex(addr),rva<=addr<rva+size)
  named.add(idx)
 for idx in range(funcCount):
  if idx in named:continue
  addr=struct.unpack_from('<I',b,funcoff+4*idx)[0]
  if addr:mapping['#'+str(baseOrdinal+idx)]=(baseOrdinal+idx,hex(addr),rva<=addr<rva+size)
 return mapping
data={key:exports(path) for key,path in paths.items()}
needed=['?CreateMonitorManager@@YAXXZ','?QueryMonitorManager@@YAPAVIMonitorManager@@XZ']
for key,m in data.items():
 print('EXPORTED',key,len(m))
 for name in needed:print(' NEED',name,m.get(name))
print('5517_5615_EXPORT_SET_EQUAL',set(data['5517'])==set(data['5615']))
print('5987_5517_EXPORT_SET_EQUAL',set(data['5987'])==set(data['5517']))
print('ONLY_5987',list(set(data['5987'])-set(data['5517']))[:10])
