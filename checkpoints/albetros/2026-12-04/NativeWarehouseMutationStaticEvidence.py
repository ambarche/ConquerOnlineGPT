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
# Deposit and withdrawal call sites pass actions 1 and 2.
check(0x6f5fc2,'6a00ff7510')
check(0x6f5fd7,'6a01')
call(0x6f5fdf,0x7bd265)
check(0x6f6038,'33db')
check(0x6f606b,'53ff7510')
check(0x6f607f,'6a02')
call(0x6f6087,0x7bd265)
check(0x7bd294,'894804')
check(0x7bd2a0,'884808')
check(0x7bd2ac,'894810')
check(0x7bd2b8,'884809')
check(0x7bd2c5,'6689480a')
print('NATIVE_WAREHOUSE_MUTATION_REQUEST_STATIC_PASS')
