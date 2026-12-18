using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

sealed partial class Desk{
    // Premultiplied pixels. Keep an opaque copy of the dashboard and recompose
    // just the pixels covered by a glyph, in device coordinates.
    int[] front,clean,rainPixels,glyphs,photoPixels;
    Bitmap rainImage;
    GCHandle rainPin;
    bool refreshRain=true,blitting;
    int[] CopyPixels(Bitmap image,int[] buffer){
        int len=image.Width*image.Height;
        if(buffer==null||buffer.Length!=len)buffer=new int[len];
        var info=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try{
            for(int y=0;y<image.Height;y++)Marshal.Copy(IntPtr.Add(info.Scan0,y*info.Stride),buffer,y*image.Width,image.Width);
        }finally{image.UnlockBits(info);}
        return buffer;
    }
    void DropRain(){
        if(rainImage!=null)rainImage.Dispose();
        rainImage=null;
        if(rainPin.IsAllocated)rainPin.Free();
        clean=front=rainPixels=glyphs=photoPixels=null;
        refreshRain=true;
    }
    static int Fade(int color,int weight){
        uint k=(uint)weight;
        return (int)((((uint)color&0xff00ff)*k>>8&0xff00ff)|(((uint)color&0xff00)*k>>8&0xff00));
    }
    void PrepareRain(){
        if(!refreshRain)return;
        if(rainImage==null){
            clean=new int[pixels.Width*pixels.Height];
            rainPixels=new int[clean.Length];
            rainPin=GCHandle.Alloc(rainPixels,GCHandleType.Pinned);
            rainImage=new Bitmap(pixels.Width,pixels.Height,4*pixels.Width,PixelFormat.Format32bppPArgb,rainPin.AddrOfPinnedObject());
        }
        front=CopyPixels(layers[0],front);
        photoPixels=wallpaper==null?null:CopyPixels(wallpaper,photoPixels);
        int bg=Bg.ToArgb();
        for(int j=0;j<front.Length;j++){
            int a=(int)((uint)front[j]>>24);
            clean[j]=(front[j]+Fade(photoPixels==null?bg:photoPixels[j],256-a-(a>>7)))|unchecked((int)0xff000000);
        }
        refreshRain=false;
    }
    void Stamp(int x,int y,int symbol,int shade,int size,int stride,int[] source){
        int w=pixels.Width;
        int x0=Math.Max(0,-x),x1=Math.Min(size,w-x);
        int y0=Math.Max(0,-y),y1=Math.Min(size,pixels.Height-y);
        int src=shade*size*stride+symbol*size;
        int bg=Bg.ToArgb();
        for(int j=y0;j<y1;j++){
            int s=src+j*stride,d=(y+j)*w+x;
            for(int i=x0;i<x1;i++){
                int ink=source[s+i];if(ink==0)continue;
                int above=front[d+i];
                int alpha=(int)((uint)above>>24);
                if(alpha==255)continue;
                int a=(int)((uint)ink>>24);
                int under=ink+Fade(photoPixels==null?bg:photoPixels[d+i],256-a-(a>>7));
                rainPixels[d+i]=(above+Fade(under,256-alpha-(alpha>>7)))|unchecked((int)0xff000000);
            }
        }
    }
    // Weather sprites are only rerasterized when scale, palette or size changes.
    string spriteKey;
    int[] spritePixels;
    int side,variants;
    void PrepareSprites(Color tint){
        int mode=cfg.wallMode;
        string key=mode+"."+WallSize+"."+scale+"."+tint.ToArgb()+"."+White.ToArgb();
        if(key==spriteKey)return;
        float span=mode==4?12+WallSize*11:mode==6?WallSize*14:mode==7?WallSize*10:WallSize*5;
        side=Math.Max(8,(int)Math.Ceiling(span*scale)+4);
        variants=mode==7?16:mode==6?6:2;
        using(var sheet=new Bitmap(side*variants,side*8,PixelFormat.Format32bppPArgb)){
            var target=g;
            using(var canvas=Graphics.FromImage(sheet)){
                g=canvas;g.SmoothingMode=SmoothingMode.AntiAlias;
                for(int j=0;j<8;j++)for(int i=0;i<variants;i++){
                    float r=WallSize*(.28f+.76f*j/7f);
                    int alpha=65+j*23;
                    var s=g.Save();
                    g.TranslateTransform((i+.5f)*side,(j+.5f)*side);
                    g.ScaleTransform(scale,scale);
                    if(mode==4){
                        float length=6+r*10;
                        Line(-length*.11f,length*.5f,length*.11f,-length*.5f,Color.FromArgb(alpha/2,tint),Math.Max(.7f,r*.44f));
                        Dot(-length*.11f,length*.5f,r*.29f,Color.FromArgb(alpha,White));
                    }else if(mode==5){
                        Dot(0,0,r*1.6f,Color.FromArgb(23,tint));Dot(0,0,r,Color.FromArgb(alpha,i==0?tint:White));
                    }else if(mode==6){
                        alpha=(int)(alpha*(.25+i*.15));
                        for(int n=6;n>=1;n--)Dot(0,0,r*n,Color.FromArgb(alpha/(n*3),tint));
                        Dot(0,0,r*.87f,Color.FromArgb(alpha,White));
                    }else if(mode==7){
                        g.RotateTransform(i*22.5f);g.ScaleTransform(1.4f*r,1.5f*r);
                        Petal(Color.FromArgb(alpha,tint));
                    }else{
                        Dot(0,0,r*.72f,Color.FromArgb(alpha,i==0?tint:White));
                        if(j==7){
                            Line(-2*r,0,2*r,0,Color.FromArgb(alpha/2,tint));
                            Line(0,-2*r,0,2*r,Color.FromArgb(alpha/2,tint));
                        }
                    }
                    g.Restore(s);
                }
            }
            g=target;spritePixels=CopyPixels(sheet,null);
        }
        spriteKey=key;
    }
    void Sprite(float x,float y,int variant,double size){
        Stamp((int)Math.Round(x*scale-side*.5f),(int)Math.Round(y*scale-side*.5f),variant,
            Bound((int)Math.Round(size*7),0,7),side,side*variants,spritePixels);
    }
    bool FastRain(int w,int h){
        if(!cfg.stars||WallCount==0||legacy!=null||
           pixels.Width*(long)pixels.Height>4600000){
            if(rainImage!=null)DropRain();
            return false;
        }
        PrepareRain();
        Array.Copy(clean,rainPixels,clean.Length);
        blitting=true;
        try{
            var tint=Tint(cfg.wallInk);
            if(cfg.wallMode==2||cfg.wallMode==3)CodeRain(w,h,tint);
            else {PrepareSprites(tint);Weather(w,h,tint);}
        }finally{blitting=false;}
        g.CompositingMode=CompositingMode.SourceCopy;
        g.DrawImageUnscaled(rainImage,0,0);
        g.CompositingMode=CompositingMode.SourceOver;
        return true;
    }
}
