"""Local offline builds. Uses installed compilers, never downloads dependencies."""
import json, os, sys, subprocess, shutil, zipfile, base64
from pathlib import Path
from xml.sax.saxutils import escape

root = Path(__file__).resolve().parents[1]
os.chdir(root)
assets = root / "assets"
out = root / "build"
out.mkdir(exist_ok=True)
config = json.loads((assets/"config.json").read_text("utf8"))

def run(*args):
    subprocess.run([str(a) for a in args], check=True)

def bundle(folder, test=False):
    folder.mkdir(parents=True, exist_ok=True)
    html = (assets/"index.html").read_text("utf8")
    for key, name in dict(STYLE="style.css", CONFIG="config.json", CORE="core.js", WIDGETS="widgets.js", APP="app.js").items():
        html = html.replace("/*"+key+"*/", (assets/name).read_text("utf8"))
    encoded=lambda name:base64.b64encode((assets/name).read_bytes()).decode()
    media=dict(fonts=json.loads((assets/"fonts.json").read_text("utf8")),ofl=(assets/"OFL.txt").read_text("utf8"),
               attached=[encoded("font0.ttf"),encoded("font1.ttf")],portrait=encoded("portrait.png"))
    scripts="\n".join((assets/filename).read_text("utf8") for filename in ("studio.js","health.js","orbit.js"))
    html=html.replace("/*STUDIO*/","const media="+json.dumps(media)+";\n"+scripts)
    assert len(html.encode("utf-8"))<1900000
    if test:
        js=(root/"test/ui.js").read_text("utf8")
        html=html.replace("</body>", "<script>"+js+"</script></body>")
    (folder/"index.html").write_text(html, encoding="utf8")
    shutil.copyfile(assets/"sql.json",folder/"sql.json")
    shutil.copyfile(assets/"fonts.json",folder/"fonts.json")

def windows(test,classic=False,desk=False):
    folder=out/("desk-test" if desk else "classic-test" if classic else "uitest" if test else "windows")
    bundle(folder,test and not desk)
    (folder/"name").write_text(config["name"],encoding="utf8")
    dll=Path(os.environ["ProgramFiles"])/"Microsoft Office/root/Office16/ADDINS/Microsoft Power Query for Excel Integrated/bin"
    csc=Path(os.environ["WINDIR"])/"Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    run(csc,"/nologo","/target:winexe","/platform:x64","/codepage:65001","/optimize+",
        *(["/win32icon:"+str(out/"setup02/void.ico")] if (out/"setup02/void.ico").exists() else []),
        "/win32manifest:"+str(root/"native/App.manifest"),"/out:"+str(folder/"VOID.exe"),"/define:"+("DESK_TEST" if desk else "CLASSIC_TEST" if classic else "TEST" if test else "LOCAL"),
        "/r:System.Windows.Forms.dll","/r:System.Drawing.dll","/r:System.Web.Extensions.dll",
        *["/r:"+str(dll/("Microsoft.Web.WebView2."+name+".dll")) for name in ("Core","WinForms")],
        *["/resource:"+str(folder/f)+","+k for k,f in dict(html="index.html",sql="sql.json",name="name",fonts="fonts.json").items()],
        *["/resource:"+str(assets/("font%d.ttf"%i))+",font%d"%i for i in (0,1)],
        "/resource:"+str(assets/"portrait.png")+",portrait",root/"native/Rain.cs",root/"native/Renderer.cs",root/"native/Studio.cs",root/"native/Orbit.cs",root/"native/Wallpaper.cs",root/"native/Shell.cs",root/"native/Desk.cs",root/"native/DeskDraw.cs",root/"native/Windows.cs",root/"native/Classic.cs",root/"native/ClassicWidgets.cs",root/"native/Fonts.cs")
    if test:
        data=folder/"TestData"
        data.mkdir(exist_ok=True)
        if (data/"void.db").is_file(): (data/"void.db").rename(data/("test-"+str(__import__("time").time_ns())+".db"))
        for n in range(2):
            for name in ["result.txt","failure.txt"]:
                (data/name).unlink(missing_ok=True)
            subprocess.run([folder/"VOID.exe"],check=True,timeout=40)
            if (data/"failure.txt").exists(): raise RuntimeError((data/"failure.txt").read_text("utf8"))
            result=(data/"result.txt").read_text("utf8")
            print(result)
            assert result=="TEST:PASS"+str(n+1)

def android():
    sdk=Path(os.environ.get("ANDROID_HOME","C:/Android/sdk"))
    tools=sdk/"build-tools/34.0.0"
    jar=sdk/"platforms/android-34/android.jar"
    folder=out/"android"
    bundle(folder/"assets")
    manifest=folder/"AndroidManifest.xml"
    manifest.write_text(Path("native/android/AndroidManifest.xml").read_text("utf8").replace("@NAME@",escape(config["name"])),encoding="utf8")
    classes=folder/"classes"
    classes.mkdir(exist_ok=True)
    run("javac","-encoding","UTF-8","--release","8","-classpath",jar,"-d",classes,*Path("native/android").glob("*.java"))
    run("java","-cp",tools/"lib/d8.jar","com.android.tools.r8.D8","--min-api","26","--lib",jar,"--output",folder,*classes.rglob("*.class"))
    run(tools/"aapt.exe","package","-f","-M",manifest,"-I",jar,"-A",folder/"assets","-S",root/"native/android/res","-F",folder/"base.apk")
    with zipfile.ZipFile(folder/"base.apk","a") as apk:apk.write(folder/"classes.dex","classes.dex")
    run(tools/"zipalign.exe","-f","4",folder/"base.apk",folder/"aligned.apk")
    key=Path.home()/".android/debug.keystore"
    signer=["java","-jar",tools/"lib/apksigner.jar"]
    run(*signer,"sign","--ks",key,"--ks-key-alias","androiddebugkey","--ks-pass","pass:android","--key-pass","pass:android","--out",folder/"VOID-debug.apk",folder/"aligned.apk")
    run(*signer,"verify","--verbose",folder/"VOID-debug.apk")
    run(tools/"zipalign.exe","-c","4",folder/"VOID-debug.apk")

if __name__=="__main__":
    if "windows" in sys.argv:windows(False)
    if "desk" in sys.argv:windows(True,False,True)
    if "android" in sys.argv:android()
    if "test" in sys.argv:windows(True)
    if "classic" in sys.argv:windows(True,True)
