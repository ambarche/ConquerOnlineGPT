from pathlib import Path
import subprocess,sys
repo=Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
import os
output_root=repo/('build-next' if os.environ.get('CE_RELAY_STAGE')=='1' else 'build')
script=repo/'scripts'/'Build-ClassicEvolutionBaseline.py'
log=output_root/'ClassicEvolution.Native'/'Build.Attempt.log'
log.parent.mkdir(parents=True,exist_ok=True)
p=subprocess.run([sys.executable,str(script)],capture_output=True,text=True)
log.write_text(p.stdout+p.stderr,encoding='utf-8')
for x in (p.stdout+p.stderr).splitlines()[-6:]:
    print(x[:280])
print('BUILD_EXIT='+str(p.returncode))
sys.exit(p.returncode)
