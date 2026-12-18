using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;
using Row=System.Collections.Generic.Dictionary<string,object>;

// Standalone desktop view for PCs where Edge WebView2 is unavailable.
partial class Classic:Form{
    readonly Storage db=new Storage();
    Color bg=Color.FromArgb(9,10,13), panel=Color.FromArgb(19,20,25),
        ink=Color.FromArgb(236,236,241),accent=Color.FromArgb(188,183,229);
    readonly Label profile=new Label(), status=new Label();
    readonly FlowLayoutPanel list=new FlowLayoutPanel(),history=new FlowLayoutPanel();
    readonly DayGrid cal=new DayGrid();
    sealed class DayGrid:Panel{
        public DateTime SelectionStart{get;private set;}
        public DateTime[] BoldedDates=new DateTime[0], Pages=new DateTime[0];
        public event EventHandler DateChanged;
        public DayGrid(){
            SelectionStart=DateTime.Today;Size=new Size(256,222);DoubleBuffered=true;
            BackColor=Color.FromArgb(19,20,25);
            AccessibleName="Календарь";
        }
        public void SetDate(DateTime day){
            SelectionStart=day.Date;
            if(DateChanged!=null)DateChanged(this,EventArgs.Empty);
            Invalidate();
        }
        DateTime First{get{return new DateTime(SelectionStart.Year,SelectionStart.Month,1);}}
        int Offset{get{return ((int)First.DayOfWeek+6)%7;}}
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            int py=e.Y*222/Height;
            if(py<33){
                if(e.X<45)SetDate(First.AddMonths(-1));
                else if(e.X>Width-45)SetDate(First.AddMonths(1));
                else SetDate(DateTime.Today);
            }else if(py>=57){
                int d=(py-57)/27*7+e.X/36-Offset+1;
                if(e.X<252&&d>0&&d<=DateTime.DaysInMonth(First.Year,First.Month))SetDate(First.AddDays(d-1));
            }
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var g=e.Graphics;g.ScaleTransform(1f,Height/222f);
            using(var textBrush=new SolidBrush(ForeColor))
            using(var accent=new SolidBrush(((Classic)Parent).accent))
            using(var font=new Font("Consolas",10))
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                g.DrawString("‹",Font,accent,11,5);
                g.DrawString("›",Font,accent,229,5);
                g.DrawString(First.ToString("MMMM yyyy",CultureInfo.GetCultureInfo("ru-RU")),Font,accent,new Rectangle(30,0,192,32),format);
                string[] labels={"Пн","Вт","Ср","Чт","Пт","Сб","Вс"};
                for(int i=0;i<7;i++)g.DrawString(labels[i],font,Brushes.Silver,new Rectangle(i*36,32,36,24),format);
                for(DateTime d=First;d.Month==First.Month;d=d.AddDays(1)){
                    int pos=Offset+d.Day-1,x=pos%7*36,y=57+pos/7*27;
                    bool active=d==SelectionStart;
                    Brush color=active?Brushes.Black:accent;
                    if(active)g.FillRectangle(accent,x+2,y,32,26);
                    else if(d==DateTime.Today)g.DrawRectangle(Pens.Gray,x+2,y,32,25);
                    g.DrawString(d.Day.ToString(),font,active?Brushes.Black:textBrush,new Rectangle(x,y,36,21),format);
                    if(BoldedDates.Contains(d))g.FillEllipse(color,x+11,y+20,5,5);
                    if(Pages.Contains(d))g.FillRectangle(color,x+20,y+20,6,4);
                }
            }
        }
    }
    readonly TextBox diary=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.FixedSingle};
    readonly ComboBox mood=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
    readonly Timer timer=new Timer{Interval=4000};
    DateTime now=DateTime.Today;
    bool loading;
    string selected;
    static string Key(DateTime d){return d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    static int Mask(DateTime d){return 1<<(((int)d.DayOfWeek+6)%7);}
    static string Utc(){return DateTime.UtcNow.ToString("o");}
    Button ButtonFor(string title,Action action,int width=155){
        var button=new Button{Text=title,Width=width,Height=40,FlatStyle=FlatStyle.Flat,
            BackColor=panel,ForeColor=accent,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
        button.FlatAppearance.BorderColor=Color.FromArgb(52,54,64);
        button.Click+=(s,e)=>action();return button;
    }
    Label TextLine(string text,int w){
        return new Label{Text=text,Width=w,Height=36,ForeColor=ink,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    }
    FlowLayoutPanel Column(Control parent,int x,int y,int w,int h){
        var col=new FlowLayoutPanel{Left=x,Top=y,Width=w,Height=h,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,BackColor=panel};
        parent.Controls.Add(col);return col;
    }
    void Setup(Control c,int x,int y,int w,int h){
        c.SetBounds(x,y,w,h);c.BackColor=panel;c.ForeColor=ink;Controls.Add(c);
    }
    public Classic(){
        Text=Program.Resource("name").Trim()+"   /   Сегодня";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",11);BackColor=bg;ForeColor=ink;ClientSize=new Size(1040,696);
        MinimumSize=new Size(960,650);AutoScroll=true;
        profile.Font=new Font("Consolas",16,FontStyle.Bold);profile.TextAlign=ContentAlignment.MiddleLeft;
        Setup(profile,18,15,1004,54);profile.ForeColor=accent;
        var toolbar=new FlowLayoutPanel();
        Setup(toolbar,18,81,504,48);
        toolbar.Controls.Add(ButtonFor("＋ Привычка",()=>Editor("habit")));
        toolbar.Controls.Add(ButtonFor("＋ Задача",()=>Editor("task")));
        toolbar.Controls.Add(ButtonFor("Архив",Archive));
        Setup(list,18,139,504,540);list.AutoScroll=true;
        cal.Location=new Point(537,82);Controls.Add(cal);
        Setup(history,803,81,219,223);history.AutoScroll=true;
        Setup(TextLine("Дневник",160),537,317,160,36);
        Setup(mood,710,317,192,36);mood.Items.AddRange(new object[]{"Настроение","Отлично","Хорошо","Спокойно","Тревожно","Тяжело"});
        Setup(ButtonFor("Поиск",Search),909,317,113,36);
        Setup(diary,537,365,485,256);diary.AcceptsReturn=true;
        Setup(status,537,638,310,40);
        Setup(ButtonFor("Удалить запись",Remove),857,638,165,40);
        int v=Convert.ToInt32(db.Execute(new object[]{"version"})[0][0]["user_version"]);
        if(v>2)throw new InvalidOperationException("schema");
        if(v<1)db.Execute(new object[]{"items"},new object[]{"events"},new object[]{"uniqueTask"},new object[]{"notes"},new object[]{"v1"});
        if(v<2)db.Execute(new object[]{"byDay"},new object[]{"v2"});
        cal.DateChanged+=(s,e)=>ReloadDay();
        diary.TextChanged+=(s,e)=>SaveNote();mood.SelectedIndexChanged+=(s,e)=>SaveNote();
        timer.Tick+=(s,e)=>{
            if(now!=DateTime.Today){
                bool follow=cal.SelectionStart==now;now=DateTime.Today;
                if(follow)cal.SetDate(now);ReloadDay();
            }
        };
        FormClosed+=(s,e)=>{timer.Dispose();db.Dispose();};
        PrepareWidgets();ReloadDay();SetupFonts();timer.Start();
#if CLASSIC_TEST || TEST
        Shown+=(s,e)=>BeginInvoke(new Action(SelfTest));
#endif
    }
    void SaveNote(){
        if(loading)return;
        try{
            db.Execute(new object[]{"note",selected,diary.Text,mood.SelectedIndex>0?mood.Text:"",Utc()});
            status.Text=selected+"  ·  Сохранено";
            if(!cal.Pages.Contains(cal.SelectionStart)){
                cal.Pages=cal.Pages.Concat(new[]{cal.SelectionStart}).ToArray();cal.Invalidate();
            }
        }catch{status.Text="Ошибка записи на диск";}
    }
    void ReloadDay(){
        loading=true;
        selected=Key(cal.SelectionStart);
        var row=db.Execute(new object[]{"read",selected})[0].FirstOrDefault();
        diary.Text=row==null?"":(string)row["body"];
        mood.SelectedIndex=row==null?0:Math.Max(0,mood.Items.IndexOf(row["mood"]));
        status.Text=selected+(row==null?"  ·  Новая запись":"  ·  Сохранено");
        loading=false;DrawDay();
    }
    void Remove(){
        if(MessageBox.Show("Удалить запись за "+selected+"?","Дневник",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        db.Execute(new object[]{"remove",selected});ReloadDay();
    }
    static void Clear(Control parent){
        while(parent.Controls.Count>0)parent.Controls[0].Dispose();
    }
    void DrawDay(){
        var from=new DateTime(cal.SelectionStart.Year,cal.SelectionStart.Month,1);
        var result=db.Execute(new object[]{"list",Key(now),Mask(now)},new object[]{"total"},
            new object[]{"month",Key(from),Key(from.AddMonths(1))},new object[]{"history",selected},new object[]{"pages",Key(from),Key(from.AddMonths(1))});
        var total=Convert.ToInt32(result[1][0]["total"]);
        int level=1,xp=total,limit=100;
        while(xp>=limit){level++;xp-=limit;limit+=50;}
        profile.Text=String.Format("  {0} / Сегодня  {1:dd.MM.yyyy}    Уровень {2}  ·  {3} XP  /  ещё {4}",Program.Resource("name").Trim(),now,level,total,limit-xp);
        list.SuspendLayout();Clear(habits);Clear(tasks);
        foreach(string kind in new[]{"habit","task"}){
            var group=kind=="habit"?habits:tasks;
            var rows=result[0].Where(r=>(string)r["kind"]==kind).ToList();
            group.Controls.Add(TextLine((kind=="habit"?"  ПРИВЫЧКИ":"  ЗАДАЧИ")+"    "+rows.Count(r=>r["done"]!=null)+" / "+rows.Count,469));
            if(!rows.Any())group.Controls.Add(TextLine("  Нажмите «＋», чтобы добавить первое дело",464));
            foreach(var row in rows){
                bool done=row["done"]!=null;
                var container=new FlowLayoutPanel{Width=471,Height=48};
                var mark=ButtonFor(done?"✓":"○",()=>Toggle(row),48);
                mark.Name=kind;
                container.Controls.Add(mark);
                string meta=kind=="task"&&Key(now)!=(string)row["plan"]?" · "+row["plan"]:"";
                container.Controls.Add(ButtonFor((Convert.ToInt32(row["priority"])>0?"↑ ":"")+row["title"]+meta+"   +"+(row["earned"]??row["xp"])+" XP",()=>Editor(kind,row),393));
                group.Controls.Add(container);
            }
        }
        list.ResumeLayout();ApplyFont(list);
        cal.BoldedDates=result[2].Select(r=>DateTime.ParseExact((string)r["day"],"yyyy-MM-dd",CultureInfo.InvariantCulture)).ToArray();
        cal.Pages=result[4].Select(r=>DateTime.ParseExact((string)r["day"],"yyyy-MM-dd",CultureInfo.InvariantCulture)).ToArray();cal.Invalidate();
        Clear(history);history.Controls.Add(TextLine("  "+selected+"   /   "+result[3].Sum(r=>Convert.ToInt32(r["xp"]))+" XP",192));
        foreach(var e in result[3])history.Controls.Add(ButtonFor("↶  "+e["title"]+"   +"+e["xp"]+" XP",()=>Undo(e["item"],e["day"]),189));
    }
    void Undo(object id,object day){db.Execute(new object[]{"undo",id,day});DrawDay();}
    DateTime lastTap=DateTime.MinValue;
    string lastId;
    void Toggle(Row row){
        if(lastId==(string)row["id"]&&(DateTime.UtcNow-lastTap).TotalMilliseconds<420)return;
        lastTap=DateTime.UtcNow;lastId=(string)row["id"];
        if(row["done"]!=null){Undo(row["id"],row["done"]);return;}
        string day=Key(DateTime.Today),utc=Utc();
        db.Execute(new object[]{"mark",day,utc,"1",row["id"],Mask(DateTime.Today)},new object[]{"upgrade",utc,row["id"],day});
        DrawDay();
    }
    void Present(Form f){
        Desk owner=Parent as Desk;
        if(owner!=null)owner.Embed(f);
        else using(f)f.ShowDialog(this);
    }
    Form Dialog(string title){
        return new Form{Text=title,Font=Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(470,410),BackColor=bg,ForeColor=ink};
    }
    void Editor(string kind,Row row=null){
        {var f=Dialog(kind=="task"?"Задача":"Привычка");
            f.ClientSize=new Size(470,520);
            var col=Column(f,10,10,450,500);
            col.Controls.Add(TextLine("Название",415));
            var title=new TextBox{Text=row==null?"":(string)row["title"],Width=410,MaxLength=160};
            col.Controls.Add(title);
            var xp=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=410};
            xp.Items.AddRange(new object[]{"10 XP","20 XP","40 XP"});
            xp.SelectedItem=row==null?"20 XP":row["xp"]+" XP";col.Controls.Add(xp);
            var day=new DateTimePicker{Value=row==null?now:DateTime.ParseExact((string)row["plan"],"yyyy-MM-dd",CultureInfo.InvariantCulture),Width=410};
            if(kind=="task"){day.Enabled=row==null||row["done"]==null;col.Controls.Add(day);}
            var days=new CheckedListBox{Height=136,Width=410,CheckOnClick=true,MultiColumn=true,ColumnWidth=190};
            int mask=row==null?127:Convert.ToInt32(row["days"]);
            string[] week={"Понедельник","Вторник","Среда","Четверг","Пятница","Суббота","Воскресенье"};
            for(int d=0;d<7;d++)days.Items.Add(week[d],(mask&(1<<d))!=0);
            if(kind=="habit")col.Controls.Add(days);
            var skill=new TextBox{Width=408,Text=row==null?"":(string)row["skill"],MaxLength=50};
            col.Controls.Add(TextLine("Навык (необязательно)",405));col.Controls.Add(skill);
            var priority=new CheckBox{Text="Высокий приоритет",Width=340,Height=34,Checked=row!=null&&Convert.ToInt32(row["priority"])>0};
            var steps=new TextBox{Width=408,Multiline=true,Height=68,ScrollBars=ScrollBars.Vertical,Text=row==null?"":((string)row["steps"]).Replace("\r","").Replace("\n","\r\n")};
            if(kind=="task"){
                col.Controls.Add(priority);
                col.Controls.Add(TextLine("Подзадачи, по одной на строке",410));col.Controls.Add(steps);
                f.ClientSize=new Size(470,575);col.Height=555;
            }
            var ok=ButtonFor("Сохранить",()=>{
                int bits=days.CheckedIndices.Cast<int>().Sum(i=>1<<i);
                if(title.Text.Trim()==""||bits==0){MessageBox.Show("Проверьте название и дни недели");return;}
                int award=new[]{10,20,40}[xp.SelectedIndex];
                if(row==null)Create(kind,title.Text.Trim(),day.Value,bits,award,skill.Text.Trim(),priority.Checked,steps.Text.Replace("\r","").Trim());
                else db.Execute(new object[]{"edit",title.Text.Trim(),Key(day.Value),bits,award,skill.Text.Trim(),priority.Checked?1:0,steps.Text.Replace("\r","").Trim(),row["id"]});
                f.Close();DrawDay();
            });
            col.Controls.Add(ok);f.AcceptButton=ok;
            if(row!=null)col.Controls.Add(ButtonFor("В архив",()=>{db.Execute(new object[]{"archive",1,row["id"]});f.Close();DrawDay();}));
            Present(f);
        }
    }
    void Create(string kind,string title,DateTime date,int mask,int xp,string skill,bool priority,string steps){
        db.Execute(new object[]{"create",Guid.NewGuid().ToString("N"),kind,title,Key(date),mask,xp,skill,priority?1:0,steps});
    }
    void Archive(){
        {var f=Dialog("Архив");
            var col=Column(f,10,10,450,390);
            foreach(var row in db.Execute(new object[]{"archived"})[0])
                col.Controls.Add(ButtonFor("Вернуть  ·  "+row["title"],()=>{db.Execute(new object[]{"archive",0,row["id"]});f.Close();DrawDay();},405));
            if(col.Controls.Count==0)col.Controls.Add(TextLine("Архив пуст",400));Present(f);
        }
    }
    void Search(){
        {var f=Dialog("Поиск в дневнике");
            var q=new TextBox{Left=10,Top=12,Width=440};f.Controls.Add(q);
            var col=Column(f,10,56,450,340);
            var rows=db.Execute(new object[]{"allNotes"})[0];
            Action draw=()=>{Clear(col);foreach(var r in rows){
                string line=r["day"]+"  ·  "+r["body"];
                if(line.IndexOf(q.Text,StringComparison.CurrentCultureIgnoreCase)>=0)
                    col.Controls.Add(ButtonFor(line,()=>{cal.SetDate(DateTime.ParseExact((string)r["day"],"yyyy-MM-dd",CultureInfo.InvariantCulture));f.Close();},408));
            }};
            q.TextChanged+=(s,e)=>draw();draw();Present(f);
        }
    }
#if CLASSIC_TEST || TEST
    void FillTask(string kind){
        BeginInvoke(new Action(()=>{
            Form modal=Application.OpenForms.Cast<Form>().First(w=>w!=this);
            var fields=modal.Controls.OfType<FlowLayoutPanel>().First();
            fields.Controls.OfType<TextBox>().First().Text=kind=="task"?"Тест задачи":"Тест привычки";
            modal.AcceptButton.PerformClick();
        }));
        var bar=Controls.OfType<FlowLayoutPanel>().First(w=>w.Top==81 && w.Left==18);
        bar.Controls.OfType<Button>().First(b=>b.Text.Contains(kind=="task"?"Задача":"Привычка")).PerformClick();
    }
    void SelfTest(){
        try{
            int n=diary.Text.Length==0?1:2;
            if(n==1){
                FillTask("task");FillTask("habit");
                BeginInvoke(new Action(()=>{
                    Form editor=Application.OpenForms.Cast<Form>().First(w=>w!=this);
                    var layout=editor.Controls.OfType<FlowLayoutPanel>().First();
                    layout.Controls.OfType<FlowLayoutPanel>().First().Controls.OfType<TrackBar>().First().Value=194;
                    layout.Controls.OfType<FlowLayoutPanel>().Last().Controls.OfType<Button>().Last().PerformClick();
                }));
                ((Button)Controls.Find("custom",true)[0]).PerformClick();
                foreach(var kind in new[]{"task","habit"})((Button)list.Controls.Find(kind,true)[0]).PerformClick();
                diary.Text="Проверка 🪐";cal.SetDate(now.AddMonths(-1));if(diary.Text!="")throw new Exception("day");cal.SetDate(now);
            }
            if(habits.Height!=194||tasks.Height!=282)throw new Exception("custom size");
            if(diary.Text!="Проверка 🪐"||!profile.Text.Contains(" 40 XP")||!cal.BoldedDates.Contains(now))throw new Exception("state");
            if(n==2){
                foreach(var kind in new[]{"task","habit"})((Button)list.Controls.Find(kind,true)[0]).PerformClick();
                if(!profile.Text.Contains(" 0 XP")||cal.BoldedDates.Length!=0||!cal.Pages.Contains(now)||diary.Text.Length==0)throw new Exception("undo");
            }
            File.WriteAllText(Path.Combine(Program.root,"view.txt"),"WinForms");
            using(var screenshot=new Bitmap(Width,Height)){
                DrawToBitmap(screenshot,new Rectangle(0,0,Width,Height));
                screenshot.Save(Path.Combine(Program.root,"screen"+n+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            File.WriteAllText(Path.Combine(Program.root,"result.txt"),"TEST:PASS"+n);
        }catch(Exception e){File.WriteAllText(Path.Combine(Program.root,"failure.txt"),e.ToString());}
        Close();
    }
#endif
}