import ast,struct,re,json,io,contextlib
from pathlib import Path
base=Path(r'D:\CQ GPT\ClientCandidates\5987-FullPlayStage-20261217')
dll=base/'Client'/'Assist.dll'
raw=dll.read_bytes()
def module_defs(path,names):
    tree=ast.parse(Path(path).read_text(encoding='utf-8-sig'))
    defs=[node for node in tree.body if isinstance(node,ast.FunctionDef) and node.name in names]
    env={'struct':struct}
    exec(compile(ast.Module(body=defs,type_ignores=[]),'<functions>','exec'),env)
    return env
imports_funcs=module_defs(base/'Audit-UnsignedPE.py',{'u16','u32','cstring','imports'})
exports_funcs=module_defs(base/'Compare-AssistExports.py',{'exports'})
pe_imports,status=imports_funcs['imports'](str(dll))
exports=exports_funcs['exports'](str(dll))
print('PE_IMPORT_PARSER='+status)
ascii_strings=[s.decode('latin1') for s in re.findall(rb'[\x20-\x7e]{4,}',raw)]
utf16_strings=[s.decode('utf-16le') for s in re.findall(rb'(?:[\x20-\x7e]\x00){4,}',raw)]
exe_strings_ascii=sorted(set(x.strip() for x in ascii_strings if x.strip().lower().endswith('.exe')),key=str.lower)
exe_strings_utf=sorted(set(x.strip() for x in utf16_strings if x.strip().lower().endswith('.exe')),key=str.lower)
all_exe=sorted(set(exe_strings_ascii+exe_strings_utf),key=str.lower)
print('ASCII_EXE_COUNT='+str(len(exe_strings_ascii)))
print('UTF16_EXE_COUNT='+str(len(exe_strings_utf)))
print('ALL_EXE_STRINGS='+('; '.join(all_exe) if all_exe else '(none)'))
expnames=sorted(exports.keys(),key=str.lower)
print('EXPORTS_COUNT='+str(len(expnames)))
print('EXPORTS_FULL='+' | '.join(expnames))
print('IMPORT_MODULE_COUNT='+str(len(pe_imports)))
for mod,funcs in pe_imports:
 print('IMPORTS_'+mod+'='+(' | '.join(funcs) if funcs else '(none)'))
result=dict(archive_dll=str(dll),all_exe_strings=all_exe,ascii_exe=exe_strings_ascii,utf16_exe=exe_strings_utf,exports=expnames,imports={mod:funcs for mod,funcs in pe_imports})
out=Path(r'D:\CQ GPT\ClientCandidates\5987-ArchiveReference\StaticEvidence-20261218\Assist-FullPE-Strings.json')
out.write_text(json.dumps(result,indent=2),encoding='utf-8')
print('FILE='+str(out))
