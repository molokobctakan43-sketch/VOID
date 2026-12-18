using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Classic {
    readonly FlowLayoutPanel habits=new FlowLayoutPanel{AutoScroll=true};
    readonly FlowLayoutPanel tasks=new FlowLayoutPanel{AutoScroll=true};
    readonly PictureBox portrait=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom};
    readonly Dictionary<string,string> prefs=new Dictionary<string,string>();
    readonly Dictionary<string,string> defaults=new Dictionary<string,string>{
        {"habits","218"},{"tasks","282"},{"calendar","222"},{"diary","256"},{"portrait","180"},
        {"background","#090a0d"},{"card","#131419"},{"text","#ececf1"},{"accent","#bcb7e5"}};
    string photo="";
    int ReadSize(string key){return int.Parse(prefs[key]);}
    void PrepareWidgets(){
        db.Execute(new object[]{"widgetSchema"});
        foreach(var kv in defaults)prefs[kv.Key]=kv.Value;
        foreach(var row in db.Execute(new object[]{"widgets","classic"})[0]){
            var key=(string)row["id"];
            if(defaults.ContainsKey(key))prefs[key]=(string)row["style"];
            if(key=="portrait")photo=(string)row["photo"];
        }
        profile.Width=846;
        var edit=ButtonFor("  ◈  Виджеты",WidgetDialog,146);
        edit.Location=new Point(876,22);edit.Name="custom";Controls.Add(edit);
        list.FlowDirection=FlowDirection.TopDown;list.WrapContents=false;
        list.Controls.AddRange(new Control[]{habits,tasks,portrait});
        DoubleBuffered=true;
        ApplyWidgets();
    }

    void ApplyWidgets(){
        AutoScrollPosition=Point.Empty;
        bg=ColorTranslator.FromHtml(prefs["background"]);panel=ColorTranslator.FromHtml(prefs["card"]);
        ink=ColorTranslator.FromHtml(prefs["text"]);accent=ColorTranslator.FromHtml(prefs["accent"]);
        BackColor=bg;
        foreach(Control c in Controls){
            c.BackColor=panel;c.ForeColor=c is Button||c==profile?accent:ink;
            if(c is FlowLayoutPanel)foreach(Button b in c.Controls.OfType<Button>()){
                b.BackColor=panel;b.ForeColor=accent;
            }
        }
        list.BackColor=bg;
        habits.BackColor=tasks.BackColor=portrait.BackColor=panel;
        habits.Size=new Size(498,ReadSize("habits"));tasks.Size=new Size(498,ReadSize("tasks"));
        portrait.Size=new Size(498,ReadSize("portrait"));
        portrait.Visible=photo.Length>0;
        var previous=portrait.Image;
        if(photo.Length>0){
            using(var stream=new MemoryStream(Convert.FromBase64String(photo)))
            using(var img=Image.FromStream(stream))portrait.Image=new Bitmap(img);
        }else portrait.Image=null;
        if(previous!=null)previous.Dispose();
        list.Height=habits.Height+tasks.Height+14+(photo.Length>0?portrait.Height+6:0);
        list.AutoScroll=false;
        int h=ReadSize("calendar");
        history.Height=h;cal.Height=h;
        int y=95+h;
        foreach(Control c in Controls){
            if(c.Left<530||c==cal||c==history||c.Name=="custom")continue;
            if(c==diary){diary.Top=y+48;diary.Height=ReadSize("diary");}
            else if(c==status||c.Text=="Удалить запись")c.Top=y+65+ReadSize("diary");
            else c.Top=y;
        }
        cal.Invalidate();
    }
    void WidgetDialog(){
        {var f=Dialog("Виджеты • оформление");
            f.ClientSize=new Size(484,590);
            var col=Column(f,12,12,460,568);
            var draft=new Dictionary<string,string>(prefs);
            string chosen=photo;
            foreach(var kv in new Dictionary<string,string>{{"habits","Привычки"},{"tasks","Задачи"},{"calendar","Календарь"},{"diary","Дневник"},{"portrait","Моё фото"}}){
                string key=kv.Key;
                var row=new FlowLayoutPanel{Width=435,Height=48};
                var slider=new TrackBar{Maximum=720,Minimum=key=="calendar"?222:120,Value=ReadSize(key),Width=266,TickStyle=TickStyle.None,SmallChange=10,LargeChange=40};
                var label=TextLine(kv.Value+" · "+slider.Value,152);
                slider.ValueChanged+=(s,e)=>{draft[key]=slider.Value.ToString();label.Text=kv.Value+" · "+slider.Value;};
                row.Controls.Add(label);row.Controls.Add(slider);col.Controls.Add(row);
            }
            var colors=new FlowLayoutPanel{Width=435,Height=94};
            foreach(var kv in new Dictionary<string,string>{{"background","Фон"},{"card","Панель"},{"text","Текст"},{"accent","Акцент"}}){
                string key=kv.Key;
                var b=ButtonFor(kv.Value,()=>{},204);
                Action draw=()=>{b.BackColor=ColorTranslator.FromHtml(draft[key]);b.ForeColor=b.BackColor.GetBrightness()>.55?Color.Black:Color.White;};
                draw();b.Click+=(s,e)=>{
                    using(var picker=new ColorDialog{Color=b.BackColor,FullOpen=true}){
                        if(picker.ShowDialog(f)!=DialogResult.OK)return;
                        draft[key]=ColorTranslator.ToHtml(picker.Color);draw();
                    }
                };
                colors.Controls.Add(b);
            }
            col.Controls.Add(colors);
            var line=TextLine(chosen.Length==0?"Без фотографии":"Фото добавлено",415);
            var files=new FlowLayoutPanel{Width=434,Height=48};
            files.Controls.Add(ButtonFor("Выбрать фото",()=>{
                using(var picker=new OpenFileDialog{Filter="Изображение|*.png;*.jpg;*.jpeg;*.bmp;*.gif"}){
                    if(picker.ShowDialog(f)!=DialogResult.OK)return;
                    try{
                        using(var img=Image.FromFile(picker.FileName)){
                            double ratio=Math.Min(1,1280.0/Math.Max(img.Width,img.Height));
                            using(var bitmap=new Bitmap(img,Math.Max(1,(int)(img.Width*ratio)),Math.Max(1,(int)(img.Height*ratio))))
                            using(var output=new MemoryStream()){
                                bitmap.Save(output,System.Drawing.Imaging.ImageFormat.Jpeg);
                                chosen=Convert.ToBase64String(output.ToArray());
                            }
                        }
                        line.Text="Фото добавлено";
                    }catch{line.Text="Не удалось прочитать изображение";}
                }
            },204));
            files.Controls.Add(ButtonFor("Убрать фото",()=>{chosen="";line.Text="Без фотографии";},204));
            col.Controls.Add(files);col.Controls.Add(line);
            Action save=()=>{
                db.Execute(draft.Select(kv=>new object[]{"putWidget","classic",kv.Key,kv.Value,kv.Key=="portrait"?chosen:""}).ToArray());
                foreach(var kv in draft)prefs[kv.Key]=kv.Value;
                photo=chosen;ApplyWidgets();DrawDay();f.Close();
            };
            var footer=new FlowLayoutPanel{Width=434,Height=48};
            footer.Controls.Add(ButtonFor("Сбросить размеры",()=>{foreach(var kv in defaults)if(char.IsDigit(kv.Value[0]))draft[kv.Key]=kv.Value;save();},204));
            footer.Controls.Add(ButtonFor("Сохранить",save,204));col.Controls.Add(footer);
            Present(f);
        }
    }
}