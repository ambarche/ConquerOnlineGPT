"""Read-only comparison of CAST table candidates in pinned local images."""
import hashlib, struct
from pathlib import Path
r=Path(r'D:\CQ GPT')
b=(r/'ClientCandidates/5987-ReadOnlyQualification/Conquer.exe').read_bytes()
assert hashlib.sha256(b).hexdigest()=='2108607e86735c49f5fea050f045a2373c9f9038762ac8499da4702f98978916'
lib=(r/'Albetros1.1 source/Albetros.Game/bin/Debug/libeay32.dll').read_bytes()
assert hashlib.sha256(lib).hexdigest()=='95550b81825ae3fb4298b0de1f7ebd116754d99483a6d73cc7271e002484a928'
pe=struct.unpack_from('<I',b,60)[0];op=pe+24;ib=struct.unpack_from('<I',b,op+28)[0]
sections=[]
for i in range(struct.unpack_from('<H',b,pe+6)[0]):
 o=op+struct.unpack_from('<H',b,pe+20)[0]+40*i
 _,va,size,raw=struct.unpack_from('<IIII',b,o+8);sections.append((va,size,raw))
def at(addr,n):
 for va,size,raw in sections:
  if va<=addr-ib and addr-ib+n<=va+size:
   p=raw+addr-ib-va;return b[p:p+n]
 raise ValueError(addr)
for i in range(8):
 candidate=at(0x95f05c+1024*i,1024)
 pos=lib.find(candidate[:8])
 assert pos>=0
 a=struct.unpack('<256I',candidate);z=struct.unpack_from('<256I',lib,pos)
 diff=[j for j,(x,y) in enumerate(zip(a,z)) if x!=y]
 print('table',i+1,'matching_words',256-len(diff),'different_indices',diff)
print('Static candidate comparison only; effective runtime table bases and values not qualified.')
