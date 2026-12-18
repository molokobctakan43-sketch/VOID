"""Build the offline per-user setup from local release files. No network or elevation."""
from pathlib import Path
import os, sys, subprocess, zipfile, hashlib, uuid, shutil
root=Path(__file__).resolve().parents[1]
os.chdir(root)
out=root/"build"/"setup02"
out.mkdir(exist_ok=True,parents=True)
csc=Path(os.environ["WINDIR"])/"Microsoft.NET/Framework64/v4.0.30319/csc.exe"
from icon import make
make(out)
if "icon" in sys.argv:sys.exit()
app=root/"build/windows/VOID.exe"
project=out/"VOID-0.7-PC.zip"
files=[root/name for name in ("README.md","pubspec.yaml",".gitignore")]
for d in ("assets","native","test","tools","lib","docs"):
    files.extend(p for p in (root/d).rglob("*") if p.is_file() and p.suffix.lower() in {".cs",".js",".cjs",".java",".py",".ps1",".dart",".css",".json",".html",".xml",".manifest",".ttf",".txt",".png"})
files.append(app)
with zipfile.ZipFile(project,"w",compression=zipfile.ZIP_DEFLATED) as z:
    for p in files:z.write(p,"VOID/"+p.relative_to(root).as_posix())
with zipfile.ZipFile(project) as z:
    assert z.testzip() is None
    assert {"VOID/assets/sql.json","VOID/native/Windows.cs","VOID/build/windows/VOID.exe"} <= set(z.namelist())
for check in [True,False]:
    exe=out/("CheckSetup.exe" if check else "VOID-Setup.exe")
    subprocess.run([csc,"/nologo","/target:winexe","/platform:x64","/codepage:65001","/optimize+",
      "/out:"+str(exe),"/define:"+("VERIFY" if check else "LOCAL"),"/win32icon:"+str(out/"void.ico"),
      "/r:Microsoft.CSharp.dll","/r:System.Windows.Forms.dll","/resource:"+str(app)+",app",
      "/resource:"+str(out/"void.ico")+",icon","/resource:"+str(project)+",project",root/"native/Setup.cs"],check=True)
    if check:
        test_dir=out/("verify-"+uuid.uuid4().hex[:8])
        test_dir.mkdir()
        test_exe=test_dir/exe.name
        shutil.copyfile(exe,test_exe)
        base=test_dir/"check"
        for i in range(2):
            subprocess.run([test_exe],timeout=25,check=True)
            assert (base/"result.txt").read_text()=="OK"
            for name,p in [("VOID.exe",app),("VOID-0.7-PC.zip",project)]:
                assert (base/"Programs/VOID"/name).read_bytes()==p.read_bytes()
            print("Installer check",i+1,"OK")
    else: print(exe.name,exe.stat().st_size,hashlib.sha256(exe.read_bytes()).hexdigest())