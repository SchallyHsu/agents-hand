from pathlib import Path
import subprocess,json,os
root=Path(__file__).resolve().parents[1]/"dist"/"offline-tests"
tests=[
 ("完成","step","reported_done"),
 ("完成+126","observe","reported_done"),
 ("完成：17+25=42","observe","reported_done"),
 ("受阻+缺少样本","step","blocked"),
 ("未完成","step","blocked"),
 ("完成+无法找到","observe","check"),
 ("","step","check"),
 ("完成","observe","check"),
 ("mismatch","step","unknown"),
 ("failed","step","failed"),
 ("unknown","step","unknown"),
 ("lost","step","reported_done"),
 ("完成","run",None),
]
for fixture,cmd,expected in tests:
 (root/"calls.log").write_bytes(b"")
 text='测试 "短指令"'
 p=subprocess.run([str(root/"test.exe"),cmd,text],env=dict(os.environ,SD_FIXTURE=fixture),capture_output=True)
 data=json.loads(p.stdout)
 calls=[json.loads(line) for line in (root/"calls.log").read_text(encoding='utf8').splitlines()]
 assert data.get("feedback")==expected,(data,expected)
 assert [c[0] for c in calls]==(["start","run","wait"] if fixture in ("unknown","lost") else ["start","run"]),calls
 assert calls[1][1].startswith(text)
 assert (p.returncode==0)==(expected in ('reported_done',None)),(fixture,p.returncode)
 if cmd=="run":assert calls[1][1]==text
 if expected=='blocked':assert data['do_not_resend'] and data['next']=='stop_and_review'
 if fixture=='lost':assert data['looked_up'] and calls[2][1]==data['id']
 print(cmd,fixture or '(empty)',expected,'OK')
for cmd,n in [('step',142),('observe',139)]:
 for s in ('a'*(n+1),'','one\ntwo'):
  (root/"calls.log").write_bytes(b"")
  p=subprocess.run([str(root/"test.exe"),cmd,s],capture_output=True)
  assert json.loads(p.stdout)['state']=='invalid' and not (root/'calls.log').read_bytes()
print('All 19 scenarios passed')
