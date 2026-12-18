using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;

[assembly: AssemblyTitle("Установка VOID")]
[assembly: AssemblyProduct("VOID")]
[assembly: AssemblyVersion("0.7.0.0")]

static class Setup {
    static byte[] Payload(string name) {
        using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var buffer=new MemoryStream()) {
            source.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
    static string Digest(byte[] bytes) {
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(bytes));
    }
    static void InstallFile(string path,string resource,string previous=null,string second=null,string third=null,string fourth=null,string fifth=null,string sixth=null) {
        byte[] bytes=Payload(resource);
        bool update=File.Exists(path);
        string backup=path+".0.1.bak";
        if(update){
            string hash=Digest(File.ReadAllBytes(path));
            if(Digest(bytes)==hash)return;
            bool v2=second!=null&&hash.Replace("-","")==second;
            if(v2)backup=path+".0.2.bak";
            bool v3=third!=null&&hash.Replace("-","")==third;
            if(v3)backup=path+".0.3.bak";
            bool v4=fourth!=null&&hash.Replace("-","")==fourth;
            if(v4)backup=path+".0.4.bak";
            bool v5=fifth!=null&&hash.Replace("-","")==fifth;
            if(v5)backup=path+".0.5.bak";
            bool v6=sixth!=null&&hash.Replace("-","")==sixth;
            if(v6)backup=path+".0.6.bak";
            if((!v6&&!v5&&!v4&&!v3&&!v2&&(previous==null||hash.Replace("-","")!=previous))||File.Exists(backup))
                throw new IOException("Уже есть другой файл: "+path+". Он сохранён без изменений.");
        }
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))file.Write(bytes,0,bytes.Length);
            if(Digest(File.ReadAllBytes(temp))!=Digest(bytes))throw new IOException("Проверка целостности не прошла.");
            if(update){
                File.Move(path,backup);
                try{File.Move(temp,path);}
                catch{if(!File.Exists(path))File.Move(backup,path);throw;}
            }else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static void Link(string folder,string exe) {
        if(String.IsNullOrEmpty(folder))throw new IOException("Не найдена папка для ярлыка.");
        Directory.CreateDirectory(folder);
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
        string path=Path.Combine(folder,"VOID.lnk");
        if(File.Exists(path)) {
            if(!String.Equals(shell.CreateShortcut(path).TargetPath,exe,StringComparison.OrdinalIgnoreCase)){
                path=Path.Combine(folder,"VOID Tracker.lnk");
                if(File.Exists(path)&&!String.Equals(shell.CreateShortcut(path).TargetPath,exe,StringComparison.OrdinalIgnoreCase))return;
            }
        }
        dynamic shortcut=shell.CreateShortcut(path);
        shortcut.TargetPath=exe;
        shortcut.WorkingDirectory=Path.GetDirectoryName(exe);
        shortcut.Description="VOID — личный трекер";
        shortcut.IconLocation=Path.Combine(Path.GetDirectoryName(exe),"VOID-07.ico")+",0";
        shortcut.Save();
        if(!File.Exists(path))throw new IOException("Не удалось создать ярлык.");
    }
    static bool Running(string path){
        foreach(string key in new[]{"VOID","VOID-PC","VOID-PC-0.5","VOID-PC-0.6","VOID-PC-0.7"})foreach(var p in Process.GetProcessesByName(key)){
            using(p){try{if(String.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase)||(key!="VOID"))return true;}catch{}}
        }
        return false;
    }
    [STAThread] public static int Main() {
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string menu=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
#if VERIFY
        local=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"check");
        desktop=Path.Combine(local,"Desktop");
        menu=Path.Combine(local,"StartMenu");
#endif
        try {
            string target=Path.Combine(local,"Programs","VOID");
            Directory.CreateDirectory(target);
            string app=Path.Combine(target,"VOID.exe");
#if !VERIFY
            while(Running(app)){
                if(MessageBox.Show("Закройте окно VOID, затем нажмите «Повторить». Дневник и прогресс сохранятся.","Обновление VOID 0.7",MessageBoxButtons.RetryCancel,MessageBoxIcon.Information)!=DialogResult.Retry)return 0;
            }
#endif
            InstallFile(Path.Combine(target,"VOID-07.ico"),"icon");
            InstallFile(Path.Combine(target,"VOID-0.7-PC.zip"),"project");
            InstallFile(app,"app","57B0EDAEB7E4FE3E5240ABA2E58059D2204B4AA51670838B670C2EC975924DA7","FD5C58F12798F5C4EDD02644C055E76FC14749ED3AB476C8238729CF461EA222","4C075C1F9138C9ADF61943E597CC7593216EEEA05D8E541C1A4573A2C3FC9B07","B62930928BEDC186C2FACE7C8A72526EC29D75C04B54A151A8DD226A3705561B","55A88817E5408FFA71597A477F19A3C32434E2871552F1574886469518860D2F","37D9464A96750A05DDC1D91A70FB97B51259AA72B9345718C6EF40D9DD6A6C7D");
            bool linked=false;
            try{Link(desktop,app);linked=true;}catch(Exception){}
            try{Link(menu,app);}catch(Exception){}
#if VERIFY
            if(!linked||!File.Exists(Path.Combine(menu,"VOID.lnk")))throw new IOException("Shortcut failed");
            File.WriteAllText(Path.Combine(local,"result.txt"),"OK");
#else
            if(!linked)MessageBox.Show("Приложение установлено. Ярлык на рабочем столе создать не удалось. Файл: "+app,"VOID");
            Process.Start(new ProcessStartInfo(app){WorkingDirectory=target,UseShellExecute=false});
#endif
            return 0;
        }catch(Exception e) {
#if VERIFY
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"setup-error.txt"),e.ToString());
#else
            MessageBox.Show("Ошибка установки VOID. "+e.Message,"VOID",MessageBoxButtons.OK,MessageBoxIcon.Error);
#endif
            return 1;
        }
    }
}