# Read-only static evidence; no execution of the client or credentials.
import hashlib, struct, re
from pathlib import Path
root=Path(r'D:\CQ GPT')
client=root/'ClientCandidates/5987-ReadOnlyQualification/Conquer.exe'
active=root/'conqer clients/-NewGeneration-/Conquer.exe'
b=client.read_bytes()
pin='2108607e86735c49f5fea050f045a2373c9f9038762ac8499da4702f98978916'
assert hashlib.sha256(b).hexdigest()==pin
assert hashlib.sha256(active.read_bytes()).hexdigest()==pin
pe=struct.unpack_from('<I',b,60)[0]; op=pe+24; ib=struct.unpack_from('<I',b,op+28)[0]
sections=[]
for i in range(struct.unpack_from('<H',b,pe+6)[0]):
 o=op+struct.unpack_from('<H',b,pe+20)[0]+40*i
 _,va,size,raw=struct.unpack_from('<IIII',b,o+8)
 sections.append((va,size,raw))
def at(addr,n):
 for va,size,raw in sections:
  if va<=addr-ib and addr-ib+n<=va+size:
   pos=raw+addr-ib-va
   return b[pos:pos+n]
 raise ValueError(hex(addr))
def call(addr,target):
 a=at(addr,5)
 assert a[0]==0xe8 and addr+5+struct.unpack_from('<i',a,1)[0]==target
def check(addr,hexbytes):
 expected=bytes.fromhex(hexbytes)
 assert at(addr,len(expected))==expected,hex(addr)
call(0x74cebc,0x7c2fba)
check(0x74cec3,'85ff0f8d9d000000') # negative parser result -> failure path
check(0x74ced2,'680f020000') # source line 527
check(0x7c3227,'83c8ff') # parser failure return -1
call(0x7c3030,0x8172c0)
call(0x7c3052,0x816c80)
check(0x7c3057,'8b850b040000')
check(0x7c3060,'3d00040000')
check(0x7c306e,'83f80c')
call(0x7c30a8,0x816c80)
check(0x7c30c7,'85c00f8558010000')
for addr in (0x7c30ea,0x7c3121,0x7c3157,0x7c316c,0x7c31e5,0x7c329c):
 call(addr,0x7c2943)
check(0x7c30ef,'83f808')
check(0x7c3126,'83f808')
call(0x7c31ca,0x818920)
call(0x7c3274,0x818920)
call(0x7c3282,0x818c80)
call(0x7c3390,0x818c90)
check(0x7c3398,'83f8ff')
print('PASS pinned native parser call chain and validation branches')
# Group arithmetic, independent of client-specific crypto code.
s=(root/'Albetros1.1 source/Albetros.Game/BlowfishExchange.cs').read_text(encoding='utf-8-sig')
p=int(re.search(r'string P = "([0-9A-F]+)"',s).group(1),16)
g=int(re.search(r'string G = "([0-9A-F]+)"',s).group(1),16)
def probable(n):
 if n<3:return n==2
 if n%2==0:return False
 d=n-1;k=0
 while d%2==0:d//=2;k+=1
 for a in (2,3,5,7,11,13,17,19,23,29,31,37,41,43,47,53):
  x=pow(a,d,n)
  if x in (1,n-1):continue
  for _ in range(k-1):
   x=pow(x,2,n)
   if x==n-1:break
  else:return False
 return True
assert p.bit_length()==512 and 1<g<p-1
print('GROUP bits=',p.bit_length(),'probable_prime=',probable(p),'safe_prime_candidate=',probable((p-1)//2),'generator_range=',1<g<p-1)
# Synthetic DH agreement, no live account or session.
a=123456789;b_secret=987654321
A=pow(g,a,p);B=pow(g,b_secret,p)
assert 1<A<p-1 and 1<B<p-1 and pow(B,a,p)==pow(A,b_secret,p)
print('PASS synthetic DH arithmetic; actual native DH operation still unverified')
print('RESULT static evidence only; no runtime failure branch identified')
