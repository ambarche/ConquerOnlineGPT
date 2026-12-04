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
# Action 161 dispatch: 154+1+6, identity and positive state at +12.
check(0x750f47,'81e99a000000')
check(0x750f53,'49')
check(0x750f5a,'83e906745c')
check(0x750fbc,'ff7008')
check(0x750fe1,'39780c0f9fc0')
call(0x750feb,0x66836e)
check(0x750ff6,'39780c')
call(0x751004,0x673ea7)
check(0x66836e,'8a44240488411cc20400')
check(0x673f5a,'6a1e')
# Walk constructor, receiver and remote direction lookup.
check(0x7b599e,'6a185866894604')
check(0x7b59a5,'b81527000066894606')
check(0x7b59b4,'897808')
check(0x7b59bd,'884804')
check(0x7b59c9,'88480c')
check(0x7b59d5,'894810')
check(0x7b59e1,'894814')
check(0x7b5b52,'0fb64804')
check(0x7b5b73,'8bb96c8c9500')
check(0x7b5b79,'8b994c8c9500')
dx=struct.unpack('<8i',at(0x958c4c,32));dy=struct.unpack('<8i',at(0x958c6c,32))
print('Native remote direction tables',dx,dy)
assert dx==(0,-1,-1,-1,0,1,1,1)
assert dy==(1,1,0,-1,-1,-1,0,1)
print('NATIVE_AWAY_MONSTER_STATIC_PASS')
