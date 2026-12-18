using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Web.Script.Serialization;

sealed partial class Desk{
    static readonly string[] names={"График","Активность","Здоровье","Привычки","Задачи","Персонаж","План","Дневник","Сатурн","Фотография"};
    static readonly string[] themes={"Void","Arch","Omarchy","Eclipse","Berserk","Nord"};
    static readonly string[] colours={"Фон","Панель","Рамка","Заголовок","Подписи","Деления","Акцент","График","Сетка","Кнопки"};
    static readonly string[] schemes={
        "0b0c0e 131416 2b2e32 e8ecee a2aab3 808992 76dbb6 d6e0e4 22252a 23272b",
        "070d14 101923 21384b e3f3ff 96b4cf 7292ae 42bfff 83d4ff 1c3040 16344b",
        "0d100d 171b16 323e2c e6efdd aab79a 849779 b0df7b d9efb0 2a3525 303b26",
        "0a0910 14131d 302d43 f1eeff b4aeca 8b84a2 c3a1ff ded4ff 272435 302541",
        "100b0c 1c1315 47282b fff0ea cba9a8 a07e80 ff6767 f1c9bf 372126 482429",
        "202530 2b3240 455167 eceff4 b9c7da 97a8be 8fdfdb 93bfe0 3b4455 414e64"};
    public class Skin{
        public string[] paint=new string[10];
        public Dictionary<string,string> ink=new Dictionary<string,string>();
        public int radius=-1,opacity=-1,glow=-1,font=-2,size=-1;
    }
    public class Tile{
        public float x,y,w,h;
        public bool hide,locked;
        public Skin skin=new Skin();
    }
    public class Config{
        public int theme,amount=54,speed=55,dot=2;
        public bool snap=true,motion=true,stars,react=true;
        public Skin skin=new Skin{radius=8,opacity=100,glow=0,font=-1,size=100};
        public string wallpaper="",avatar="",photo="";
        public int wallStrength=50;
        // Old 0.5 presets store only the stars toggle and share particle controls.
        public int wallMode=1,wallInk=0,wallCount=-1,wallSize=-1,wallSpeed=-1,through=-1;
        public bool wallMove=true,wallMouse=true;
        public Tile[] tiles=Enumerable.Range(0,10).Select(i=>new Tile{hide=i>=8}).ToArray();
        public List<int> order=Enumerable.Range(0,10).ToList();
    }
    Config cfg=new Config();
    Skin skin;
    int face=-1,sel=-1,tab,channel;
    float textScale=1,zoom=1,tx,ty;
    bool studio,paintingTile;
    string before,notice="";
    DateTime expires;
    readonly Stack<string> back=new Stack<string>(),forward=new Stack<string>();
    readonly JavaScriptSerializer serializer=new JavaScriptSerializer();
    readonly Dictionary<int,FontFamily> faces=new Dictionary<int,FontFamily>();
    readonly List<PrivateFontCollection> fontSets=new List<PrivateFontCollection>();
    readonly Dictionary<string,Color> colors=new Dictionary<string,Color>();
    Color ColorOf(int n){
        string code=skin.paint[n]??cfg.skin.paint[n]??schemes[cfg.theme].Split(' ')[n];
        Color c;if(!colors.TryGetValue(code,out c))colors[code]=c=Hex(code);return c;
    }
    void Palette(int index){
        skin=index<0?cfg.skin:cfg.tiles[index].skin;
        Bg=ColorOf(0);Card=ColorOf(1);Rule=ColorOf(2);Fg=ColorOf(3);Sub=ColorOf(4);Dim=ColorOf(5);
        Mint=ColorOf(6);White=ColorOf(7);Grid=ColorOf(8);Panel2=ColorOf(9);Slate=Dim;
        face=skin.font==-2?cfg.skin.font:skin.font;
        textScale=(skin.size<0?cfg.skin.size:skin.size)/100f;
    }
    void Surface(Rectangle b){
        int radius=skin.radius<0?cfg.skin.radius:skin.radius;
        int opacity=skin.opacity<0?cfg.skin.opacity:skin.opacity;
        if(cfg.stars&&WallCount>0&&cfg.through>0)opacity=Math.Min(opacity,100-cfg.through);
        int glow=skin.glow<0?cfg.skin.glow:skin.glow;
        for(int i=1;i<=glow;i++)Box(b.X-i,b.Y-i,b.Width+i*2,b.Height+i*2,Color.Transparent,Color.FromArgb(70/i,Mint),radius+i);
        Box(b.X,b.Y,b.Width,b.Height,Color.FromArgb(255*opacity/100,Card),Rule,radius);
    }
    void Notice(string msg){notice=msg;expires=DateTime.Now.AddSeconds(3);Repaint();}
    string Encode(){return serializer.Serialize(cfg);}
    void Restore(string data){
        cfg=serializer.Deserialize<Config>(data);Palette(-1);Repaint();
    }
    string ReadConfig(string id){
        var r=db.Execute(new object[]{"widgets","desktop05"})[0].FirstOrDefault(row=>(string)row["id"]==id);
        return r==null?null:(string)r["style"];
    }
    void Persist(string id="active"){db.Execute(new object[]{"putWidget","desktop05",id,Encode(),""});}
    void InitStudio(){
        var data=ReadConfig("active");if(data!=null)Restore(data);
        for(int i=0;i<6;i++)LoadType(i,false,null);
        if(File.Exists(Path.Combine(Program.root,"type6.ttf")))LoadType(6,false,null);
        InitOrbit();
    }
    void ReleaseStudio(){
        StopOrbit();foreach(var f in faces.Values)f.Dispose();foreach(var set in fontSets)set.Dispose();
    }
    async void LoadType(int i,bool choose,Skin target,string local=null){
        try{
            if(!faces.ContainsKey(i)||local!=null){
                string file=Path.Combine(Program.root,"type"+i+(i==5?".otf":".ttf"));
                if(i<6){
                    var bytes=await FontFiles.Load(i,choose);
                    if(bytes==null||IsDisposed)return;
                    if(!File.Exists(file))File.WriteAllBytes(file,bytes);
                }
                var set=new PrivateFontCollection();
                set.AddFontFile(local??file);
                if(set.Families.Length==0)throw new Exception();
                if(local!=null)File.Copy(local,file,true);
                faces[i]=set.Families[0];fontSets.Add(set);
                if(local!=null)foreach(var key in fonts.Keys.Where(k=>k.EndsWith("-6")).ToArray())fonts.Remove(key);
            }
            if(choose&&studio)Change(()=>target.font=i);
        }catch{if(choose)Notice("Шрифт недоступен. Проверь файл или подключение.");}
    }
    void Edit(){
        if(!SaveNote())return;
        before=Encode();studio=true;expanded=menu=false;back.Clear();forward.Clear();
        sel=-1;labelId="";tab=0;Repaint();
    }
    void FinishEdit(bool apply){
        if(apply)Persist();else Restore(before);
        previewWall=false;studio=false;drag=-1;sel=-1;Palette(-1);Repaint();
    }
    void Change(Action action){back.Push(Encode());forward.Clear();action();Repaint();}
    void Undo(){if(back.Count>0){forward.Push(Encode());Restore(back.Pop());}}
    void Redo(){if(forward.Count>0){back.Push(Encode());Restore(forward.Pop());}}
    Rectangle board;
    Rectangle[] cells=new Rectangle[10];
    int drag=-1,edge;
    PointF origin;
    Rectangle initial;
    Rectangle[] Defaults(int w,int h){
        int l=(int)((w-38)*.703),r=w-38-l,xr=24+l,half=(l-10)/2;
        int height=h-87,chart=(int)(height*.393),mid=(height-chart-20)/2,midY=83+chart,lowY=midY+mid+10;
        int p=(int)(height*.286),ring=(int)(height*.294);
        return new[]{new Rectangle(14,73,l,chart),new Rectangle(14,midY,half,mid),
          new Rectangle(24+half,midY,l-half-10,mid),new Rectangle(14,lowY,half,h-14-lowY),
          new Rectangle(24+half,lowY,l-half-10,h-14-lowY),new Rectangle(xr,73,r,p),
          new Rectangle(xr,83+p,r,ring),new Rectangle(xr,93+p+ring,r,height-20-p-ring),
          new Rectangle(36,97,half,mid+50),new Rectangle(72,134,half,mid+55)};
    }
    void Arrange(int w,int h){
        int avail=w-(studio?353:0);
        float factor=(avail-28f)/(w-28);
        board=new Rectangle(14,73+(int)((h-87)*(1-factor)/2),avail-28,(int)((h-87)*factor));
        var basis=Defaults(w,h);
        for(int i=0;i<10;i++){
            Tile t=cfg.tiles[i];Rectangle d=basis[i];
            float x=t.w>0?t.x:(d.X-14f)/(w-28),y=t.w>0?t.y:(d.Y-73f)/(h-87);
            float width=t.w>0?t.w:d.Width/(float)(w-28),height=t.w>0?t.h:d.Height/(float)(h-87);
            cells[i]=new Rectangle(board.X+(int)Math.Round(board.Width*x),board.Y+(int)Math.Round(board.Height*y),
                (int)Math.Round(board.Width*width),(int)Math.Round(board.Height*height));
        }
    }
    void StoreCell(int id,Rectangle r){
        var t=cfg.tiles[id];t.x=(r.X-board.X)/(float)board.Width;t.y=(r.Y-board.Y)/(float)board.Height;
        t.w=r.Width/(float)board.Width;t.h=r.Height/(float)board.Height;
    }
    void StartTile(int i){
        sel=i;labelId="";
        if(cfg.tiles[i].locked)return;
        Change(()=>{cfg.order.Remove(i);cfg.order.Add(i);});
        drag=i;initial=cells[i];origin=cursor;Capture=true;
        edge=(origin.X<initial.Left+10?1:origin.X>=initial.Right-12?2:0)|
             (origin.Y<initial.Top+10?4:origin.Y>=initial.Bottom-12?8:0);
    }
    int Bound(int n,int lo,int hi){return Math.Max(lo,Math.Min(hi,n));}
    int Snap(int n,int start,int length,int count){
        return cfg.snap?start+(int)Math.Round(Math.Round((n-start)*count/(double)length)*length/count):n;
    }
    void MoveTile(PointF p){
        int dx=(int)(p.X-origin.X),dy=(int)(p.Y-origin.Y);
        int x=initial.X,y=initial.Y,r=initial.Right,b=initial.Bottom;
        int minW=Math.Min(initial.Width,board.Width/6),minH=Math.Min(initial.Height,board.Height/6);
        if(edge==0){
            x=Bound(Snap(x+dx,board.X,board.Width,12),board.Left,board.Right-initial.Width);
            y=Bound(Snap(y+dy,board.Y,board.Height,12),board.Top,board.Bottom-initial.Height);
            r=x+initial.Width;b=y+initial.Height;
        }else{
            if((edge&1)>0)x=Bound(Snap(x+dx,board.X,board.Width,12),board.X,r-minW);
            if((edge&2)>0)r=Bound(Snap(r+dx,board.X,board.Width,12),x+minW,board.Right);
            if((edge&4)>0)y=Bound(Snap(y+dy,board.Y,board.Height,12),board.Y,b-minH);
            if((edge&8)>0)b=Bound(Snap(b+dy,board.Y,board.Height,12),y+minH,board.Bottom);
        }
        StoreCell(drag,Rectangle.FromLTRB(x,y,r,b));
    }
    void DrawTile(int i,Rectangle b){
        if(cfg.tiles[i].hide&&!expanded)return;
        Palette(i);drawingId=i;textIndex.Clear();paintingTile=true;
        int minW=new[]{700,338,352,343,343,322,312,310,190,100}[i];
        int minH=new[]{230,165,160,146,146,166,165,204,150,90}[i];
        zoom=Math.Min(1,Math.Min(b.Width/(float)minW,b.Height/(float)minH));
        tx=b.X;ty=b.Y;
        mouse=new PointF((cursor.X-tx)/zoom,(cursor.Y-ty)/zoom);
        var state=g.Save();
        g.TranslateTransform(tx,ty);g.ScaleTransform(zoom,zoom);
        Rectangle inner=new Rectangle(0,0,(int)(b.Width/zoom),(int)(b.Height/zoom));
        g.SetClip(Rectangle.Inflate(inner,6,6),CombineMode.Intersect);
        if(!studio)Hit(0,0,inner.Width,inner.Height,()=>{});
        switch(i){
            case 0:Chart(inner);break;
            case 1:Activity(inner);break;
            case 2:Trend(inner);break;
            case 3:case 4:Checklist(inner,i==3?"habit":"task");break;
            case 5:Profile(inner);break;
            case 6:Ring(inner);break;
            case 7:Journal(inner);break;
            case 8:Surface(inner);break;
            case 9:Surface(inner);Photo(inner);break;
        }
        g.Restore(state);
        if(i==5||i==8)QueueScene(i,b,inner,zoom);
        zoom=1;tx=ty=0;mouse=cursor;paintingTile=false;Palette(-1);
        if(studio){
            bool over=Hit(b.X,b.Y,b.Width,b.Height,()=>StartTile(i));
            if(over||sel==i){
                Box(b.X,b.Y,b.Width,b.Height,Color.FromArgb(25,Mint),Mint,6);
                foreach(int x in new[]{b.X,b.Right})foreach(int y in new[]{b.Y,b.Bottom})Box(x-4,y-4,8,8,Mint,Card,1);
            }
        }
    }
    void PaintDesktop(int w,int h){
        captions.Clear();viewW=w;viewH=h;Palette(-1);mouse=cursor;
        if(previewWall){
            note.Hide();
            if(Hit(0,0,w,h,()=>previewWall=false)){
                Box(w-210,14,193,38,Card,Rule,7);Txt("Esc   Вернуть панели",w-113,33,14,Fg,1,site:223);
            }
            return;
        }
        Header(w);
        if(legacy!=null){PlacePages();if(panel!=null)Overlay(w,h);return;}
        Arrange(w,h);
        bool diary=!studio&&!menu&&panel==null&&!expanded&&!cfg.tiles[7].hide;
        if(diary)diary=!cfg.order.SkipWhile(i=>i!=7).Skip(1).Any(i=>!cfg.tiles[i].hide&&cells[i].IntersectsWith(cells[7]));
        note.Visible=diary;
        if(studio&&cfg.snap)for(int j=0;j<=12;j++){
            int x=board.X+j*board.Width/12,y=board.Y+j*board.Height/12;
            Line(x,board.Top,x,board.Bottom,Rule);Line(board.Left,y,board.Right,y,Rule);
        }
        if(expanded)DrawTile(0,board);
        else foreach(int i in cfg.order){
            if(cfg.tiles[i].hide)continue;
            if(CoversScene(cells[i]))NextLayer();
            DrawTile(i,cells[i]);
        }
        if((menu||panel!=null||hint!=""||expires>DateTime.Now)&&hasScene)NextLayer();
        if(studio)Editor(w,h);
        else if(cfg.tiles.All(t=>t.hide))Chip("+  Собрать рабочий стол",w/2-125,h/2,250,Edit,true);
        Overlay(w,h);
        if(expires>DateTime.Now){
            Box(w/2-225,h-57,450,39,Panel2,Slate,7);Txt(notice,w/2,h-38,14,Fg,1,site:243);
        }
    }

