using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Reflection;

static class FontFiles{
    public static readonly string[][] Index=new JavaScriptSerializer().Deserialize<string[][]>(Program.Resource("fonts"));
    public static async Task<byte[]> Load(int i,bool online){
        if(i<0||i>=Index.Length)return null;
        if(i<2){
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("font"+i))
            using(var mem=new MemoryStream()){stream.CopyTo(mem);return mem.ToArray();}
        }
        string path=Path.Combine(Program.root,"font"+i+".bin");
        if(File.Exists(path))return File.ReadAllBytes(path);
        if(!online)return null;
        using(var client=new WebClient()){
            var bytes=await client.DownloadDataTaskAsync(new Uri(Index[i][1]));
            if(bytes.Length<1024||bytes.Length>10000000||!((bytes[0]==0&&bytes[1]==1)||(bytes[0]==79&&bytes[1]==84)))throw new IOException();
            string tmp=path+"."+Guid.NewGuid().ToString("N");
            File.WriteAllBytes(tmp,bytes);
            if(!File.Exists(path))File.Move(tmp,path);else File.Delete(tmp);
            return bytes;
        }
    }
}
partial class Classic{
    readonly PrivateFontCollection fonts=new PrivateFontCollection();
    System.Drawing.Font loaded;
    void SetupFonts(){
        var bar=ButtonFor("Аа",FontDialog,50);
        bar.Name="custom";bar.Location=new Point(820,22);Controls.Add(bar);profile.Width=793;
        var rows=db.Execute(new object[]{"widgets","classicType"})[0];
        int index=0;if(rows.Length>0)int.TryParse(rows[0]["style"].ToString(),out index);
        LoadFace(index,false);
    }
    async void LoadFace(int i,bool save){
        try{
            var data=await FontFiles.Load(i,save);
            if(data==null||IsDisposed)return;
            string file=Path.Combine(Program.root,"classic"+i+(i==5?".otf":".ttf"));
            if(!File.Exists(file))File.WriteAllBytes(file,data);
            var collection=new PrivateFontCollection();
            collection.AddFontFile(file);
            var family=collection.Families[0];
            fonts.AddFontFile(file);
            loaded=new Font(family,10,FontStyle.Regular);
            foreach(Control c in Controls)ApplyFont(c);
            if(save)db.Execute(new object[]{"putWidget","classicType","font",i.ToString(),""});
        }catch{if(save)MessageBox.Show("Шрифт не загрузился. Проверьте интернет или выберите другой.");}
    }
    void ApplyFont(Control c){
        if(loaded==null)return;
        var b=c as Button;var l=c as Label;
        if(b!=null)b.UseCompatibleTextRendering=true;
        if(l!=null)l.UseCompatibleTextRendering=true;
        if(l!=null||b!=null)c.Font=loaded;
        foreach(Control child in c.Controls)ApplyFont(child);
    }
    void FontDialog(){
        {var f=Dialog("Шрифты");
            var col=Column(f,10,10,448,390);
            col.Controls.Add(TextLine("↓ Первая загрузка требует интернета",420));
            for(int n=0;n<FontFiles.Index.Length;n++){
                int i=n;col.Controls.Add(ButtonFor(FontFiles.Index[i][0]+(i<2?"":" ↓"),()=>{f.Close();LoadFace(i,true);},394));
            }
            Present(f);
        }
    }
}