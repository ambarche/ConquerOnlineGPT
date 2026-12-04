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
# Normal NPC click passes UID as second argument, other arguments zero.
check(0x792bd6,'5353ff75088d8ddcfbffff53')
call(0x792be2,0x79e7c1)
check(0x79e7cf,'6a1459668908')
check(0x79e7db,'b9ef07000066894802')
check(0x79e7ef,'894104')
check(0x79e7fc,'89480c')
check(0x79e809,'894808')
check(0x79e817,'66894810')
check(0x79e826,'66894812')
# Dialog packer at +16; constructor/receiver option, action, data and length.
check(0x7967ab,'83c01050')
call(0x7967b1,0x868370)
check(0x796862,'88480f')
check(0x79686e,'88480e')
check(0x79688a,'894808')
check(0x796893,'b9f007000066894802')
check(0x7968ad,'83c013668901')
check(0x7968be,'894104')
check(0x796911,'0fb6400f')
check(0x796ace,'0fb7400c')
check(0x796bea,'0fb6400e')
check(0x796ce5,'83f864')
# Both normal dialog answer call sites pass action 101.
check(0x5834c5,'6a65')
call(0x5834d4,0x792a88)
check(0x58414f,'6a65')
call(0x58415d,0x792a88)
print('NATIVE_NPC_STATIC_PASS')
