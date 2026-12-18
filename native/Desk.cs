using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Row=System.Collections.Generic.Dictionary<string,object>;

sealed partial class Desk:Form {
    readonly Storage db=new Storage();
    readonly Func<DateTime> clock;
    static readonly CultureInfo Ru=CultureInfo.GetCultureInfo("ru-RU");
    static string Day(DateTime d){return d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    static int Num(object v){return Convert.ToInt32(v);}
    static int Bit(DateTime d){return 1<<(((int)d.DayOfWeek+6)%7);}
    static string Pretty(int n){return n.ToString("N0",Ru);}
    readonly Timer timer=new Timer{Interval=1000};
    readonly Timer idleNote=new Timer{Interval=320};
    int lastMinute=-1;
    readonly TextBox note=new TextBox{Multiline=true,ScrollBars=ScrollBars.None,AcceptsReturn=true,BorderStyle=BorderStyle.None};
    readonly int[] ranges={7,30,90,365};
    readonly Dictionary<string,Row> daily=new Dictionary<string,Row>(),health=new Dictionary<string,Row>();
    readonly HashSet<string> journals=new HashSet<string>();
    readonly Dictionary<string,int> offset=new Dictionary<string,int>{{"habit",0},{"task",0}};
    DateTime today,chosen;
    Row[] items,skills;
    int total,period=30,metric,healthMetric=2;
    bool bars,expanded,loading,dirty,cinema,showHealth=true,showSteps=true,showSleep=true;
    string mood="",editDay="",saved="",lastId="";
    DateTime lastTap;
    FormWindowState oldState;
    Rectangle oldBounds;
    public Desk():this(()=>DateTime.Now){}
    internal Desk(Func<DateTime> localClock){
        clock=localClock;
        today=chosen=clock().Date;
        Text=Program.Resource("name").Trim()+"   /   Обзор";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        DoubleBuffered=true;SetStyle(ControlStyles.Opaque,true);ResizeRedraw=true;AutoScaleMode=AutoScaleMode.None;KeyPreview=true;
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.CenterScreen;
        Palette(-1);BackColor=Bg;ForeColor=Fg;
        var area=Screen.PrimaryScreen.WorkingArea;
        MinimumSize=new Size(820,560);
        float dpi=1;
        using(var screen=Graphics.FromHwnd(IntPtr.Zero))dpi=Math.Max(1,screen.DpiX/96f);
        ClientSize=new Size(Math.Min((int)(1440*dpi),area.Width-56),Math.Min((int)(916*dpi),area.Height-92));
        note.BackColor=Card;note.ForeColor=Fg;note.Name="journal";note.AccessibleName="Запись в дневнике";
        Controls.Add(note);
        int v=Num(db.Execute(new object[]{"version"})[0][0]["user_version"]);
        if(v>2)throw new InvalidOperationException("schema");
        var migrations=new List<object[]>();
        if(v<1)foreach(string k in new[]{"items","events","uniqueTask","notes","v1"})migrations.Add(new object[]{k});
        if(v<2)foreach(string k in new[]{"byDay","v2"})migrations.Add(new object[]{k});
        migrations.Add(new object[]{"widgetSchema"});migrations.Add(new object[]{"healthTable"});
        db.Execute(migrations.ToArray());InitStudio();
        note.TextChanged+=delegate{
            if(loading)return;
            bool first=!dirty;dirty=true;saved="Сохраняю…";
            idleNote.Stop();idleNote.Start();
            if(first)Repaint();
        };
        idleNote.Tick+=delegate{idleNote.Stop();if(dirty){SaveNote();Repaint();}};
        note.GotFocus+=delegate{Repaint();};note.LostFocus+=delegate{SaveNote();Repaint();};
        timer.Tick+=delegate{
            if(!Enabled||legacy!=null||WindowState==FormWindowState.Minimized)return;
            if(clock().Date!=today){
                if(!SaveNote())return;
                today=chosen=clock().Date;Reload(true);
            }else if(dirty&&!idleNote.Enabled){SaveNote();Repaint();}
            int minute=clock().Minute;
            if(lastMinute!=minute){lastMinute=minute;Repaint();}
            if(notice!=""&&DateTime.Now>=expires){notice="";Repaint();}
        };
        FormClosing+=(s,e)=>{if(!SaveNote())e.Cancel=true;};
        FormClosed+=delegate{idleNote.Dispose();timer.Dispose();db.Dispose();foreach(var font in fonts.Values)font.Dispose();ReleaseStudio();};
        Reload(true);timer.Start();
        Shown+=delegate{ActiveControl=null;};
#if DESK_TEST
        Shown+=delegate{BeginInvoke(new Action(SelfTest));};
#endif
    }

    bool SaveNote(){
        if(!dirty)return true;
        idleNote.Stop();
        try{
            db.Execute(new object[]{"note",editDay,note.Text,mood,clock().ToUniversalTime().ToString("o")});
            dirty=false;saved="Сохранено";journals.Add(editDay);return true;
        }catch{saved="Ошибка записи";return false;}
    }
    void ReadNote(){
        if(!SaveNote())return;
        var row=db.Execute(new object[]{"read",Day(chosen)})[0].FirstOrDefault();
        loading=true;
        try{
            editDay=Day(chosen);mood=row==null?"":(string)row["mood"];
            note.Text=row==null?"":(string)row["body"];saved=row==null?"Новая запись":"Сохранено";
        }finally{loading=false;}
    }
    void SetDay(DateTime d){
        if(!SaveNote()||d.Date>today||d.Date<today.AddDays(-364))return;
        chosen=d.Date;expanded=false;ReadNote();Repaint();
    }
    void Reload(bool diary=false){
        string start=Day(today.AddDays(-364)),end=Day(today.AddDays(1));
        var result=db.Execute(new object[]{"list",Day(today),Bit(today)},new object[]{"total"},
            new object[]{"deskDays",start,end},new object[]{"deskHealth",start,end},
            new object[]{"pages",start,end},new object[]{"skills"},new object[]{"deskPref"});
        items=result[0];total=Num(result[1][0]["total"]);skills=result[5];
        daily.Clear();health.Clear();journals.Clear();
        foreach(var row in result[2])daily[(string)row["day"]]=row;
        foreach(var row in result[3])health[(string)row["day"]]=row;
        foreach(var row in result[4])journals.Add((string)row["day"]);
        showHealth=showSteps=showSleep=true;
        if(result[6].Length>0){
            var pref=new JavaScriptSerializer().Deserialize<Row>((string)result[6][0]["style"]);
            showHealth=!pref.ContainsKey("enabled")||Convert.ToBoolean(pref["enabled"]);
            showSteps=!pref.ContainsKey("steps")||Convert.ToBoolean(pref["steps"]);
            showSleep=!pref.ContainsKey("minutes")||Convert.ToBoolean(pref["minutes"]);
        }
        showSteps&=showHealth;showSleep&=showHealth;
        if(!showSteps&&healthMetric==2)healthMetric=3;
        if(!showSleep&&healthMetric==3)healthMetric=2;
        if((metric==2&&!showSteps)||(metric==3&&!showSleep))metric=0;
        if(diary)ReadNote();
        Repaint();
    }
    int Value(DateTime d,string key,int missing=0){
        var map=key=="steps"||key=="minutes"?health:daily;
        Row row;
        return map.TryGetValue(Day(d),out row)&&row[key]!=null?Num(row[key]):missing;
    }
    Row[] ListFor(string kind){
        return items.Where(r=>(string)r["kind"]==kind&&(kind=="habit"||
            (r["done"]!=null?(string)r["done"]==Day(today):string.CompareOrdinal((string)r["plan"],Day(today))<=0))).ToArray();
    }
    void Toggle(Row item){
        if(today!=clock().Date){today=chosen=clock().Date;Reload(true);return;}
        var id=(string)item["id"];
        var instant=clock().ToUniversalTime();
        if(lastId==id&&(instant-lastTap).TotalMilliseconds<450)return;
        lastId=id;lastTap=instant;
        if(Num(item["full"])==1)db.Execute(new object[]{"undo",id,item["done"]});
        else db.Execute(new object[]{"mark",Day(today),instant.ToString("o"),"1",id,Bit(today)},
            new object[]{"upgrade",instant.ToString("o"),id,Day(today)});
        Reload();
    }
    void Create(string kind,string title,int xp,string skill){
        db.Execute(new object[]{"create",Guid.NewGuid().ToString("N"),kind,title.Trim(),Day(today),127,xp,skill.Trim(),0,""});
        offset[kind]=0;Reload();
    }
    Form Sheet(string title,int height){
        return new Form{Text=title,Font=F(15),ForeColor=Fg,BackColor=Card,ClientSize=new Size(462,height),
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,
            StartPosition=FormStartPosition.CenterParent,KeyPreview=true};
    }
    TextBox Input(Form form,string label,int top){
        form.Controls.Add(new Label{Text=label,Top=top,Left=18,Width=425,Height=23,ForeColor=Sub});
        var input=new TextBox{Left=18,Top=top+27,Width=425,Font=F(18),ForeColor=Fg,BackColor=Bg,MaxLength=160};
        form.Controls.Add(input);return input;
    }
    Button Act(Form f,string caption,int x,int top,Action action){
        var b=new Button{Text=caption,Top=top,Left=x,Width=142,Height=38,FlatStyle=FlatStyle.Flat,BackColor=Panel2,ForeColor=Fg};
        b.FlatAppearance.BorderColor=Rule;b.Click+=delegate{action();};f.Controls.Add(b);return b;
    }
    void Quick(string kind){
        {var f=Sheet(kind=="habit"?"Новая привычка · ежедневно":"Новая задача · сегодня",296);
            var title=Input(f,"Название",17);
            var skill=Input(f,"Навык (по желанию)",90);skill.MaxLength=50;
            var xp=new ComboBox{Left=18,Top=167,Width=425,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Bg,ForeColor=Fg};
            xp.Items.AddRange(new object[]{"Легко   /   10 XP","Обычно   /   20 XP","Сложно   /   40 XP"});
            xp.SelectedIndex=1;f.Controls.Add(xp);
            f.CancelButton=Act(f,"Отмена",151,236,()=>f.Close());
            f.AcceptButton=Act(f,"Добавить",301,236,()=>{
                if(title.Text.Trim().Length==0){title.Focus();return;}
                Create(kind,title.Text,new[]{10,20,40}[xp.SelectedIndex],skill.Text);f.Close();
            });
            Embed(f);
        }
    }
    void FindItem(){
        {var f=Sheet("Найти задачу или привычку на сегодня",398);
            var query=Input(f,"План на сегодня · поиск по названию или навыку",18);
            var list=new ListBox{Top=92,Left=18,Width=425,Height=230,BackColor=Bg,ForeColor=Fg,Font=F(16)};
            f.Controls.Add(list);
            Row[] shown=null;
            Action update=()=>{
                shown=ListFor("task").Concat(ListFor("habit")).Where(r=>(r["title"]+" "+r["skill"]).IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                list.Items.Clear();
                foreach(var r in shown)list.Items.Add((Num(r["full"])==1?"✓  ":"○  ")+r["title"]);
                if(shown.Length>0)list.SelectedIndex=0;
            };
            Action choose=()=>{if(list.SelectedIndex>=0){Toggle(shown[list.SelectedIndex]);update();}};
            list.DoubleClick+=delegate{choose();};query.TextChanged+=delegate{update();};
            Act(f,"Отметить / снять",18,338,choose);
            f.CancelButton=Act(f,"Закрыть",301,338,()=>f.Close());
            update();Embed(f);
        }
    }
    void EditHealth(){
        {var f=Sheet("Здоровье · "+chosen.ToString("dd.MM.yyyy"),268);
            int n=Value(chosen,"steps",-1),m=Value(chosen,"minutes",-1);
            var steps=Input(f,"Шаги",18);steps.Text=!showSteps||n<0?"":n.ToString();steps.Enabled=showSteps;
            var sleep=Input(f,"Длительность сна, ч:мм",90);
            sleep.Text=!showSleep||m<0?"":(m/60)+":"+(m%60).ToString("00");sleep.Enabled=showSleep;
            var warning=new Label{Text="",ForeColor=Warn,Left=18,Width=420,Height=34,Top=154};f.Controls.Add(warning);
            f.CancelButton=Act(f,"Отмена",151,206,()=>f.Close());
            f.AcceptButton=Act(f,"Сохранить",301,206,()=>{
                int count=-1,hours=0,min=0;
                string[] parts=sleep.Text.Split(':');
                if(steps.Text!=""&&(!int.TryParse(steps.Text,out count)||count<0||count>300000)){
                    warning.Text="Укажите целое число от 0 до 300 000";return;}
                if(sleep.Text!=""&&(parts.Length!=2||!int.TryParse(parts[0],out hours)||!int.TryParse(parts[1],out min)||
                   hours<0||hours>24||min<0||min>59||hours*60+min>1440||hours+min==0)){
                    warning.Text="Пример длительности сна   7:30";return;}
                var batch=new List<object[]>{new object[]{"dayInit",Day(chosen)}};
                if(showSteps&&count!=n)batch.Add(new object[]{"count",steps.Text,Day(chosen)});
                int changed=sleep.Text==""?-1:hours*60+min;
                if(showSleep&&m!=changed){
                    if(m>=0&&MessageBox.Show(f,"Заменить интервал сна и оценку за этот день новой длительностью?","Сон",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                    batch.Add(new object[]{"night","","",changed<0?"":changed.ToString(),"",Day(chosen)});
                }
                if(batch.Count>1)db.Execute(batch.ToArray());Reload();f.Close();
            });
            Embed(f);
        }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys key){
        if(key==Keys.F11){Full();return true;}
        if(key==Keys.Escape){
            if(previewWall)previewWall=false;
            else if(panel!=null)panel.Close();
            else if(legacy!=null)legacy.Close();
            else if(menu)menu=false;
            else if(studio)FinishEdit(false);
            else if(expanded)expanded=false;
            else if(cinema)Full();else ActiveControl=null;
            Repaint();return true;
        }
        if(panel!=null||legacy!=null)return base.ProcessCmdKey(ref msg,key);
        if(previewWall)return true;
        if(key==(Keys.Control|Keys.E)){if(studio)FinishEdit(true);else Edit();return true;}
        if(studio){
            if(key==(Keys.Control|Keys.Z)){Undo();return true;}
            if(key==(Keys.Control|Keys.Y)){Redo();return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        if(key==(Keys.Control|Keys.K)){FindItem();return true;}
        if((expanded||!note.Focused)&&key>=Keys.D1&&key<=Keys.D4){period=ranges[key-Keys.D1];Repaint();return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
}
