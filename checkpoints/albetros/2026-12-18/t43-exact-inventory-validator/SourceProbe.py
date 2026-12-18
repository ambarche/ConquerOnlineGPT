from pathlib import Path
import re,hashlib
root=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
sources={
 'combat':root/'Combat5517-GuildMagicDef'/'Database.cs',
 'overlay':root/'Build-v3'/'WorldOverlay'/'Database.cs',
 'primary':Path(r'D:\CQ GPT\Albetros1.1 source\Albetros.Game\Database\Database.cs')
}
startwords=['internal static bool IsItemEquipmentPosition','internal sealed class ItemAttributeChange','internal sealed class InventoryWrite','internal static bool ValidInventoryWrites']
def extract(s,mark):
 at=s.find(mark)
 if at<0:raise ValueError('Method not found: '+mark)
 start=s.rfind('\n',0,at)+1
 opening=s.find('{',at)
 level=0
 for i in range(opening,len(s)):
  if s[i]=='{':level+=1
  elif s[i]=='}':
   level-=1
   if level==0:return s[start:i+1]
 raise ValueError('Unclosed source')
chunks={}
for name,path in sources.items():
 s=path.read_text(encoding='utf-8-sig')
 chunks[name]=[extract(s,mark) for mark in startwords]
 print('SOURCE',name,'SHA256',hashlib.sha256(path.read_bytes()).hexdigest().upper(),'BLOCK_HASHES',
  ','.join(hashlib.sha256(x.encode()).hexdigest()[:16] for x in chunks[name]),flush=True)
assert all(chunks['combat'][i]==chunks['overlay'][i] for i in range(4)), 'Combat/overlay method drift'
if chunks['primary']!=chunks['combat']:print('PRIMARY_METHODS_DIFFER_FROM_CP03_COMBAT',flush=True)
template=(root/'T43-TypedInventoryFixture-20261218'/'TypedInventoryFixture.Template.cs').read_text(encoding='utf-8')
marker='//__EXTRACT_SOURCE__'
assert template.count(marker)==1
body='\n\n'.join(chunks['combat'])
path=root/'T43-TypedInventoryFixture-20261218'/'TypedInventoryFixture.Exact.cs'
path.write_text(template.replace(marker,body),encoding='utf-8')
print('GENERATED',path,'SOURCE_LINES',len(path.read_text().splitlines()),'SOURCE_EXACT_SHA256',hashlib.sha256(body.encode()).hexdigest().upper())
