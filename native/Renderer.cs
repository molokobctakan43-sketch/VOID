using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

sealed partial class Desk{
    // A transparent UI layer between consecutive live scenes preserves custom stacking.
    // Only split a layer when a later panel actually covers a moving object.
    sealed class Scene{
        public int id,layer;
        public Rectangle bounds,inner;
        public float factor;
    }
    readonly List<Bitmap> layers=new List<Bitmap>();
    readonly List<Scene> scenes=new List<Scene>();
    Bitmap wallpaper;
    string photoKey;
    int currentLayer;
    bool needsLayer=true,hasScene;
    Size pixels;
    void Repaint(){needsLayer=true;Invalidate();}
    void ReleaseLayers(){
        DropRain();
        foreach(var image in layers)image.Dispose();
        layers.Clear();scenes.Clear();
        if(wallpaper!=null)wallpaper.Dispose();
        wallpaper=null;photoKey=null;
    }
    void SetQuality(Graphics target){
        target.SmoothingMode=SmoothingMode.AntiAlias;
        target.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        target.TextContrast=4;
        target.ScaleTransform(scale,scale);
    }
    void NextLayer(){
        if(currentLayer>=0)g.Dispose();
        currentLayer++;hasScene=false;
        if(currentLayer==layers.Count)layers.Add(new Bitmap(pixels.Width,pixels.Height,PixelFormat.Format32bppPArgb));
        g=Graphics.FromImage(layers[currentLayer]);
        g.Clear(Color.Transparent);SetQuality(g);
    }
    bool CoversScene(Rectangle rect){
        if(!hasScene)return false;
        foreach(var s in scenes)if(s.layer==currentLayer&&s.bounds.IntersectsWith(rect))return true;
        return false;
    }
    void QueueScene(int id,Rectangle rect,Rectangle inner,float factor){
        scenes.Add(new Scene{id=id,bounds=rect,inner=inner,factor=factor,layer=currentLayer});
        hasScene=true;
    }
    void PaintScene(Scene s){
        var b=s.bounds;
        Palette(s.id);mouse=new PointF((cursor.X-b.X)/s.factor,(cursor.Y-b.Y)/s.factor);
        var state=g.Save();
        g.TranslateTransform(b.X,b.Y);g.ScaleTransform(s.factor,s.factor);
        g.SetClip(s.inner,CombineMode.Intersect);
        if(s.id==5)Avatar(s.inner);else Saturn(s.inner);
        g.Restore(state);mouse=cursor;Palette(-1);
    }
    void Rebuild(int w,int h){
        needsLayer=false;refreshRain=true;chartArea=RectangleF.Empty;
        currentLayer=-1;scenes.Clear();targets.Clear();hint="";
        NextLayer();
        try{PaintDesktop(w,h);DrawHint(w);}
        finally{g.Dispose();}
        while(layers.Count>currentLayer+1){
            int n=layers.Count-1;layers[n].Dispose();layers.RemoveAt(n);
        }
    }
    void PreparePhoto(int w,int h){
        if(legacy==null&&cfg.wallpaper!=""){
            string key=cfg.wallpaper+"|"+cfg.wallStrength+"|"+Bg.ToArgb()+"|"+previewWall;
            if(key!=photoKey){
                if(wallpaper!=null)wallpaper.Dispose();
                wallpaper=new Bitmap(pixels.Width,pixels.Height,PixelFormat.Format32bppPArgb);
                var target=g;
                using(var photo=Graphics.FromImage(wallpaper)){
                    g=photo;g.Clear(Bg);SetQuality(g);PaintPhoto(w,h,previewWall?0:61);
                }
                g=target;photoKey=key;
            }
        }else{
            if(wallpaper!=null){wallpaper.Dispose();wallpaper=null;photoKey=null;}
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(items==null||ClientSize.Width<20||ClientSize.Height<20)return;
        if(pixels!=ClientSize){
            ReleaseLayers();pixels=ClientSize;needsLayer=true;
            scale=Math.Min(2.8f,Math.Min(pixels.Width/1140f,pixels.Height/726f));
        }
        int w=(int)(pixels.Width/scale),h=(int)(pixels.Height/scale);
        if(needsLayer)Rebuild(w,h);
        g=e.Graphics;
        var start=g.Save();
        g.ResetTransform();
        PreparePhoto(w,h);
        bool rain=FastRain(w,h);
        if(!rain){
            if(wallpaper!=null)g.DrawImageUnscaled(wallpaper,0,0);
            else using(var brush=new SolidBrush(Bg))g.FillRectangle(brush,e.ClipRectangle);
        }
        if(!rain&&legacy==null&&cfg.stars&&WallCount>0){
            var state=g.Save();SetQuality(g);Particles(w,h,previewWall?0:61);g.Restore(state);
        }
        for(int n=0;n<layers.Count;n++){
            if(!rain||n!=0)g.DrawImageUnscaled(layers[n],0,0);
            foreach(var s in scenes)if(s.layer==n){
                var state=g.Save();SetQuality(g);PaintScene(s);g.Restore(state);
            }
        }
        g.Restore(start);
    }
}
