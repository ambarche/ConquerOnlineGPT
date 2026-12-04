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
# 1008 retains the legacy identity/attributes prefix; added tail.
check(0x7d548b,'b8f0030000')
check(0x7d54b3,'0fb64810')
check(0x7d551a,'ff7008')
check(0x7d551f,'ff7004')
check(0x7d5555,'0fb7400c')
check(0x7d5567,'0fb7400e')
check(0x7d567a,'ff7040')
check(0x7d567f,'ff703c')
call(0x7d5682,0x73de5f)
for a,c in [(0x7d568d,0x7d5694),(0x7d58f9,0x7d5900),(0x7d5bd5,0x7d5bdc)]:
 check(a,'0fb74044')
 call(c,0x73d05a)
check(0x73d05e,'85c07f0333c040')
check(0x73d065,'898104020000')
check(0x7d59e9,'0fb74046')
call(0x7d5a0d,0x684d0e)
check(0x684d2a,'8b451048741248')
# 5517 equivalent stack setter at +64, verified independently.
from pathlib import Path
old=Path(r'D:\CQ GPT\5517 client\Conquer.exe').read_bytes()
assert hashlib.sha256(old).hexdigest().upper()=='B6BA5AB8573EC073EA271F57B16FA14DE1C67BFB44EFD5AA7CFBFC0D3B488A62'
pe=struct.unpack_from('<I',old,0x3c)[0]
num=struct.unpack_from('<H',old,pe+6)[0]
opt=struct.unpack_from('<H',old,pe+20)[0]
base=struct.unpack_from('<I',old,pe+52)[0]
def oldat(addr,n):
 for j in range(num):
  off=pe+24+opt+40*j
  _,va,size,raw=struct.unpack_from('<IIII',old,off+8)
  if va<=addr-base and addr-base+n<=va+size:
   return old[raw+addr-base-va:raw+addr-base-va+n]
 raise AssertionError(hex(addr))
assert oldat(0x762cfc,4)==bytes.fromhex('0fb74040')
assert oldat(0x67d810,7)==bytes.fromhex('85c07f036a0158')
assert 0x762d06+struct.unpack('<i',oldat(0x762d02,4))[0]==0x67d80c
# Native fixed item action format and read-only warehouse money.
check(0x75a020,'6a5c59668908')
check(0x75a02c,'b9f103000066894802')
check(0x75a040,'894104')
check(0x75a04d,'894808')
check(0x75a05a,'89480c')
check(0x75a068,'66894810')
check(0x75a2da,'0fb74810')
check(0x75a2fc,'83e903')
check(0x75a9a8,'ff7108')
check(0x75a71a,'ff7108')
check(0x75a832,'8b700c')
check(0x75a53c,'ff710c')
check(0x75a522,'ff710c')
check(0x75a32e,'8b7808')
check(0x75a35c,'8b700c')
call(0x768a73,0x75a011)
check(0x768a68,'6a096a0056')
# Native warehouse request and list layout.
check(0x7bd276,'6a5059668908')
check(0x7bd282,'b94e04000066894802')
check(0x7bd294,'894804')
check(0x7bd2a0,'884808')
check(0x7bd2ac,'894810')
check(0x7bd2b8,'884809')
check(0x7bd2c5,'6689480a')
call(0x6f5f4d,0x7bd265)
check(0x7bd8ee,'663b4814')
check(0x7bdb12,'83c738')
check(0x7bd95e,'ff701c')
check(0x7bd963,'ff7018')
check(0x7bd971,'8a440720')
check(0x7bd97e,'8a440721')
check(0x7bd98b,'8a440722')
check(0x7bd998,'8b440724')
check(0x7bd9a5,'8a440728')
check(0x7bd9b2,'8a440729')
check(0x7bd9c6,'0fb644072a')
check(0x7bd9d7,'0fb744072c')
check(0x7bd9e8,'0fb744072e')
check(0x7bd9f9,'ff740734')
check(0x7bda0a,'ff740738')
check(0x7bda1b,'66837c073000')
check(0x7bda3e,'0fb6440732')
check(0x7bda51,'0fb6440733')
check(0x7bda64,'0fb644072b')
check(0x7bda77,'ff74073c')
check(0x7bda8a,'ff7044')
check(0x7bda8f,'ff7040')
check(0x7bda9d,'0fb7440748')
call(0x7bdaa5,0x73d05a)
check(0x7bdab0,'0fb744074a')
check(0x7bdac3,'0fb744074c')
print('NATIVE_ITEM_WAREHOUSE_STATIC_PASS')
