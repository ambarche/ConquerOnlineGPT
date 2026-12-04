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
# Read-only qualification of the existing HUD adapter and observed item gap.
check(0x7c6ab5,'ff7008')
check(0x7c6ada,'39580c')
check(0x7c6b8f,'6bf61c03c68b4810')
check(0x7c6b67,'83c61c')
check(0x7d548b,'b8f0030000')
check(0x7d54b3,'0fb64810')
check(0x7d56d6,'0fb64012')
check(0x7d551a,'ff7008')
check(0x7d551f,'ff7004')
check(0x7d5555,'0fb7400c')
check(0x7d5567,'0fb7400e')
check(0x7d568d,'0fb74044')
call(0x7d5694,0x73d05a)
check(0x7d58f9,'0fb74044')
call(0x7d5900,0x73d05a)
check(0x7d59e9,'0fb74046')
check(0x73d05e,'85c07f0333c040')
check(0x73d065,'898104020000')
# Generic receiver checks declared length against received body and copies it.
check(0x749527,'663bd075e9')
call(0x749545,0x866c52)
print('NATIVE_HUD_ITEM_STATIC_GAP_PASS: 10017 current shape supported; 1008 reads offsets 68 and 70, minimum readable body 72; full item field mapping unverified')
