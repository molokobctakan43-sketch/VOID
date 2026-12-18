using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

static class Program {
    public static string root;
    const string office = @"Microsoft Office\root\Office16\ADDINS\Microsoft Power Query for Excel Integrated\bin";
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern IntPtr LoadLibrary(string file);
    public static string Resource(string key){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(key))
        using(var reader=new StreamReader(stream,Encoding.UTF8))return reader.ReadToEnd();
    }
    [STAThread] static int Main(){
        root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VOID");
#if TEST || CLASSIC_TEST || DESK_TEST
        root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"TestData");
#endif
        try {
            Directory.CreateDirectory(root);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
#if DESK_TEST
            using(var desk=new Desk())Application.Run(desk);return 0;
#elif CLASSIC_TEST
            RunClassic();return 0;
#else
#if !TEST
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--workspace")<0 &&
               Array.IndexOf(Environment.GetCommandLineArgs(),"--classic")<0){
                using(var desk=new Desk())Application.Run(desk);return 0;
            }
#endif
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--classic")>=0){RunClassic();return 0;}
            string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),office);
            if(!File.Exists(Path.Combine(folder,"WebView2Loader.dll"))){RunClassic();return 0;}
            AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
                string name=new AssemblyName(e.Name).Name;
                if(name=="Microsoft.Web.WebView2.Core" || name=="Microsoft.Web.WebView2.WinForms")
                    return Assembly.LoadFrom(Path.Combine(folder,name+".dll"));
                return null;
            };
            if(LoadLibrary(Path.Combine(folder,"WebView2Loader.dll"))==IntPtr.Zero){RunClassic();return 0;}
            try{Run();}catch(FileNotFoundException){fallback=true;}
            catch(FileLoadException){fallback=true;}
            catch(BadImageFormatException){fallback=true;}
            if(fallback)RunClassic();
            return 0;
