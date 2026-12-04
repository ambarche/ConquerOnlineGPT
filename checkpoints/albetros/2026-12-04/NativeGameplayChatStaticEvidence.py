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
# Object buffer base, packer base +28, count/length reader.
check(0x79c658,'8d4604898604040000');check(0x79c666,'83c01c');call(0x79c66c,0x868370)
check(0x86838d,'8b41040fb600c3')
check(0x8683a8,'0fb6028d5402018d740601')
# Outgoing fixed fields and seven appends.
check(0x79c816,'894808');check(0x79c823,'6689780c');check(0x79c82d,'6689480e')
check(0x79c83f,'894110');check(0x79c84b,'894814');check(0x79c857,'894818')
for a in (0x79c862,0x79c871,0x79c87d,0x79c889,0x79c897,0x79c8a5,0x79c8b1):call(a,0x8683d5)
check(0x79c8be,'b9ec03000066894802');call(0x79c8c9,0x868394)
check(0x79c8d4,'83c01f668901');check(0x79c8e5,'894104')
# The buffer is zeroed on construction; string packer appends byte lengths.
check(0x749175,'68000400008d7e046a0057');call(0x749180,0x8665b8)
check(0x868420,'880203d753881a')
# Receiver reads indices 0,1,2,3,6 and channel at +12.
for a,index,c in ((0x79d78d,0,0x79d791),(0x79d79b,1,0x79d79f),(0x79d7a9,2,0x79d7ad),(0x79d7bf,3,0x79d7c7),(0x79d7d1,6,0x79d7d5)):
 check(a,'6a%02x'%index);call(c,0x868454)
check(0x79d84c,'0fb7400c');check(0x79d986,'8b4810');check(0x79d98f,'8b4808')
check(0x79d998,'668b480c');check(0x79d9a3,'668b400e')
# Tick import and local clock hour/minute arithmetic.
check(0x656f7c,'ff2548698e00');check(0x656f9e,'8b41086bc064034104')
print('NATIVE_GAMEPLAY_CHAT_STATIC_PASS pinned hash, header, seven strings, receiver, length, clock')
