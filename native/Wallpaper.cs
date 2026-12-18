using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

sealed partial class Desk{
    static readonly string[] modes={"Без частиц","Звёзды","Японский дождь","Цифры 0 и 1","Ливень","Снег","Светлячки","Сакура"};
    static readonly string[] inks={"","45ffa2","64dfff","af88ff","ff86b2","ffba54","e9f2ff"};
    const string Kana="アイウエオカキクケコサシスセソタチツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワヲン空雨風星月夜光雪夢心水時花海零影雲桜雷";
    readonly Stopwatch wallClock=Stopwatch.StartNew();
    bool previewWall,objects;
    double wallTime,lastTime;
    Bitmap atlas;
    string atlasKey;
    int WallCount{get{return cfg.wallCount<0?cfg.amount:cfg.wallCount;}}
    int WallSize{get{return cfg.wallSize<0?cfg.dot:cfg.wallSize;}}
    int WallSpeed{get{return cfg.wallSpeed<0?cfg.speed:cfg.wallSpeed;}}
    Color Tint(int i){return i==0?Mint:Hex(inks[i]);}
    void PickMode(int n){
        if(n==0){cfg.stars=false;return;}
        cfg.wallMode=n;cfg.stars=true;
        if(cfg.through<0)cfg.through=20;
        if(WallCount==0)cfg.wallCount=54;
        if(cfg.wallCount<0)cfg.wallCount=WallCount;
        if(cfg.wallSize<0)cfg.wallSize=WallSize;
        if(cfg.wallSpeed<0)cfg.wallSpeed=WallSpeed;
    }
    void WallSettings(){
        for(int i=0;i<modes.Length;i++){
            int n=i;
            ButtonAt(modes[i],155*(i%2),1+i/2,151,()=>Change(()=>PickMode(n)),(cfg.stars?cfg.wallMode:0)==n);
        }
        Txt("Цвет",left+7,336,14,Sub,site:35);
        for(int k=0;k<inks.Length;k++){
            int i=k,x=left+77+k*36;
            bool over=Hit(x-16,321,32,30,()=>Change(()=>cfg.wallInk=i));
            if(cfg.wallInk==i)Dot(x,337,13,Fg);
            Dot(x,337,11,Card);Dot(x,337,over?10:8,Tint(i));
            if(over)hint=i==0?"Акцент темы":"#"+inks[i];
        }
        Step("Плотность",WallCount,0,180,6,6,v=>cfg.wallCount=v);
        Step("Скорость",WallSpeed,5,150,5,7,v=>cfg.wallSpeed=v);
        Step("Размер",WallSize,1,6,1,8,v=>cfg.wallSize=v);
        Step("Под панелями, %",Math.Max(0,cfg.through),0,70,5,9,v=>cfg.through=v);
        ButtonAt(cfg.wallMove?"Движение вкл.":"На паузе",0,10,151,()=>Change(()=>cfg.wallMove=!cfg.wallMove),cfg.wallMove);
        ButtonAt("За курсором",155,10,151,()=>Change(()=>cfg.wallMouse=!cfg.wallMouse),cfg.wallMouse);
        ButtonAt("Фото на фон…",0,11,151,()=>Picture(0));
        ButtonAt("Убрать фото",155,11,151,()=>Change(()=>cfg.wallpaper=""));
        Step("Яркость фото",cfg.wallStrength,10,100,10,12,v=>cfg.wallStrength=v);
        ButtonAt("Предпросмотр без панелей",0,13,306,()=>previewWall=true,true);
        Txt("Esc или щелчок для возврата",left+154,682,13,Dim,1,site:53);
    }
    void Backdrop(int w,int h){
        int top=previewWall?0:61;PaintPhoto(w,h,top);Particles(w,h,top);
    }
    void PaintPhoto(int w,int h,int top){
        if(cfg.wallpaper!=""){
            Cover(Pic(cfg.wallpaper),new Rectangle(0,top,w,h-top));
            Box(0,top,w,h-top,Color.FromArgb(255*(100-cfg.wallStrength)/100,Bg),Color.Transparent);
        }
    }
    void Particles(int w,int h,int top){
        if(!cfg.stars||WallCount==0)return;
        var state=g.Save();
        g.SetClip(new Rectangle(0,top,w,h-top),CombineMode.Intersect);
        var tint=Tint(cfg.wallInk);
        if(cfg.wallMode==2||cfg.wallMode==3)CodeRain(w,h,tint);
        else Weather(w,h,tint);
        g.Restore(state);
    }
    static double Rand(int n){
        unchecked{
            uint x=(uint)n+0x9e3779b9;
            x=(x^(x>>16))*0x7feb352d;
            x=(x^(x>>15))*0x846ca68b;
            return (x^(x>>16))/4294967296.0;
        }
    }
    static double Wrap(double value,double limit){return value-limit*Math.Floor(value/limit);}
    void Pull(ref float x,ref float y){
        if(!cfg.wallMouse||!cfg.wallMove||cursor.X<0)return;
        float dx=cursor.X-x,dy=cursor.Y-y;
        float factor=1-(dx*dx+dy*dy)/22500f;
        if(factor>0){x+=dx*factor*.52f;y+=dy*factor*.39f;}
    }
    // Pre-render a column of fading glyphs for each symbol. No font allocations per frame.
    void BuildGlyphs(string symbols,int cell,Color tint){
        string key=cell+"-"+tint.ToArgb()+"-"+symbols;
        if(key==atlasKey)return;
        if(atlas!=null)atlas.Dispose();
        atlas=new Bitmap(cell*symbols.Length,cell*12,PixelFormat.Format32bppPArgb);
        string family="Consolas";
        if(symbols==Kana){
            foreach(var name in new[]{"Yu Gothic","MS Gothic","Meiryo","Noto Sans CJK JP","Malgun Gothic","SimSun"}){
                try{using(var f=new FontFamily(name)){family=f.Name;break;}}catch(ArgumentException){}
            }
        }
        using(var a=Graphics.FromImage(atlas))
        using(var font=new Font(family,cell*.79f,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic)){
            fmt.Alignment=fmt.LineAlignment=StringAlignment.Center;
            fmt.FormatFlags|=StringFormatFlags.NoWrap;
            a.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            a.SmoothingMode=SmoothingMode.AntiAlias;
            for(int j=0;j<12;j++){
                Color ink=j==11?Color.FromArgb(255,(tint.R+765)/4,(tint.G+765)/4,(tint.B+765)/4):
                    Color.FromArgb(20+(int)(223*Math.Pow(j/10.0,1.35)),tint);
                using(var brush=new SolidBrush(ink)){
                    for(int i=0;i<symbols.Length;i++){
                        string mark=symbols[i].ToString();
                        float x=(i+.5f)*cell,y=(j+.5f)*cell;
                        if(j>=10){
                            using(var glow=new SolidBrush(Color.FromArgb(j==11?26:9,tint))){
                                for(int step=1;step<=2;step++)for(int d=0;d<8;d++){
                                    float r=cell*step*.059f;
                                    a.DrawString(mark,font,glow,new PointF(x+r*(float)Math.Sin(d*Tau/8),y+r*(float)Math.Cos(d*Tau/8)),fmt);
                                }
                            }
                        }
                        a.DrawString(mark,font,brush,new PointF(x,y),fmt);
                    }
                }
            }
        }
        atlasKey=key;glyphs=null;
    }
    void CodeRain(int w,int h,Color tint){
        string symbols=cfg.wallMode==2?Kana:"01";
        int cell=13+WallSize*4;
        // Use a device-sized atlas. Drawing hundreds of transformed GDI+ subimages
        // forced a per-symbol resampling pass in the older renderer.
        float factor=blitting?scale:g.Transform.Elements[0];
        int unit=(int)Math.Round(cell*factor);
        BuildGlyphs(symbols,unit,tint);
        if(blitting&&glyphs==null)glyphs=CopyPixels(atlas,null);
        if(!blitting)g.ResetTransform();
        int cols=Math.Max(1,w/cell);
        int count=Math.Max(1,Math.Min(cols,(int)Math.Round(WallCount/54.0*cols)));
        double density=Math.Max(0,(WallCount-54)/126.0);
        if(!blitting){
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
        }
        int stride=atlas.Width;
        for(int i=0;i<count;i++){
            int lane=(int)((i+.12+.76*Rand(i+201))*cols/count);
            float x=(w-cols*cell)*.5f+(lane+.5f)*cell;
            int len=(int)((10+Rand(i+8)*17)*(1+1.3*density));
            int cycle=Math.Max(h/cell+1,len+1)+(int)((len*.60+4)*(1-density));
            double fall=wallTime*(3.6+Rand(i+21)*8.8)+Rand(i+101)*cycle;
            int head=(int)fall;
            float subRow=(float)(fall-head);
            int depth=2-(int)(Rand(i+179)*3);
            for(int j=0;j<len;j++){
                int row=(head-j+cycle)%cycle;
                if(row*cell>h)continue;
                float px=x,py=(row+subRow+.5f)*cell;
                Pull(ref px,ref py);
                int seed=unchecked(i*8947+j*313);
                if(j>2&&Rand(seed+71)<.24)seed+=(int)(wallTime*1.8);
                int symbol=(int)(Rand(seed)*symbols.Length);
                int shade=j==0?11:Math.Max(0,10-depth-(j-1)*11/len);
                
                int destX=(int)Math.Round(px*factor-unit*.5f),destY=(int)Math.Round(py*factor-unit*.5f);
                if(blitting){Stamp(destX,destY,symbol,shade,unit,stride,glyphs);continue;}
                g.DrawImage(atlas,new Rectangle(destX,destY,unit,unit),
                    symbol*unit,shade*unit,unit,unit,GraphicsUnit.Pixel);
            }
        }
    }
    void Petal(Color color){
        using(var petal=new GraphicsPath()){
            petal.AddBezier(0,3,-2,1,-2,-2,-.4f,-2.3f);
            petal.AddLine(-.4f,-2.3f,0,-1.6f);
            petal.AddBezier(.4f,-2.3f,2,-2,2,1,0,3);
            using(var brush=new SolidBrush(color))g.FillPath(brush,petal);
        }
    }
    void Weather(int w,int h,Color tint){
        int mode=cfg.wallMode;
        double time=wallTime;
        int count=WallCount*(mode==4?6:mode==6||mode==7?2:3);
        for(int i=0;i<count;i++){
            double a=Rand(17+i*7),b=Rand(11+i*7),c=Rand(23+i*7),d=Rand(5+i*7);
            float x=(float)(a*w),y=(float)(b*h);
            float r=WallSize*(float)(.28+.76*c);
            int alpha=65+(int)(c*165);
            if(mode==4){
                double drop=time*(330+510*c);
                y=(float)Wrap(y+drop,h+60)-30;
                x=(float)Wrap(x-drop*.22+18*Math.Sin(time*.65),w);
                Pull(ref x,ref y);
                if(blitting){Sprite(x,y,0,c);continue;}
                float length=6+r*10;
                Line(x,y,x+length*.22f,y-length,Color.FromArgb(alpha/2,tint),Math.Max(.7f,r*.44f));
                Dot(x,y,r*.29f,Color.FromArgb(alpha,White));
            }else if(mode==5||mode==7){
                y=(float)Wrap(y+time*(23+c*61),h+36)-18;
                double swing=time*(.66+d)+a*27;
                x=(float)Wrap(x+time*(14+c*21)+Math.Sin(swing)*(26+18*d),w+36)-18;
                Pull(ref x,ref y);
                if(blitting){
                    int spin=(int)Wrap(Math.Round((swing*36+52*Math.Cos(swing))/22.5),16);
                    Sprite(x,y,mode==7?spin:(i%3==0?0:1),c);continue;
                }
                if(mode==5){
                    Dot(x,y,r*1.6f,Color.FromArgb(23,tint));
                    Dot(x,y,r,Color.FromArgb(alpha,i%3==0?tint:White));
                }else{
                    var state=g.Save();
                    g.TranslateTransform(x,y);g.RotateTransform((float)(swing*36+52*Math.Cos(swing)));
                    g.ScaleTransform((float)(r*(.6+Math.Abs(Math.Sin(swing))*.9)),r*1.5f);
                    Petal(Color.FromArgb(alpha,i%6==0?White:tint));
                    g.Restore(state);
                }
            }else if(mode==6){
                double wave=time*(.55+d)+i;
                x+=(float)(59*Math.Sin(wave)+15*Math.Cos(1.4*wave));
                y+=(float)(38*Math.Cos(wave*1.21)+22*Math.Sin(wave*.37));
                Pull(ref x,ref y);
                if(blitting){Sprite(x,y,Bound((int)Math.Round(2.5+2.5*Math.Cos(wave*2.8)),0,5),c);continue;}
                alpha=(int)(alpha*(.62+.38*Math.Cos(wave*2.8)));
                for(int k=5;k>=1;k--)Dot(x,y,r*k*1.6f,Color.FromArgb(alpha/(k*4),tint));
                Dot(x,y,r*.87f,Color.FromArgb(alpha,White));
            }else{
                x=(float)Wrap(x+time*(3+c*12),w);
                y=(float)Wrap(y+time*(2+d*6),h);
                Pull(ref x,ref y);
                if(blitting){Sprite(x,y,i%3==0?0:1,c);continue;}
                alpha=(int)(alpha*(.78+.22*Math.Sin(i+time*1.6)));
                Dot(x,y,r*.72f,Color.FromArgb(alpha,i%3==0?tint:White));
                if(c>.92){
                    var glow=Color.FromArgb(alpha/2,tint);
                    Line(x-r*2,y,x+r*2,y,glow);Line(x,y-r*2,x,y+r*2,glow);
                }
            }
        }
    }
}
