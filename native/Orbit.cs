using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Windows.Forms;

sealed partial class Desk{
    readonly Dictionary<string,Image> images=new Dictionary<string,Image>();
    readonly Timer orbit=new Timer{Interval=50};
    double phase;
    void Animate(){
        if(cfg.stars||needsLayer||studio||previewWall){Invalidate();return;}
        foreach(var scene in scenes){
            var b=scene.bounds;
            Invalidate(Rectangle.Inflate(Rectangle.Ceiling(new RectangleF(b.Left*scale,b.Top*scale,b.Width*scale,b.Height*scale)),3,3));
        }
    }
    void InitOrbit(){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("portrait"))
        using(var source=Image.FromStream(stream))images[""]=new Bitmap(source);
        orbit.Tick+=delegate{
            double now=wallClock.Elapsed.TotalSeconds,dt=Math.Min(.15,now-lastTime);lastTime=now;
            if(WindowState==FormWindowState.Minimized||legacy!=null||panel!=null)return;
            bool active=ContainsFocus||Form.ActiveForm==this;
            int interval=active?15:80;
            if(orbit.Interval!=interval)orbit.Interval=interval;
            bool live=cfg.stars&&cfg.wallMove&&WallCount>0;
            bool objectsLive=!expanded&&!previewWall&&active&&cfg.motion&&(!cfg.tiles[5].hide||!cfg.tiles[8].hide);
            if(live)wallTime+=dt*WallSpeed/55.0;
            if(objectsLive)phase+=dt*cfg.speed*.012;
            if(live||objectsLive)Animate();
        };
        orbit.Start();
    }
    void StopOrbit(){orbit.Dispose();ReleaseLayers();if(atlas!=null)atlas.Dispose();foreach(var image in images.Values)image.Dispose();}
    void Picture(int n){
        SelectFile(path=>{
            var file=Guid.NewGuid().ToString("N")+Path.GetExtension(path);
            using(var pic=Image.FromFile(path)){
                if(pic.Width*1L*pic.Height>40000000){Notice("Выбери изображение до 40 Мп");return;}
            }
            File.Copy(path,Path.Combine(Program.root,file));
            Change(()=>{
                if(n==0)cfg.wallpaper=file;
                if(n==1){cfg.avatar=file;cfg.tiles[5].hide=false;}
                if(n==2){labelId="";cfg.photo=file;cfg.tiles[9].hide=false;sel=9;cfg.order.Remove(9);cfg.order.Add(9);}
            });
        });
    }
    Image Pic(string id){
        if(!images.ContainsKey(id)){
            try{
                using(var src=Image.FromFile(Path.Combine(Program.root,Path.GetFileName(id)))){
                    float k=Math.Min(1,2560f/Math.Max(src.Width,src.Height));
                    images[id]=new Bitmap(src,Math.Max(1,(int)(src.Width*k)),Math.Max(1,(int)(src.Height*k)));
                }
            }catch{return images[""];}
        }
        return images[id];
    }
    void Cover(Image image,RectangleF r){
        float k=Math.Max(r.Width/image.Width,r.Height/image.Height);
        float w=r.Width/k,h=r.Height/k;
        g.DrawImage(image,r,new RectangleF((image.Width-w)/2,(image.Height-h)/2,w,h),GraphicsUnit.Pixel);
    }
    void Photo(Rectangle b){
        if(cfg.photo=="")Chip("Выбрать фото",b.Width/2-66,b.Height/2-15,132,()=>Picture(2));
        else Cover(Pic(cfg.photo),Rectangle.Inflate(b,-3,-3));
    }
    double Seconds{get{return cfg.motion?phase:0;}}
    const double Tau=Math.PI*2;
    void Profile(Rectangle b){
        Surface(b);
        int rest=total,level=1,cost=100;
        while(rest>=cost){rest-=cost;level++;cost+=50;}
        float r=Math.Min((b.Height-36)*.5f,b.Width*.205f),cx=r+17,cy=b.Height/2f;
        var violet=cfg.theme==0&&skin.paint[6]==null&&cfg.skin.paint[6]==null?Hex("bf99fa"):Mint;
        int left=(int)(cx+r+18),width=b.Right-left-16;
        ProfileStats(left,width,level,rest,cost,violet);
    }
    void Avatar(Rectangle b){
        float r=Math.Min((b.Height-36)*.5f,b.Width*.205f),cx=r+17,cy=b.Height/2f;
        var violet=cfg.theme==0&&skin.paint[6]==null&&cfg.skin.paint[6]==null?Hex("bf99fa"):Mint;
        double t=Seconds;
        float dx=0,dy=0;
        if(cfg.motion&&cfg.react){dx=Math.Max(-2,Math.Min(2,(mouse.X-cx)*.02f));dy=Math.Max(-2,Math.Min(2,(mouse.Y-cy)*.02f));}
        for(int i=12;i>0;i--)Dot(cx,cy,r+i,Color.FromArgb(4,violet));
        Dot(cx,cy,r,Hex("110e1c"));
        var state=g.Save();g.TranslateTransform(cx,cy);
        float cut=r*.806f;
        using(var path=new GraphicsPath()){
            path.AddEllipse(-cut,-cut,cut*2,cut*2);g.SetClip(path,CombineMode.Intersect);
            float size=cut*2.16f;
            Cover(Pic(cfg.avatar),new RectangleF(-size/2+dx,-size/2+dy,size,size));
            if(cfg.avatar==""){
                Box(-r,-r,2*r,2*r,Color.FromArgb(60,Hex("331959")),Color.Transparent);
                for(int side=-1;side<=1;side+=2){
                    float x=dx+side*size*.12f,y=dy-size*.038f;
                    for(int q=6;q>0;q--)Dot(x,y,q,Color.FromArgb((int)(18+12*Math.Sin(t*2)),violet));
                    Line(x-3,y-side,x+3,y+side,Color.FromArgb(225,White),1.2f);
                    for(int j=0;j<4;j++){
                        float strand=dx+side*size*(.278f+.018f*j);
                        float sway=(float)Math.Sin(t*1.45+j+side)*size*.031f;
                        using(var pen=new Pen(Color.FromArgb(150,White),.85f))
                            g.DrawBezier(pen,strand,-cut*.55f,strand+sway,0,strand-side*12+sway,cut*.31f,strand+sway,cut*.9f);
                    }
                }
            }
        }
        g.Restore(state);
        using(var pen=new Pen(Color.FromArgb(155,violet),1.4f)){
            g.DrawEllipse(pen,cx-r,cy-r,r*2,r*2);
            g.DrawEllipse(pen,cx-cut,cy-cut,cut*2,cut*2);
        }
        for(int j=0;j<8;j++){
            double angle=t*.27+Tau*j/8;
            float a=(float)Math.Cos(angle),d=(float)Math.Sin(angle);
            using(var pen=new Pen(Color.FromArgb(j%2==0?198:100,violet),2.7f))
                g.DrawArc(pen,cx-r*.907f,cy-r*.907f,1.814f*r,1.814f*r,(float)(angle*360/Tau+5),35);
            float xx=cx+a*r*.906f,yy=cy+d*r*.906f;
            Line(xx-a*3,yy-d*3,xx+a*3,yy+d*3,violet,1.5f);Line(xx-d*2,yy+a*2,xx+d*2,yy-a*2,violet);
        }
        for(int i=0;i<cfg.amount;i++){
            double a=i*2.39996-t*(.13+i%5*.043);float radius=r*(.84f+(i%13)*.021f);
            float x=cx+radius*(float)Math.Cos(a),y=cy+radius*(float)Math.Sin(a);
            Dot(x,y,cfg.dot*(.27f+i%4*.14f),Color.FromArgb(142+(int)(102*Math.Sin(i+t)),i%4==1?White:violet));
        }
    }
    void ProfileStats(int left,int width,int level,int rest,int cost,Color violet){
        string rank=new[]{"Странник","Искатель","Рыцарь","Командир","Легенда"}[Math.Min(4,(level-1)/5)];
        Txt(rank,left,25,15,Fg,0,false,true,width-55,site:133);
        Txt("LVL "+level,left+width,25,13,violet,2,true,true,site:134);
        Txt(Pretty(total)+" XP",left,55,22,Fg,0,true,true,width,site:135);
        for(int j=0;j<24;j++)Box(left+width*j/24f,76,width/24f-2,10,j*cost<rest*24?violet:Rule,Color.Transparent,1);
        Txt(rest+" / "+cost+" XP",left,103,13,Sub,0,true,site:137);
        Txt("+"+Sample(0,today),left+width,103,13,Mint,2,true,site:138);
        var stats=skills.Where(row=>(string)row["skill"]!="").Take(2).ToArray();
        if(stats.Length==0)Txt("До уровня  "+(cost-rest)+" XP",left,134,13,Sub,site:140);
        for(int i=0;i<stats.Length;i++){
            Txt((string)stats[i]["skill"],left,129+i*21,13,Sub,0,false,false,width-63,site:142);
            Txt(Pretty(Num(stats[i]["xp"])),left+width,129+i*21,13,White,2,true,site:143);
        }
    }
    void Saturn(Rectangle b){
        double t=Seconds;
        var s=g.Save();
        g.TranslateTransform(b.Width*.5f,b.Height*.5f);
        float r=Math.Min(b.Width*.213f,b.Height*.32f);
        g.RotateTransform(-19+(float)Math.Sin(t*.2)*4);
        for(int front=0;front<2;front++){
            for(int j=0;j<8;j++){
                float a=r*(1.27f+j*.115f),d=a*.258f;
                using(var pen=new Pen(Color.FromArgb(80+j%3*45,j%2==0?White:Mint),j==5?3:1))
                    g.DrawArc(pen,-a,-d,2*a,2*d,front==0?180:0,180);
            }
            for(int j=0;j<cfg.amount*4;j++){
                double a=t*(.3+1.2/(1+j%11))+j*2.39996;
                if((Math.Sin(a)>0)!=(front==1))continue;
                float radius=r*(1.15f+j%21*.05f);
                Dot((float)Math.Cos(a)*radius,(float)Math.Sin(a)*radius*.258f,cfg.dot*(.23f+j%4*.12f),j%3==0?Mint:White);
            }
            if(front==1)break;
            using(var path=new GraphicsPath()){
                path.AddEllipse(-r,-r,2*r,2*r);
                using(var brush=new PathGradientBrush(path)){
                    brush.CenterPoint=new PointF(-r*.44f,-r*.56f);brush.CenterColor=White;brush.SurroundColors=new[]{Panel2};
                    g.FillPath(brush,path);
                }
                var clip=g.Save();g.SetClip(path,CombineMode.Intersect);
                for(int i=-12;i<=12;i++){
                    float y=i*r/12;
                    using(var p=new Pen(Color.FromArgb(37+i*i%50,i%2==0?Mint:Card),r*.063f))
                        g.DrawBezier(p,-r,y,-r/2,y+r*.16f,r/2,y+r*.16f,r,y);
                    double a=t*(.6+i%3*.05)+i;
                    if(Math.Cos(a)>0)Dot((float)Math.Sin(a)*(float)Math.Sqrt(Math.Max(0,r*r-y*y)),y+r*.09f,1.6f,Color.FromArgb(100,White));
                }
                g.Restore(clip);
            }
        }
        g.Restore(s);
    }
}
