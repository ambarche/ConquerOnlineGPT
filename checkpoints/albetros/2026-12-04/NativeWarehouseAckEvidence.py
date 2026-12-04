# Read-only checks of the pinned client; does not execute it.
import hashlib,struct
from pathlib import Path
root=Path(r'D:\CQ GPT')
p=root/'ClientCandidates/5987-ReadOnlyQualification/Conquer.exe'
b=p.read_bytes()
pin='2108607e86735c49f5fea050f045a2373c9f9038762ac8499da4702f98978916'
assert hashlib.sha256(b).hexdigest()==pin
assert hashlib.sha256((root/'conqer clients/-NewGeneration-/Conquer.exe').read_bytes()).hexdigest()==pin
pe=struct.unpack_from('<I',b,60)[0];op=pe+24;ib=struct.unpack_from('<I',b,op+28)[0]
sections=[]
for i in range(struct.unpack_from('<H',b,pe+6)[0]):
 o=op+struct.unpack_from('<H',b,pe+20)[0]+40*i
 _,va,size,raw=struct.unpack_from('<IIII',b,o+8)
 sections.append((va,size,raw))
def at(a,n):
 for va,size,raw in sections:
  if va<=a-ib and a-ib+n<=va+size:
   j=raw+a-ib-va;return b[j:j+n]
 raise ValueError(hex(a))
def check(a,s):
 x=bytes.fromhex(s);assert at(a,len(x))==x,hex(a)
def call(a,target):
 x=at(a,5);assert x[0]==0xe8 and a+5+struct.unpack_from('<i',x,1)[0]==target,hex(a)
# Receive branches, not only outgoing requests.
check(0x7bd3c5,'0fb64808')
check(0x7bd3d1,'49')
check(0x7bd3d2,'0f84f2020000')
check(0x7bd3d8,'49')
check(0x7bd3d9,'0f84ad020000')
check(0x7bd68c,'ff7010')
call(0x7bd692,0x75338a)
check(0x7533c3,'3b4508')
check(0x7bd6ca,'66395814')
check(0x7bd736,'ff701c')
check(0x7bd73b,'ff7018')
check(0x7bd862,'0fb74048')
call(0x7bd869,0x73d05a)
check(0x7bd874,'0fb7404a')
check(0x7bd886,'0fb7404c')
call(0x7bd8b2,0x7531d7)
print('NATIVE_WAREHOUSE_ACK_STATIC_PASS')
