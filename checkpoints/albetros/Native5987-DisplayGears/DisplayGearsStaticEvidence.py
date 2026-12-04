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
# New evidence only: action 46 receiver and its gear/selector calls.
check(0x75a2da,'0fb7')
check(0x75b59f,'3b410c')
for a,o,c,s,p,k in [
(0x75b65e,0x24,0x75b664,1,0x75b675,0x75b67c),
(0x75b693,0x28,0x75b699,2,0x75b6aa,0x75b6b1),
(0x75b6c8,0x2c,0x75b6ce,3,0x75b6df,0x75b6e6),
(0x75b732,0x30,0x75b738,4,0x75b749,0x75b750),
(0x75b6fd,0x34,0x75b703,5,0x75b714,0x75b71b),
(0x75b767,0x38,0x75b76d,6,0x75b77e,0x75b785),
(0x75b79c,0x3c,0x75b7a2,7,0x75b7b3,0x75b7ba),
(0x75b7d1,0x40,0x75b7d7,8,0x75b7e8,0x75b7ef),
(0x75b806,0x44,0x75b80c,9,0x75b81d,0x75b824),
(0x75b870,0x48,0x75b876,15,0x75b887,0x75b88e),
(0x75b83b,0x4c,0x75b841,16,0x75b852,0x75b859),
(0x75b8a5,0x50,0x75b8ab,17,0x75b8bc,0x75b8c3),
(0x75b8da,0x54,0x75b8e0,18,0x75b8f1,0x75b8f8)]:
 check(a,'ff71%02x'%o)
 call(c,0x742995)
 check(p,'6a%02x'%s)
 call(k,0x746ec3)
check(0x75b908,'ff710c')
call(0x75b90d,0x74175f)
check(0x741767,'85f67426')
check(0x74176b,'83fe017421')
check(0x741791,'89b760140000')
print('PASS: 13 slot receiver mappings and selector validation (static only)')
