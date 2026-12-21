from pathlib import Path
import json,sys
repo=Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
root=Path(r'D:\CQ GPT\conqer clients\-NewGeneration-')
data=json.loads((repo/'docs/inventory/cp03-client-trust-batch-20261222.json').read_text(encoding='utf-8'))
sigs=json.loads((repo/'docs/inventory/cp03-signtool-batch-20261222.json').read_text(encoding='utf-8-sig'))
by={f['file'].lower():f for f in data['files']}
v={f['file'].lower():f for f in sigs}
checks=[]
def t(name,boolean):checks.append({'name':name,'pass':bool(boolean)})
t('Reject Conquer HashMismatch',by['conquer.exe']['signature']=='HashMismatch')
t('Reject expired/untrusted Chat and GameData until digest validation',
  all(by[x]['signature']!='Valid' and v[x]['verifyExit']!=0 for x in ('chat.dll','gamedata.dll')))
t('Reject expired/untrusted NdSafeDll and RoleView until digest validation',
  all(by[x]['signature']!='Valid' and v[x]['verifyExit']!=0 for x in ('ndsafedll.dll','roleview.dll')))
banned={'openprocess','createtoolhelp32snapshot','writeprocessmemory','createremotethread','setwindowshookexa','setwindowshookexw'}
t('DataThread lacks prohibited DIRECT imports',
  not (banned & {x.lower() for x in by['datathread.dll']['sensitiveImports']}))
hooks={'SetWindowsHookExA','UnhookWindowsHookEx','CallNextHookEx'}
t('Net contains owner-decision hook APIs',hooks.issubset(set(by['net.dll']['sensitiveImports'])))
t('Microsoft-signed SysWOW64 msvcp60 available',
  any('SysWOW64' in x['file'] and x['signature']=='Valid' for x in data['microsoftRuntimeAlternatives']))
manifest=root/'Microsoft.VC90.MFC'/'Microsoft.VC90.MFC.manifest'
t('MFC90 manifest references mfcm90 and cannot remove without replacement',
  manifest.is_file() and 'mfcm90.dll' in manifest.read_text(encoding='utf-8-sig',errors='replace').lower())
mods={x.lower() for x in by['conquer.exe']['importModules']}
t('No static Conquer imports ndist or NDSound; dynamic use UNVERIFIED',
  'ndist.dll' not in mods and 'ndsound.dll' not in mods)
assert len(checks)==8
out={'Unit':'GATE2_NEGATIVE_GUARDS','Assertions':f"{sum(x['pass'] for x in checks)}/8",
     'Checks':checks,'ClientTrustGate':'NO-GO','VerifyFiles':'NOT_PASSED',
     'DynamicLoadDependencies':'UNVERIFIED','SourceAssetsChanged':False}
(repo/'docs/inventory/cp03-gate2-negative-20261222.json').write_text(json.dumps(out,indent=2)+'\n',encoding='utf-8')
print('GATE2_NEGATIVE_ASSERTIONS='+out['Assertions'])
print('ACTUAL_TRUST_VERIFICATION=NO_GO')
print('CLIENT_EXECUTED=NO')
if out['Assertions']!='8/8':sys.exit(1)
