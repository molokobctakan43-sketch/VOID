using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Row=System.Collections.Generic.Dictionary<string,object>;

sealed partial class Desk {
    static Color Hex(string value){return ColorTranslator.FromHtml("#"+value);}
    Color Bg,Card,Rule,Grid,Panel2,Fg,Sub,Dim,Mint,White,Slate;
    readonly Color Warn=Hex("f09582");
    readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
    readonly List<Tuple<RectangleF,Action>> targets=new List<Tuple<RectangleF,Action>>();
    PointF mouse=new PointF(-1,-1);
    Graphics g;
    float scale;
    string hint="";
    Font F(float size,bool mono=false,bool bold=false){
        size=(float)Math.Round(size,1);
        var key=size+"-"+mono+"-"+bold+"-"+face;
        if(!fonts.ContainsKey(key)){
            FontFamily custom;
            if(face>=0&&faces.TryGetValue(face,out custom))fonts[key]=new Font(custom,size,FontStyle.Regular,GraphicsUnit.Pixel);
            else fonts[key]=new Font(mono?"Consolas":"Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        }
        return fonts[key];
    }
    void Txt(string s,float x,float y,float sz,Color col,int align=0,bool mono=false,bool bold=false,float width=0,[System.Runtime.CompilerServices.CallerLineNumber]int site=0){
        if(paintingTile){
            sz*=textScale;
            int index;textIndex.TryGetValue(site,out index);textIndex[site]=index+1;
            string id=site+"."+index;
            string code;
            if(skin.ink.TryGetValue(id,out code))col=Hex(code);
            if(studio&&s.Length>0){
                float len=g.MeasureString(s,F(sz,mono,bold)).Width;if(width>0)len=Math.Min(width,len);
                var rect=new RectangleF(tx+zoom*(x-len*align/2),ty+zoom*(y-sz*.6f),len*zoom,sz*1.2f*zoom);
                captions.Add(Tuple.Create(rect,drawingId,id));
                if(drawingId==sel&&id==labelId)Line(x-len*align/2,y+sz*.62f,x-len*align/2+len,y+sz*.62f,Mint);
            }
        }
        // The UI layer is in physical pixels. Hint at the actual font size, never resize a text bitmap.
        float k=scale*zoom;
        float xx=(float)Math.Round(scale*tx+x*k), yy=(float)Math.Round(scale*ty+y*k);
        float px=Math.Max(8,(float)Math.Round(sz*k));
        float span=width>0?(float)Math.Round(width*k):4000;
        var state=g.Save();
        g.ResetTransform();
        using(var brush=new SolidBrush(col))
        using(var format=new StringFormat(StringFormat.GenericTypographic)){
            format.Alignment=(StringAlignment)align;format.LineAlignment=StringAlignment.Center;
            format.FormatFlags|=StringFormatFlags.NoWrap;format.Trimming=StringTrimming.EllipsisCharacter;
            g.DrawString(s,F(px,mono,bold),brush,new RectangleF(xx-span*align/2,yy-px,span,px*2),format);
        }
        g.Restore(state);
    }
    void Line(float x,float y,float a,float b,Color c,float n=1){
        using(var p=new Pen(c,n))g.DrawLine(p,x,y,a,b);
    }
    void Box(float x,float y,float w,float h,Color fill,Color edge,int rad=0){
        if(w<=0||h<=0)return;
        using(var path=new GraphicsPath()){
            float d=Math.Min(rad*2,Math.Min(w,h));
            if(d<1)path.AddRectangle(new RectangleF(x,y,w,h));
            else{
                path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
                path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);path.CloseFigure();
            }
            if(fill.A>0)using(var b=new SolidBrush(fill))g.FillPath(b,path);
            if(edge.A>0)using(var p=new Pen(edge))g.DrawPath(p,path);
        }
    }
    void Dot(float x,float y,float radius,Color color){
        using(var b=new SolidBrush(color))g.FillEllipse(b,x-radius,y-radius,radius*2,radius*2);
    }
    bool Hit(float x,float y,float w,float h,Action fn){
        var rect=new RectangleF(x,y,w,h);
        if(!paintingTile||!studio)targets.Add(Tuple.Create(new RectangleF(x*zoom+tx,y*zoom+ty,w*zoom,h*zoom),fn));return rect.Contains(mouse)&&(!paintingTile||!studio);
    }
    void Chip(string label,float x,float y,float width,Action fn,bool selected=false){
        bool over=Hit(x,y,width,31,fn);
        if(selected||over)Box(x,y,width,31,Panel2,selected?Hex("454b50"):Rule,5);
        Txt(label,x+width/2,y+15,14,over||selected?Fg:Sub,1,false,selected,site:79);
    }
    void Frame(Rectangle b,string title,string side=""){
        Surface(b);
        Txt(title,b.X+17,b.Y+23,16,Fg,0,false,true,site:83);
        if(side!="")Txt(side,b.Right-16,b.Y+23,13,Sub,2,true,site:84);
    }
    RectangleF chartArea;
    float chartStart,chartStep;
    int ChartSample(float x){return chartStep<=0?0:Bound((int)Math.Round((x-chartStart)/chartStep),0,period-1);}
    void DrawHint(int w){
        if(hint!=""){
            int len=(int)g.MeasureString(hint,F(14,true)).Width+19;
            float x=Math.Max(12,Math.Min(mouse.X+9,w-len-9)),y=Math.Max(3,mouse.Y-39);
            Box(x,y,len,31,Panel2,Slate,4);Txt(hint,x+9,y+15,14,Fg,0,true);
        }
    }
    string MetricName(int k){return new[]{"Опыт","Дела","Шаги","Сон"}[k];}
    string Unit(int k,int n){
        if(n<0)return "нет данных";
        return k==3?(n/60)+" ч "+(n%60).ToString("00")+" мин":Pretty(n)+(k==0?" XP":k==2?" шаг.":"");
    }
    int Sample(int k,DateTime d){return Value(d,new[]{"xp","n","steps","minutes"}[k],k<2?0:-1);}
    void Chart(Rectangle b){
        Frame(b,"");
        int x=b.Left+15,t=b.Top+11,top=b.Y+86,bt=b.Bottom-36,right=b.Right-84;
        for(int i=0;i<4;i++){
            int k=i;if(k==2&&!showSteps||k==3&&!showSleep)continue;
            Chip(MetricName(k),x+i*71,t,66,()=>metric=k,k==metric);
        }
        for(int i=0;i<4;i++){
            int span=ranges[i];Chip(new[]{"7Д","30Д","90Д","1Г"}[i],b.Right-246+i*48,t,44,()=>period=span,span==period);
        }
        if(Hit(b.Right-48,t,35,32,()=>expanded=!expanded))Box(b.Right-48,t,35,32,Panel2,Rule,4);
        for(int dx=-1;dx<=1;dx+=2)for(int dy=-1;dy<=1;dy+=2){
            int xx=b.Right-30+dx*8,yy=t+16+dy*8;
            Line(xx,yy,xx-dx*5,yy,Sub);Line(xx,yy,xx,yy-dy*5,Sub);
        }
        Chip(bars?"Столбцы":"Линия",b.Right-351,t,94,()=>bars=!bars);
        var start=today.AddDays(1-period);
        var samples=Enumerable.Range(0,period).Select(j=>Sample(metric,start.AddDays(j))).ToArray();
        var known=samples.Where(n=>n>=0).ToArray();
        int max=known.Length==0?0:known.Max();
        int gridStep=Math.Max(1,(int)Math.Ceiling(max/4d)),maxY=gridStep*4;
        string value=known.Length==0?"Нет записей":Unit(metric,metric<2?known.Sum():(int)Math.Round(known.Average()));
        Txt(value,x+2,top-24,22,Fg,0,true,true,site:138);
        Txt(metric<2?"за "+period+" дн.":"среднее за дни с записью",x+185,top-24,14,Sub,site:139);
        Txt(start.ToString("dd.MM.yy")+" — "+today.ToString("dd.MM.yy"),b.Right-20,top-24,13,Sub,2,true,site:140);
        for(int k=0;k<5;k++){
            float y=bt-(bt-top)*k/4f;Line(x,y,right,y,Grid);
            Txt(metric==3?(gridStep*k/60f).ToString("0.0",Ru)+" ч":Pretty(gridStep*k),b.Right-15,y,12,Dim,2,true,site:143);
        }
        float step=(right-x)/(float)(period-1);
        for(int k=0;k<7;k++){
            int j=(int)Math.Round((period-1)*k/6.0);float xx=x+j*step;
            Line(xx,top,xx,bt,Grid);
            Txt(start.AddDays(j).ToString("dd.MM"),xx,bt+18,13,Sub,k==0?0:k==6?2:1,true,site:149);
        }
        var pts=new List<PointF>();
        for(int i=0;i<=period;i++){
            if(i<period&&samples[i]>=0){
                float val=(bt-top)*samples[i]/(float)maxY;
                if(bars){
                    float width=Math.Min(35,step*.59f);
                    Box(x+i*step-width/2,bt-Math.Max(1,val),width,Math.Max(1,val),White,Color.Transparent,1);
                }else pts.Add(new PointF(x+i*step,bt-val));
                continue;
            }
            if(pts.Count>=2){
                var area=new List<PointF>(pts);
                area.Add(new PointF(pts.Last().X,bt));area.Add(new PointF(pts[0].X,bt));
                using(var brush=new LinearGradientBrush(new Point(x,top),new Point(x,bt),Color.FromArgb(82,White),Color.FromArgb(4,White)))g.FillPolygon(brush,area.ToArray());
                using(var p=new Pen(White,1.8f))g.DrawLines(p,pts.ToArray());
            }
            foreach(var pt in pts)if(period<=30||pts.Count==1)Dot(pt.X,pt.Y,2.6f,White);
            pts.Clear();
        }
        int nearest=Math.Min(period-1,Math.Max(0,(int)Math.Round((mouse.X-x)/step)));
        DateTime hoverDay=start.AddDays(nearest);
        chartArea=new RectangleF(tx+zoom*(x-4),ty+zoom*(top-5),zoom*(right-x+9),zoom*(bt-top+10));
        chartStart=tx+zoom*x;chartStep=zoom*step;
        bool over=Hit(x-4,top-5,right-x+9,bt-top+10,()=>SetDay(start.AddDays(ChartSample(cursor.X))));
        int mark=over?nearest:(chosen-start).Days;
        if(mark>=0&&mark<period){
            float xx=x+mark*step;Line(xx,top,xx,bt,over?Dim:Rule);
            if(samples[mark]>=0){
                float y=bt-(bt-top)*samples[mark]/(float)maxY;
                Dot(xx,y,6,Card);Dot(xx,y,4,Mint);
            }
            if(over)hint=hoverDay.ToString("dd MMM",Ru)+"   "+Unit(metric,samples[mark]);
        }
        if(known.Length==0||(metric<2&&max==0))Txt(metric<2?"Отметь дело, чтобы увидеть прогресс":"Добавь запись в блоке «Здоровье»",x+(right-x)/2,(bt+top)/2,15,Sub,1,site:182);
    }

    void Activity(Rectangle b){
        Frame(b,"Активность","13 НЕДЕЛЬ");
        DateTime start=today.AddDays(-84-((int)today.DayOfWeek+6)%7);
        float dx=(b.Width-65)/13f,dy=(b.Height-72)/7f;
        int peak=Math.Max(1,Enumerable.Range(0,91).Max(i=>Sample(0,start.AddDays(i))));
        for(int j=0;j<7;j+=2)Txt(new[]{"Пн","Ср","Пт","Вс"}[j/2],b.X+16,b.Y+44+dy*(j+.5f),12,Dim,site:190);
        for(int i=0;i<13;i++){
            float x=b.X+46+i*dx;
            var monday=start.AddDays(i*7);
            if(i%3==0)Txt(monday.ToString("dd.MM"),x+dx/2,b.Bottom-15,12,Sub,1,true,site:194);
            for(int j=0;j<7;j++){
                DateTime d=monday.AddDays(j);
                if(d>today)continue;
                float y=b.Y+44+j*dy;
                int xp=Sample(0,d);
                bool over=Hit(x,y,dx,dy,()=>SetDay(d));
                Color fill=xp==0?Panel2:Color.FromArgb(45+210*xp/peak,White);
                Box(x+2,y+1,dx-4,dy-3,fill,over||chosen==d?Mint:Color.Transparent,2);
                if(journals.Contains(Day(d)))Dot(x+dx/2,y+dy/2-1,2,xp>peak/2?Card:Mint);
                if(over)hint=d.ToString("d MMM",Ru)+"   "+Unit(0,xp)+(journals.Contains(Day(d))?"   • Дневник":"");
            }
        }
    }
    void Trend(Rectangle b){
        bool active=showSteps||showSleep;
        Frame(b,active?"Здоровье":"Опыт по дням");
        if(showSteps)Chip("Шаги",b.Right-171,b.Y+9,60,()=>healthMetric=2,healthMetric==2);
        if(showSleep)Chip("Сон",b.Right-107,b.Y+9,55,()=>healthMetric=3,healthMetric==3);
        if(active)Chip("+",b.Right-46,b.Y+9,33,EditHealth);
        int k=active?healthMetric:0;
        var start=chosen.AddDays(-13);
        int peak=Math.Max(1,Enumerable.Range(0,14).Max(i=>Sample(k,start.AddDays(i))));
        float step=(b.Width-32)/14f;
        int bt=b.Bottom-29;
        Txt(Unit(k,Sample(k,chosen)),b.X+17,b.Y+59,19,Fg,0,true,true,site:219);
        Txt(chosen.ToString("dd MMMM",Ru),b.Right-16,b.Y+59,14,Sub,2,site:220);
        for(int j=0;j<3;j++)Line(b.X+16,bt-j*(b.Height-106)/2f,b.Right-16,bt-j*(b.Height-106)/2f,Grid);
        for(int i=0;i<14;i++){
            DateTime d=start.AddDays(i);
            if(d<today.AddDays(-364))continue;
            int n=Sample(k,d);
            float x=b.X+16+i*step,h=(b.Height-106)*n/(float)peak;
            bool over=Hit(x,b.Y+75,step,bt-b.Y-72,()=>SetDay(d));
            if(n>=0)Box(x+4,bt-Math.Max(2,h),step-8,Math.Max(2,h),i==13||over?Mint:White,Color.Transparent,1);
            if(over)hint=d.ToString("dd MMM",Ru)+"   "+Unit(k,n);
            if(i%4==0)Txt(d.ToString("dd.MM"),x+step/2,bt+14,12,Sub,1,true,site:230);
        }
        if(active&&peak==1&&Enumerable.Range(0,14).All(i=>Sample(k,start.AddDays(i))<0))
            Txt("Нажми + для записи за выбранный день",b.X+b.Width/2,(bt+b.Y+74)/2,14,Sub,1,site:233);
    }
    void Checklist(Rectangle b,string kind){
        var list=ListFor(kind);
        int limit=(b.Height-52)/32,done=list.Count(row=>Num(row["full"])==1);
        offset[kind]=Math.Min(offset[kind],Math.Max(0,(list.Length-1)/limit*limit));
        int first=offset[kind];
        Frame(b,kind=="habit"?"Привычки":"Задачи");
        Txt("сегодня",b.X+116,b.Y+24,13,Dim,site:241);
        Txt(done+" / "+list.Length,b.Right-126,b.Y+24,14,Mint,2,true,site:242);
        if(first>0)Chip("‹",b.Right-119,b.Y+8,32,()=>offset[kind]-=limit);
        if(first+limit<list.Length)Chip("›",b.Right-85,b.Y+8,32,()=>offset[kind]+=limit);
        Chip("+",b.Right-46,b.Y+8,33,()=>Quick(kind));
        if(list.Length==0){
            Chip(kind=="habit"?"+  Добавить привычку":"+  Добавить задачу",b.X+b.Width/2-98,b.Y+b.Height/2,196,()=>Quick(kind),true);
            return;
        }
        for(int i=0;i<Math.Min(list.Length-first,limit);i++){
            var r=list[first+i];
            bool check=Num(r["full"])==1;
            float y=b.Y+46+i*32;
            Line(b.X+14,y,b.Right-14,y,Grid);
            if(Hit(b.X+10,y,b.Width-20,32,()=>Toggle(r)))Box(b.X+10,y,b.Width-20,32,Panel2,Color.Transparent,3);
            float x=b.X+18;
            Box(x,y+9,14,14,check?Mint:Card,check?Mint:Slate,3);
            if(check){Line(x+3,y+15,x+6,y+19,Bg,1.7f);Line(x+6,y+19,x+12,y+12,Bg,1.7f);}
            else if(r["done"]!=null)Line(x+3,y+16,x+11,y+16,Mint,2);
            Txt((string)r["title"],x+26,y+15,15,check?Sub:Fg,0,false,false,b.Width-137,site:260);
            Txt((check?"+":"")+r["xp"]+" XP",b.Right-17,y+16,14,check?Mint:Sub,2,true,site:261);
        }
    }
    void Ring(Rectangle b){
        Frame(b,"План на сегодня",today.ToString("dd.MM.yyyy"));
        var habits=ListFor("habit");var tasks=ListFor("task");
        int h=habits.Count(row=>Num(row["full"])==1),t=tasks.Count(row=>Num(row["full"])==1),all=habits.Length+tasks.Length;
        float x=b.X+82,y=b.Y+(b.Height+34)/2f,r=Math.Min(55,(b.Height-74)/2f);
        int percent=all==0?0:(int)Math.Round((t+h)*100d/all,MidpointRounding.AwayFromZero);
        for(int j=0;j<100;j++)using(var p=new Pen(j<percent?White:Hex("34383e"),9))g.DrawArc(p,x-r,y-r,2*r,2*r,-90+j*3.6f,2.9f);
        Txt(percent+"%",x,y-6,24,Fg,1,true,true,site:271);
        Txt("готово",x,y+15,13,Sub,1,site:272);
        for(int i=0;i<3;i++){
            float yy=y+(i-1)*32;
            Dot(b.X+163,yy,3,i==2?Mint:Sub);
            Txt(new[]{"Привычки","Задачи","Осталось"}[i],b.X+175,yy,14,Sub,site:276);
            Txt(new[]{h+"/"+habits.Length,t+"/"+tasks.Length,(all-h-t).ToString()}[i],b.Right-17,yy,15,i==2?Mint:Fg,2,true,site:277);
        }
    }
    void Journal(Rectangle b){
        Frame(b,"Дневник");
        if(chosen>today.AddDays(-364))Chip("‹",b.Right-198,b.Y+8,30,()=>SetDay(chosen.AddDays(-1)));
        Chip(chosen==today?"Сегодня":chosen.ToString("dd.MM.yyyy"),b.Right-163,b.Y+8,103,()=>SetDay(today));
        if(chosen<today)Chip("›",b.Right-47,b.Y+8,30,()=>SetDay(chosen.AddDays(1)));
        Line(b.X+16,b.Y+46,b.Right-16,b.Y+46,Grid);
        Txt(chosen.ToString("ddd, d MMMM",Ru),b.X+17,b.Y+67,14,Sub,site:286);
        Txt(Unit(0,Sample(0,chosen)),b.Right-17,b.Y+67,15,Mint,2,true,site:287);
        Box(b.X+14,b.Y+88,b.Width-28,b.Height-132,Card,note.Focused?Slate:Rule,5);
        if(studio||menu||panel!=null||!note.Visible){
            Txt(note.Text.Replace("\r"," ").Replace("\n"," "),b.X+23,b.Y+110,15,Fg,0,false,false,b.Width-49,site:290);
        }else{
            int x=b.X+24,y=b.Y+98;
            var bounds=new Rectangle((int)((x*zoom+tx)*scale),(int)((y*zoom+ty)*scale),(int)((b.Width-48)*zoom*scale),(int)((b.Height-152)*zoom*scale));
            if(note.Bounds!=bounds)note.Bounds=bounds;
            var font=F((float)Math.Round(15*scale*zoom*textScale));
            if(note.Font!=font)note.Font=font;
            note.BackColor=Card;note.ForeColor=Fg;
        }
        Dot(b.X+20,b.Bottom-22,3,dirty?Warn:Mint);
        Txt(saved,b.X+31,b.Bottom-22,13,dirty?Warn:Sub,site:300);
        Txt(note.Text.Length+" симв.",b.Right-17,b.Bottom-22,13,Dim,2,true,site:301);
    }

#if DESK_TEST
    void RenderTest(int width,int height,string file){
        needsLayer=true;ClientSize=new Size(width,height);
        using(var bmp=new Bitmap(ClientSize.Width,ClientSize.Height)){
            using(var gr=Graphics.FromImage(bmp))OnPaint(new PaintEventArgs(gr,ClientRectangle));
            if(note.Visible)note.DrawToBitmap(bmp,note.Bounds);
            bmp.Save(Path.Combine(Program.root,file+".png"),System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    int WallFrame(){
        using(var bmp=new Bitmap(720,460)){
            using(var gr=Graphics.FromImage(bmp)){g=gr;Backdrop(720,460);}
            int hash=0;
            for(int y=0;y<460;y+=7)for(int x=0;x<720;x+=7)hash=unchecked(hash*31+bmp.GetPixel(x,y).ToArgb());
            return hash;
        }
    }
    void Benchmark(){
        string report="Screen "+Screen.PrimaryScreen.Bounds+"\r\n";
        foreach(int width in new[]{1280,1920}){
            ClientSize=new Size(width,width==1280?820:1080);
            using(var bmp=new Bitmap(ClientSize.Width,ClientSize.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            using(var gr=Graphics.FromImage(bmp)){
                foreach(int mode in new[]{0,2,5,6}){
                    cfg=new Config();PickMode(mode);needsLayer=true;
                    double[] frames=new double[30];
                    var sw=new System.Diagnostics.Stopwatch();
                    for(int z=-3;z<frames.Length;z++){
                        gr.ResetTransform();
                        wallTime+=1d/60;phase+=.01;
                        sw.Restart();
                        OnPaint(new PaintEventArgs(gr,ClientRectangle));
                        gr.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                        sw.Stop();
                        if(z>=0)frames[z]=sw.Elapsed.TotalMilliseconds;
                    }
                    Array.Sort(frames);
                    report+=ClientSize+" mode "+mode+" median "+frames[15].ToString("F2")+" p95 "+frames[28].ToString("F2")+" ms\r\n";
                }
            }
        }
        File.WriteAllText(Path.Combine(Program.root,"paint.txt"),report);
        cfg=new Config();Palette(-1);
    }
    void SelfTest(){
        try{
            int run=items.Length==0?1:2;
            if(run==1){
                RenderTest(1200,750,"empty");
                var batch=new List<object[]>();
                var rand=new Random(35);
                int id=0;
                foreach(string title in new[]{"Читать 20 минут","Прогулка","Английский","Тренировка"}){
                    batch.Add(new object[]{"create","h"+id,"habit",title,Day(today.AddDays(-100)),127,new[]{10,20,20,40}[id],id%2==0?"Учёба":"Спорт",0,""});
                    id++;
                }
                for(int i=0;i<95;i++){
                    var d=today.AddDays(-i);
                    batch.Add(new object[]{"dayInit",Day(d)});
                    batch.Add(new object[]{"count",rand.Next(3400,13100),Day(d)});
                    batch.Add(new object[]{"night","","",rand.Next(365,543),"",Day(d)});
                    if(i>0)for(int j=0;j<4;j++)if(rand.Next(100)>42)batch.Add(new object[]{"mark",Day(d),d.ToUniversalTime().ToString("o"),"1","h"+j,Bit(d)});
                }
                db.Execute(batch.ToArray());
                Create("task","Собрать прототип",40,"Разработка");
                Create("task","Разобрать конспекты",20,"Учёба");
                Create("task","Забрать заказ",10,"");
                Create("task","Подготовить макет",20,"Дизайн");
                foreach(string key in new[]{"h0","h1","h2"})Toggle(items.Single(r=>(string)r["id"]==key));
                Toggle(ListFor("task")[0]);Toggle(ListFor("task")[0]);
                note.Text="Закончил прототип. Завтра хочу проверить его на маленьком экране и подобрать шрифт.";
                SetDay(today.AddDays(-1));if(note.Text!="")throw new Exception("date");
                SetDay(today);
            }
            if(!note.Text.StartsWith("Закончил")||Sample(0,today)!=110||Sample(1,today)!=5||Sample(2,today)<=0)throw new Exception("persistence");
            if(run==2){
                if(cfg.theme!=3||!cfg.tiles[8].locked||cfg.tiles[0].w==0||ReadConfig("slot2")==null)throw new Exception("saved workspace");
                cfg=new Config();Palette(-1);
            }
            ActiveControl=null;
            if(run==1)Benchmark();
            RenderTest(1280,820,"overview");RenderTest(1366,680,"laptop");
            if(run==1){
                Edit();tab=2;wallTime=5;
                if(cfg.stars||cfg.wallMode!=1)throw new Exception("default");
                Change(()=>PickMode(2));cfg.wallInk=1;
                RenderTest(1280,820,"rain-editor");
                previewWall=true;RenderTest(1280,820,"rain-full");
                int hash1=WallFrame();
                wallTime+=.55;if(hash1==WallFrame())throw new Exception("static");
                previewWall=false;FinishEdit(true);RenderTest(1280,820,"rain");
                RenderTest(1920,1080,"native");
                int targetCount=targets.Count;
                var firstTarget=targets[0];
                using(var frame=new Bitmap(1920,1080))
                using(var gfx=Graphics.FromImage(frame)){
                    for(int k=0;k<4;k++){wallTime+=.016;OnPaint(new PaintEventArgs(gfx,ClientRectangle));}
                }
                if(targets.Count!=targetCount||targets[0]!=firstTarget)throw new Exception("layer churn");
                var day=today.AddDays(-3);SetDay(day);
                note.Text="abc";note.AppendText("def");
                if(!dirty||!idleNote.Enabled)throw new Exception("note batching");
                SetDay(today);SetDay(day);
                if(note.Text!="abcdef"||dirty)throw new Exception("note flush");
                SetDay(today);
                Persist("slot4");
                Edit();
                for(int n=1;n<modes.Length;n++){
                    PickMode(n);cfg.wallInk=(n==7?4:2);
                    previewWall=true;RenderTest(1140,726,"preset"+n);
                }
                previewWall=false;PickMode(0);if(cfg.stars)throw new Exception("disable");
                FinishEdit(false);if(!cfg.stars||cfg.wallMode!=2||cfg.wallInk!=1)throw new Exception("cancel wallpaper");
                cfg=new Config();
            }else{
                var savedWall=serializer.Deserialize<Config>(ReadConfig("slot4"));
                if(!savedWall.stars||savedWall.wallMode!=2||savedWall.wallInk!=1)throw new Exception("persistence wallpaper");
            }
            Edit();cfg.theme=3;cfg.stars=true;cfg.skin.opacity=85;cfg.skin.glow=2;
            phase=4;RenderTest(1366,768,"studio");
            var cap=captions.First(q=>q.Item2==1);
            PickCaption(new PointF(cap.Item1.X+1,cap.Item1.Y+1));
            if(sel!=1||labelId=="")throw new Exception("select caption");
            ApplyInk(cfg.tiles[1].skin,channel,"ffccee");
            if(cfg.tiles[1].skin.ink.Count!=1)throw new Exception("caption");
            var oldLayout=Encode();
            int testTile=0;cursor=new PointF(cells[testTile].Right-4,cells[testTile].Bottom-4);
            StartTile(testTile);MoveTile(new PointF(cursor.X-100,cursor.Y-36));drag=-1;Capture=false;
            if(cfg.tiles[testTile].w<=0||cfg.tiles[testTile].w>=.69)throw new Exception("resize");
            Undo();if(Encode()!=oldLayout)throw new Exception("undo edit");
            Redo();if(cfg.tiles[testTile].w<=0)throw new Exception("redo edit");
            cfg.tiles[8].locked=true;cfg.tiles[8].hide=false;
            tab=1;RenderTest(1280,820,"layers");
            tab=2;RenderTest(1140,726,"effects");
            cfg.skin.font=0;RenderTest(1280,820,"font");
            cfg.skin.font=-1;Persist("slot2");FinishEdit(true);
            cfg=new Config();Palette(-1);cfg.theme=3;cfg.tiles[6].hide=true;cfg.tiles[8].hide=false;
            Arrange(1280,820);StoreCell(8,cells[6]);cfg.stars=true;cfg.skin.opacity=85;
            RenderTest(1280,820,"eclipse");
            Edit();cfg.theme=2;FinishEdit(false);if(cfg.theme!=3)throw new Exception("cancel");
            Quick("task");if(panel==null||panel.TopLevel)throw new Exception("embed");
            panel.Close();if(panel!=null)throw new Exception("close embed");
            Mount(new Classic());if(legacy==null||legacy.TopLevel)throw new Exception("classic embed");
            legacy.Close();if(legacy!=null)throw new Exception("close classic");
            if(run==2){
                Workspace();
                var until=DateTime.UtcNow.AddSeconds(2);
                while(DateTime.UtcNow<until&&!(legacy is Classic)){Application.DoEvents();System.Threading.Thread.Sleep(30);}
                if(legacy==null||legacy.TopLevel)throw new Exception("workspace host");
                File.WriteAllText(Path.Combine(Program.root,"workspace.txt"),legacy.GetType().Name);
                legacy.Close();
            }
            expanded=true;metric=3;period=365;RenderTest(1140,726,"sleep");
            bars=true;RenderTest(1140,726,"bars");
            if(run==2){
                db.Execute(new object[]{"putWidget","interface","health","{\"enabled\":false}",""});
                Reload();if(showSteps||showSleep||metric!=0)throw new Exception("health preference");
                db.Execute(new object[]{"clearWidget","interface","health"});
                Reload();if(!showSteps||!showSleep)throw new Exception("restore");
                int old=total;
                var item=items.Single(r=>(string)r["id"]=="h2");
                Toggle(item);if(total!=old-20)throw new Exception("undo");
                lastId="";Toggle(items.Single(r=>(string)r["id"]=="h2"));
                if(total!=old)throw new Exception("redo");
            }
            File.WriteAllText(Path.Combine(Program.root,"result.txt"),"TEST:PASS"+run);
        }catch(Exception e){File.WriteAllText(Path.Combine(Program.root,"failure.txt"),e.ToString());}
        Close();
    }
#endif
}