    string labelId="";
    int drawingId;
    readonly Dictionary<int,int> textIndex=new Dictionary<int,int>();
    readonly List<Tuple<RectangleF,int,string>> captions=new List<Tuple<RectangleF,int,string>>();
    void PickCaption(PointF at){
        var hit=captions.LastOrDefault(a=>a.Item1.Contains(at));
        if(hit==null){Notice("Нажми правой кнопкой прямо на надпись");return;}
        sel=hit.Item2;labelId=hit.Item3;tab=0;Repaint();
    }
    void ApplyInk(Skin target,int n,string value){
        if(labelId=="")target.paint[n]=value;
        else if(value==null)target.ink.Remove(labelId);
        else target.ink[labelId]=value;
    }
    void ToggleScene(int n){
        var t=cfg.tiles[n];t.hide=!t.hide;
        if(!t.hide){cfg.order.Remove(n);cfg.order.Add(n);sel=n;}
        labelId="";
    }
    int left;
    void ButtonAt(string title,int col,int row,int width,Action action,bool active=false){
        Chip(title,left+col,131+row*38,width,action,active);
    }
    void Step(string label,int n,int a,int b,int delta,int row,Action<int> set){
        Txt(label,left+6,146+38*row,14,Sub,site:271);
        ButtonAt("−",164,row,34,()=>Change(()=>set(Bound(n-delta,a,b))));
        Txt(n.ToString(),left+231,146+38*row,15,Fg,1,true,site:273);
        ButtonAt("+",269,row,34,()=>Change(()=>set(Bound(n+delta,a,b))));
    }
    void SelectFile(Action<string> apply,string filter="Изображение|*.png;*.jpg;*.jpeg;*.bmp"){
        using(var f=new OpenFileDialog{Filter=filter,CheckFileExists=true}){
            if(f.ShowDialog(this)==DialogResult.OK)apply(f.FileName);
        }
    }
    void HexInput(Skin target,int n,Color current){
        var form=Sheet("Цвет · "+colours[n],155);
        var input=Input(form,"HEX",14);input.Text=ColorTranslator.ToHtml(current);
        form.AcceptButton=Act(form,"Применить",301,99,()=>{
            string value=input.Text.Trim().TrimStart('#');
            if(!System.Text.RegularExpressions.Regex.IsMatch(value,"^[a-fA-F0-9]{6}$")){input.ForeColor=Warn;return;}
            Change(()=>ApplyInk(target,n,value));form.Close();
        });
        Embed(form);
    }
    void Editor(int w,int h){
        left=w-337;
        Box(left-14,73,337,h-87,Card,Rule,8);
        for(int i=0;i<4;i++){
            int k=i;Chip(new[]{"Стиль","Блоки","Эффекты","Слоты"}[i],left+77*i,85,76,()=>tab=k,tab==i);
        }
        Line(left,122,left+309,122,Grid);
        if(cfg.stars||cfg.wallpaper!=""){
            Box(board.X,80,board.Width,37,Color.FromArgb(206,Bg),Color.Transparent,4);
            Box(board.X,h-59,board.Width,37,Color.FromArgb(206,Bg),Color.Transparent,4);
        }
        Txt("Центр — двигать     Край — размер     ПКМ по тексту — цвет",board.X,99,14,Sub,site:302);
        Txt("Ctrl Z   /   Ctrl Y",board.Right,99,13,Dim,2,true,site:303);
        Txt("Выбрано    "+(sel<0?"Всё окно":names[sel]),board.Left,h-41,15,Mint,site:304);
        if(sel>=0)Chip("Всё окно",board.Right-100,h-57,102,()=>{sel=-1;labelId="";},true);
        if(tab==0){
            Skin target=sel<0?cfg.skin:cfg.tiles[sel].skin;
            ButtonAt(sel<0?"Всё окно":names[sel],0,0,151,()=>{sel=-1;labelId="";},true);
            ButtonAt("Сброс стиля",157,0,150,()=>Change(()=>{
                if(sel<0){cfg.skin=new Config().skin;cfg.theme=0;}else cfg.tiles[sel].skin=new Skin();
            }));
            for(int i=0;i<6;i++){
                int k=i;
                ButtonAt(themes[i],102*(k%3),1+i/3,100,()=>Change(()=>{
                    if(sel<0){cfg.theme=k;target.paint=new string[10];}else target.paint=schemes[k].Split(' ');
                }),sel<0&&cfg.theme==i);
            }
            Palette(sel);Color color=labelId!=""&&target.ink.ContainsKey(labelId)?Hex(target.ink[labelId]):ColorOf(channel);Palette(-1);
            ButtonAt("‹",0,3,32,()=>{labelId="";channel=(channel+9)%10;});
            ButtonAt(labelId==""?colours[channel]:"Надпись",33,3,119,()=>{labelId="";channel=(channel+1)%10;});
            ButtonAt("›",153,3,32,()=>{labelId="";channel=(channel+1)%10;});
            ButtonAt(ColorTranslator.ToHtml(color),186,3,116,()=>HexInput(target,channel,color),true);
            string[] picks={"ffffff","b6becf","121214","000000","a18af7","fab1e4","e96767","f4bf70","a4dd80","76dbb6","58bfff","6376cc"};
            for(int n=0;n<picks.Length;n++){
                string c=picks[n];int x=left+4+25*n;
                bool over=Hit(x,287,24,26,()=>Change(()=>ApplyInk(target,channel,c)));
                Dot(x+10,299,over?11:9,Hex(c));
            }
            Step("Скругление",target.radius<0?cfg.skin.radius:target.radius,0,30,2,5,v=>target.radius=v);
            Step("Непрозрачность, %",target.opacity<0?cfg.skin.opacity:target.opacity,10,100,10,6,v=>target.opacity=v);
            Step("Свечение",target.glow<0?cfg.skin.glow:target.glow,0,5,1,7,v=>target.glow=v);
            Step("Размер текста, %",target.size<0?cfg.skin.size:target.size,80,120,5,8,v=>target.size=v);
            int current=target.font==-2?cfg.skin.font:target.font;
            ButtonAt("Системный",0,9,151,()=>Change(()=>target.font=-1),current==-1);
            ButtonAt("Свой шрифт…",156,9,150,()=>SelectFile(path=>LoadType(6,true,target,path),"Шрифт|*.ttf;*.otf"),current==6);
            for(int j=0;j<6;j++){
                int k=j;ButtonAt(FontFiles.Index[k][0]+(faces.ContainsKey(k)?"":" ↓"),156*(j%2),10+j/2,151,()=>LoadType(k,true,target),current==k);
            }
            ButtonAt("Сбросить цвет",0,13,151,()=>Change(()=>ApplyInk(target,channel,null)));
            ButtonAt("Обои…",158,13,143,()=>Picture(0));
            Txt("↓ первая загрузка через интернет",left+9,683,13,Dim,site:341);
        }else if(tab==1){
            for(int j=0;j<names.Length;j++){
                int k=j;Tile t=cfg.tiles[k];
                ButtonAt(names[k],0,j,151,()=>{sel=k;labelId="";},sel==k);
                ButtonAt(t.hide?"+":"Скрыть",155,j,77,()=>Change(()=>{
                    sel=k;labelId="";t.hide=!t.hide;
                    if(!t.hide){cfg.order.Remove(k);cfg.order.Add(k);}
                }));
                ButtonAt(t.locked?"Закреп.":"Своб.",235,j,72,()=>Change(()=>t.locked=!t.locked),t.locked);
            }
            if(sel>=0){
                ButtonAt("На передний план",0,10,156,()=>Change(()=>{cfg.order.Remove(sel);cfg.order.Add(sel);}));
                ButtonAt("На задний",160,10,145,()=>Change(()=>{cfg.order.Remove(sel);cfg.order.Insert(0,sel);}));
                ButtonAt("Стиль блока",0,11,149,()=>tab=0,true);
                ButtonAt("Вернуть размер",153,11,155,()=>Change(()=>cfg.tiles[sel].w=0));
            }
            ButtonAt("Выбрать фото…",0,12,152,()=>Picture(2));
            ButtonAt("Портрет…",154,12,151,()=>Picture(1));
            ButtonAt("С чистого листа",0,13,150,()=>Change(()=>{foreach(var t in cfg.tiles)t.hide=true;}));
            ButtonAt("Автосетка",158,13,145,()=>Change(()=>{foreach(var t in cfg.tiles)t.w=0;}));
        }else if(tab==2){
            ButtonAt("Живые обои",0,0,151,()=>objects=false,!objects);
            ButtonAt("Объекты",155,0,151,()=>objects=true,objects);
            if(!objects){WallSettings();return;}
            ButtonAt(cfg.motion?"Движение вкл.":"Движение выкл.",0,1,151,()=>Change(()=>cfg.motion=!cfg.motion),cfg.motion);
            ButtonAt("За курсором",155,1,151,()=>Change(()=>cfg.react=!cfg.react),cfg.react);
            Step("Частицы",cfg.amount,0,180,6,2,v=>cfg.amount=v);
            Step("Скорость",cfg.speed,5,150,5,3,v=>cfg.speed=v);
            Step("Размер частиц",cfg.dot,1,6,1,4,v=>cfg.dot=v);
            ButtonAt("Сатурн",0,5,151,()=>Change(()=>ToggleScene(8)),!cfg.tiles[8].hide);
            ButtonAt("Персонаж",155,5,151,()=>Change(()=>ToggleScene(5)),!cfg.tiles[5].hide);
            ButtonAt("Свой портрет…",0,7,150,()=>Picture(1));
            ButtonAt("Гриффит",155,7,151,()=>Change(()=>cfg.avatar=""),cfg.avatar=="");
            ButtonAt("Обои…",0,9,150,()=>Picture(0));
            ButtonAt("Очистить фон",155,9,151,()=>Change(()=>cfg.wallpaper=""));
            Step("Яркость обоев",cfg.wallStrength,10,100,10,10,v=>cfg.wallStrength=v);
            ButtonAt("Фото в виджет…",0,12,302,()=>Picture(2));
        }else{
            Txt("Сохранённые оформления",left+6,153,17,Fg,0,false,true,site:380);
            for(int j=0;j<5;j++){
                string id="slot"+j;
                Txt("№ "+(j+1),left+7,222+j*76,17,Mint,site:383);
                ButtonAt("Записать",53,2+j*2,123,()=>{Persist(id);Notice("Оформление сохранено");});
                ButtonAt("Применить",183,2+j*2,122,()=>{labelId="";var data=ReadConfig(id);if(data!=null)Change(()=>Restore(data));else Notice("Слот пуст");});
            }
            ButtonAt("Исходное оформление",0,12,305,()=>Change(()=>cfg=new Config()));
            Txt("Дневник и XP остаются на месте",left+9,655,14,Sub,site:388);
        }
    }
}
