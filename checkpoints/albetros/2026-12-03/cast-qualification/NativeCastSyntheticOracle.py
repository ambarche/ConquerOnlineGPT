"""Offline x86 emulation of pinned CAST functions, synthetic data only.
No client entry point, OS calls, networking or live memory are used.
"""
import sys, struct, hashlib, json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent/'EmulatorDependency/packages'))
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_PROT_READ, UC_PROT_WRITE, UC_PROT_EXEC
from unicorn.x86_const import UC_X86_REG_ESP, UC_X86_REG_EIP
root=Path(r'D:\CQ GPT')
b=(root/'ClientCandidates/5987-ReadOnlyQualification/Conquer.exe').read_bytes()
assert hashlib.sha256(b).hexdigest()=='2108607e86735c49f5fea050f045a2373c9f9038762ac8499da4702f98978916'
pe=struct.unpack_from('<I',b,60)[0]; op=pe+24; ib=struct.unpack_from('<I',b,op+28)[0]
size=struct.unpack_from('<I',b,op+56)[0]; assert ib==0x400000
align=lambda n:(n+0xfff)&~0xfff
S=0x20000000; D=0x30000000; END=0x31000000
def instance():
 u=Uc(UC_ARCH_X86,UC_MODE_32)
 u.mem_map(ib,align(size),UC_PROT_READ|UC_PROT_WRITE)
 for i in range(struct.unpack_from('<H',b,pe+6)[0]):
  o=op+struct.unpack_from('<H',b,pe+20)[0]+40*i
  vs,va,n,raw=struct.unpack_from('<IIII',b,o+8)
  if n:u.mem_write(ib+va,b[raw:raw+n])
 u.mem_protect(ib,align(size),UC_PROT_READ)
 # Only identified routine ranges can execute, not client startup or imports.
 for start,end in [(0x816000,0x819000),(0x873000,0x875000),(0x866000,0x867000)]:
  u.mem_protect(start,end-start,UC_PROT_READ|UC_PROT_EXEC)
 u.mem_map(S,0x100000,UC_PROT_READ|UC_PROT_WRITE)
 u.mem_map(D,0x10000,UC_PROT_READ|UC_PROT_WRITE)
 u.mem_map(END,0x1000,UC_PROT_READ|UC_PROT_EXEC)
 return u
def call(u,addr,*args):
 sp=S+0xff000
 u.mem_write(sp,struct.pack('<'+'I'*(len(args)+1),END,*args))
 u.reg_write(UC_X86_REG_ESP,sp)
 try: u.emu_start(addr,END,timeout=2000000,count=2000000)
 except Exception:
  print('FAULT_EIP',hex(u.reg_read(UC_X86_REG_EIP))); raise
 assert u.reg_read(UC_X86_REG_EIP)==END,'routine did not return'
def transform(key,iv,src,enc,splits):
 u=instance()
 u.mem_write(D,key); u.mem_write(D+0x100,bytes(132));u.mem_write(D+0x200,iv);u.mem_write(D+0x210,bytes(4))
 call(u,0x8172c0,D+0x100,len(key),D)
 out=b'';pos=0
 for n in splits:
  u.mem_write(D+0x1000,src[pos:pos+n])
  call(u,0x816c80,D+0x1000,D+0x2000,n,D+0x100,D+0x200,D+0x210,enc)
  out+=bytes(u.mem_read(D+0x2000,n));pos+=n
 assert pos==len(src)
 return out
vectors=[]
for i,keylen in enumerate([16,16,16,16,64,8]):
 key=bytes((j*17+i*31)&255 for j in range(keylen))
 iv=bytes((j*9+i)&255 for j in range(8))
 data=bytes((j*13+i*7)&255 for j in range(37))
 enc=transform(key,iv,data,1,[37])
 assert transform(key,iv,enc,0,[15,22])==data
 assert transform(key,iv,data,1,[1,7,8,21])==enc
 vectors.append(dict(key=key.hex(),iv=iv.hex(),plain=data.hex(),cipher=enc.hex()))
 print('PASS native synthetic vector',i+1)
(Path(__file__).parent/'native-cast-synthetic-vectors.json').write_text(json.dumps(vectors,indent=2),encoding='utf-8')
print('NATIVE_ORACLE_PASS 6 vectors, encrypt/decrypt/fragmentation')

import re
ref=(root/'ClientCandidates/Canyon6090-Evaluation/src/Canyon.Network/Security/Cast5Cipher.cs').read_text(encoding='utf-8-sig')
seed=re.search(r'DefaultSeed\s*=\s*"([^"]+)"',ref).group(1).encode('ascii')
assert len(seed)==16
plain=bytearray((i*19+7)&255 for i in range(333));struct.pack_into('<I',plain,11,322);plain[-8:]=b'TQServer'
enc=transform(seed,bytes(8),bytes(plain),1,[333])
assert transform(seed,bytes(8),enc,0,[15,318])==plain
(Path(__file__).parent/'native-cast-bootstrap-vector.json').write_text(json.dumps(dict(plain=plain.hex(),cipher=enc.hex())),encoding='utf-8')
print('BOOTSTRAP_ORACLE_PASS synthetic 333-byte header/trailer, native 15-byte decode boundary')
