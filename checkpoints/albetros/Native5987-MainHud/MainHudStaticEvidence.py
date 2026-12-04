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
# New qualification: exact jump-table cases and value reads, not a repeat of framing checks.
cases={0:0x7c7b51,1:0x7c7b09,2:0x7c7bf2,3:0x7c7b41,4:0x7c7b88,5:0x7c7c51,7:0x7c7f4d,8:0x7c7fab,10:0x7c7f26,12:0x7c79ed,13:0x7c7f5d,14:0x7c7f6b,15:0x7c7f79,16:0x7c7f87,29:0x7c7886}
for t,a in cases.items():
 assert struct.unpack('<I',at(0x7c94ac+t*4,4))[0]==a,t
for a,x in [(0x7c7b51,'ff7014'),(0x7c7b0c,'ff7014'),(0x7c7bf2,'ff7014'),(0x7c7b41,'ff7014'),(0x7c7bad,'ff740e14'),(0x7c7ca9,'8b5406148b740618'),(0x7c7f4d,'ff7014'),(0x7c7fab,'8b4014'),(0x7c7f26,'8b4014'),(0x7c7a21,'837c061428'),(0x7c7f5d,'8b4014'),(0x7c7f6b,'8b4014'),(0x7c7f79,'8b4014'),(0x7c7f87,'8b4014'),(0x7c7891,'ff740e14')]:
 check(a,x)
print('MAIN_HUD_RECEIVER_PASS: 15 case targets and 15 value reads; semantic labels from existing server enum')