#endif
        } catch(Exception e){
#if TEST || CLASSIC_TEST || DESK_TEST
            File.WriteAllText(Path.Combine(root,"failure.txt"),e.ToString());
#else
            MessageBox.Show("Не удалось открыть VOID. Проверьте WebView2, библиотеки Office и доступ к папке приложения. "+e.GetType().Name);
#endif
            return 1;
        }
    }
    public static Form WorkspaceForm(){
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),office);
        if(!ready&&File.Exists(Path.Combine(dir,"WebView2Loader.dll"))&&LoadLibrary(Path.Combine(dir,"WebView2Loader.dll"))!=IntPtr.Zero){
            AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
                var name=new AssemblyName(e.Name).Name;
                if(name=="Microsoft.Web.WebView2.Core"||name=="Microsoft.Web.WebView2.WinForms")
                    return Assembly.LoadFrom(Path.Combine(dir,name+".dll"));
                return null;
            };
            ready=true;
        }
        fallback=false;
        if(ready)try{return CreatePage();}catch(FileNotFoundException){}catch(FileLoadException){}catch(BadImageFormatException){}
        return new Classic();
    }
    static bool ready;
    static Form CreatePage(){return new Window();}
    public static bool fallback;
    static void RunClassic(){using(var form=new Classic())Application.Run(form);}
    static void Run(){
        using(var window=new Window()) Application.Run(window);
    }
}
class Storage:IDisposable {
    const string lib="winsqlite3.dll";
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)]string path,out IntPtr db);
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr db);
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_busy_timeout(IntPtr db,int ms);
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_prepare16_v2(IntPtr db,[MarshalAs(UnmanagedType.LPWStr)]string sql,int n,out IntPtr stmt,IntPtr tail);
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_bind_text16(IntPtr stmt,int index,[MarshalAs(UnmanagedType.LPWStr)]string value,int bytes,IntPtr free);
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr stmt);
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_column_count(IntPtr stmt);
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_name16(IntPtr stmt,int index);
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_column_type(IntPtr stmt,int index);
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern long sqlite3_column_int64(IntPtr stmt,int index);
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text16(IntPtr stmt,int index);
    [DllImport(lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr stmt);
    IntPtr db;
    readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
    readonly Dictionary<string,string> commands;
    public class Request {public int id{get;set;} public object[][] batch{get;set;}}
    public Storage(){
        commands=json.Deserialize<Dictionary<string,string>>(Program.Resource("sql"));
        commands.Add("deskDays","SELECT day, count(*) AS n, sum(xp) AS xp, sum(kind='task') AS tasks, sum(kind='habit') AS habits FROM events WHERE day>=? AND day<? GROUP BY day ORDER BY day");
        commands.Add("deskHealth","SELECT day,steps,minutes FROM wellbeing WHERE day>=? AND day<? ORDER BY day");
        commands.Add("deskPref","SELECT style FROM widget_layout WHERE screen='interface' AND id='health'");
        Check(sqlite3_open16(Path.Combine(Program.root,"void.db"),out db));
        Check(sqlite3_busy_timeout(db,4000));Run("PRAGMA foreign_keys=ON",null);
    }
    static void Check(int code){if(code!=0)throw new InvalidOperationException("SQLite "+code);}
    object Run(string sql,object[] args){
        IntPtr stmt;
        Check(sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero));
        try{
            if(args!=null)for(int n=1;n<args.Length;n++){
                string value=Convert.ToString(args[n]);
                Check(sqlite3_bind_text16(stmt,n,value,value.Length*2,new IntPtr(-1)));
            }
            var rows=new List<object>();
            int rc;
            while((rc=sqlite3_step(stmt))==100){
                var row=new Dictionary<string,object>();
                for(int i=0;i<sqlite3_column_count(stmt);i++){
                    int type=sqlite3_column_type(stmt,i);
                    row[Marshal.PtrToStringUni(sqlite3_column_name16(stmt,i))]=type==1?(object)sqlite3_column_int64(stmt,i):
                        type==5?null:Marshal.PtrToStringUni(sqlite3_column_text16(stmt,i));
                }
                rows.Add(row);
            }
            if(rc!=101)Check(rc);
            return rows;
        }finally{sqlite3_finalize(stmt);}
    }
    public Dictionary<string,object>[][] Execute(params object[][] batch){
        var response=json.Deserialize<Response>(Call(json.Serialize(new Request{batch=batch})));
        if(response.rows==null)throw new InvalidOperationException("SQLite transaction");
        return response.rows;
    }
    public class Response{public Dictionary<string,object>[][] rows{get;set;}}
    public string Call(string message){
        var request=json.Deserialize<Request>(message);
        var rows=new List<object>();
        try{
            Run("BEGIN IMMEDIATE",null);
            foreach(var cmd in request.batch)rows.Add(Run(commands[(string)cmd[0]],cmd));
            Run("COMMIT",null);
            return json.Serialize(new{id=request.id,rows=rows});
        } catch{
            try{Run("ROLLBACK",null);}catch{}
            return json.Serialize(new{id=request.id,error=true});
        }
    }
    public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
}
class Window:Form{
    readonly WebView2 view=new WebView2();
    readonly Storage store=new Storage();
    public Window(){
        Text=Program.Resource("name").Trim();Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Color.FromArgb(9,10,13);
        Size=new Size(1200,860);MinimumSize=new Size(360,460);
        StartPosition=FormStartPosition.CenterScreen;
        view.Dock=DockStyle.Fill;
        view.DefaultBackgroundColor=BackColor;
        Controls.Add(view);
        FormClosed+=(s,e)=>store.Dispose();
        Shown+=async(s,e)=>{
            try{
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Program.root,"View"));
                await view.EnsureCoreWebView2Async(env);
                var web=view.CoreWebView2;
                web.Settings.AreDevToolsEnabled=false;
                web.Settings.AreDefaultContextMenusEnabled=false;
                web.NavigationStarting+=(a,b)=>{if(b.Uri!="about:blank"&&!b.Uri.StartsWith("data:text/html"))b.Cancel=true;};
                web.NewWindowRequested+=(a,b)=>b.Handled=true;
                web.WebMessageReceived+=async(a,b)=>{
                    var data=b.TryGetWebMessageAsString();
                    if(data.StartsWith("font:")){
                        string[] parts=data.Split(':');int id;
                        if(parts.Length!=3||!int.TryParse(parts[1],out id))return;
                        string encoded="";
                        try{var raw=await FontFiles.Load(id,parts[2]=="1");if(raw!=null)encoded=Convert.ToBase64String(raw);}catch{}
                        if(!IsDisposed&&!view.IsDisposed)web.PostWebMessageAsString("face:"+id+":"+encoded);
                        return;
                    }
#if TEST
                    if(data.StartsWith("TEST:")){
                        File.WriteAllText(Path.Combine(Program.root,"result.txt"),data);
                        BeginInvoke(new Action(Close));return;
                    }
#endif
                    web.PostWebMessageAsString(store.Call(data));
                };
                web.NavigateToString(Program.Resource("html"));
            }catch(Exception ex){
Program.fallback=ex!=null;
                Close();
            }
        };
    }
}