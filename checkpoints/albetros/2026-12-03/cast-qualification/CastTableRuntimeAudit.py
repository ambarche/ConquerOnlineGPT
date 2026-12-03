"""Read only the pinned client's fixed public CAST table region, never session memory."""
import ctypes as c, hashlib, struct, sys
from ctypes import wintypes as w
from pathlib import Path
root=Path(r'D:\CQ GPT')
client=root/'ClientCandidates/5987-ReadOnlyQualification/Conquer.exe'
b=client.read_bytes()
assert hashlib.sha256(b).hexdigest()=='2108607e86735c49f5fea050f045a2373c9f9038762ac8499da4702f98978916'
lib=(root/'Albetros1.1 source/Albetros.Game/bin/Debug/libeay32.dll').read_bytes()
assert hashlib.sha256(lib).hexdigest()=='95550b81825ae3fb4298b0de1f7ebd116754d99483a6d73cc7271e002484a928'
pe=struct.unpack_from('<I',b,60)[0]; op=pe+24
sections=[]
for i in range(struct.unpack_from('<H',b,pe+6)[0]):
 o=op+struct.unpack_from('<H',b,pe+20)[0]+40*i
 _,va,size,raw=struct.unpack_from('<IIII',b,o+8); sections.append((va,size,raw))
def at(rva,n):
 for va,size,raw in sections:
  if va<=rva and rva+n<=va+size:
   start=raw+rva-va; return b[start:start+n]
 raise ValueError('outside pinned file')
k=c.WinDLL('kernel32',use_last_error=True)
k.OpenProcess.argtypes=[w.DWORD,w.BOOL,w.DWORD]; k.OpenProcess.restype=w.HANDLE
k.ReadProcessMemory.argtypes=[w.HANDLE,c.c_void_p,c.c_void_p,c.c_size_t,c.POINTER(c.c_size_t)]; k.ReadProcessMemory.restype=w.BOOL
k.CloseHandle.argtypes=[w.HANDLE]; k.CloseHandle.restype=w.BOOL
pid,base=int(sys.argv[1]),int(sys.argv[2],0)
h=k.OpenProcess(0x1010,False,pid)
if not h: raise c.WinError(c.get_last_error())
try:
 for i in range(8):
  rva=0x55f058+i*1024
  buf=c.create_string_buffer(1024); got=c.c_size_t()
  if not k.ReadProcessMemory(h,base+rva,buf,1024,c.byref(got)) or got.value!=1024: raise c.WinError(c.get_last_error())
  words=struct.unpack('<256I',buf.raw)
  disk=struct.unpack('<256I',at(rva,1024))
  standard=struct.unpack_from('<256I',lib,887568-i*1024)
  aligned=struct.unpack('<256I',at(rva+4,1024))
  matches=lambda x,y:sum(a==z for a,z in zip(x,y))
  print('table',i+1,'runtime_vs_exact_disk',matches(words,disk),'runtime_vs_standard',matches(words,standard),'shifted_disk_vs_standard',matches(aligned,standard))
finally: k.CloseHandle(h)
print('READ_ONLY_CHECK_PASS; no keys or table contents exported')
