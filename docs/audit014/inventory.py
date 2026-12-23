from pathlib import Path as P
import re,csv,os,collections,hashlib
a=P('docs/audit014')
s=P.cwd().parents[1]/'TimbreFacet-0.1.3-dev'/P.cwd().name
rt=next(p for p in P('release').iterdir() if (p/'TimbreFacet.exe').exists())
with (a/'bindings.csv').open('w',encoding='utf-8-sig',newline='') as f:
 w=csv.writer(f);w.writerow(['file','line','method','matches','source'])
 for p in sorted(P('src').glob('*.cs')):
  m=''
  for i,l in enumerate(p.read_text(encoding='utf-8-sig').splitlines(),1):
   h=re.match(r'^ (?:[\w<>\[\]]+ )+(\w+)\(',l)
   if h:m=h[1]
   keys=re.findall(r'\b(?:btn|dial|slider|combo|param|check|toggle|Button|CheckBox|RadioButton|TextBox|PasswordBox|ComboBox|Slider|ListBox|MenuItem|Click|SelectionChanged|Checked|Unchecked|TextChanged|ValueChanged|KeyDown|PreviewKeyDown|MouseDown|MouseWheel|Drop|conf\.\w+|k\[\d+\]|val\[\d+\])',l)
   if keys:w.writerow([p.name,i,m,','.join(dict.fromkeys(keys)),l.strip()])
with (a/'files.txt').open('w',encoding='utf8') as out:
 for root in [P(x) for x in ('webui','assets','tools','vendor','models')]+[rt/x for x in ('runtime','webui','tools','models','assets')]:
  src=s/root if not root.is_relative_to(rt) else s/'release'/'0.1.3'/rt.name/root.name
  n=b=links=0
  for r,ds,fs in os.walk(src):
   ds[:]=[d for d in ds if d not in ['__pycache__','.git']]
   for name in fs:
    if name.endswith('.pyc') or name=='.gitkeep':continue
    q=P(r)/name;p=root/q.relative_to(src);u=q.stat();v=p.stat()
    assert v.st_nlink==1 and u.st_size==v.st_size,p
    n+=1;b+=v.st_size;links+=u.st_nlink>1
  print(root,n,b,links,0,file=out,flush=True)
 for name in 'README.md MODEL_GUIDE.md README-FOR-GEMINI.md CHANGELOG-0.1.3.md docs/SOURCE-PORT-STATE.md docs/NATIVE-RVC-MIGRATION.md docs/PARITY-RVC-VOICEMEETER.md docs/TEST-REPORT-0.1.3.md release/0.1.3/RELEASE-MANIFEST.md'.split():
  data=(s/name).read_bytes();print(name,len(data.decode('utf-8-sig').splitlines()),hashlib.sha256(data).hexdigest(),file=out)
