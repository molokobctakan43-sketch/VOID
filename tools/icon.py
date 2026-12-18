"""Rasterize the original orbit mark for both platform launchers."""
from pathlib import Path
from PIL import Image, ImageDraw
import math

def make(out):
    root=Path(__file__).resolve().parents[1]
    res=root/"native/android/res"
    res.mkdir(exist_ok=True)
    def save(image,folder,name,size):
        path=res/folder
        path.mkdir(exist_ok=True)
        image.resize((size,size),Image.Resampling.LANCZOS).save(path/name)
    n=1024
    dark=(14,15,26)
    mark=Image.new("RGBA",(n,n))
    g=ImageDraw.Draw(mark)
    def ellipse(r,fill):g.ellipse((512-r,512-r,512+r,512+r),fill=fill)
    def ring(front):
        for k in range(3):
            points=[]
            for i in range(501):
                t=math.pi*(i/500+(0 if front else 1))
                a=(479-k*6)*math.cos(t)
                b=(103-k*7)*math.sin(t)
                points.append((512+.864*a+.504*b,512-.504*a+.864*b))
            g.line(points,fill=[(161,143,241),(196,186,255),(239,236,255)][k],width=[40,29,17][k])
    ring(False)
    ellipse(300,(191,179,255))
    ellipse(255,dark)
    for y in range(-238,241,17):
        for x in range(-238,240,17):
            if x*x+y*y<244**2 and x*.55+y<40:
                s=max(0,(-.55*x-y+5)*.027)
                g.ellipse((512+x-s,512+y-s,512+x+s,512+y+s),fill=(164,148,226))
    ring(True)
    for x,y,r in [(260,187,93),(798,795,76),(853,710,27)]:
        g.polygon([(x,y-r),(x+r*.23,y-r*.23),(x+r,y),(x+r*.23,y+r*.23),(x,y+r),
                   (x-r*.23,y+r*.23),(x-r,y),(x-r*.23,y-r*.23)],fill=(240,237,255))
    bg=Image.new("RGBA",(n,n))
    d=ImageDraw.Draw(bg)
    d.rounded_rectangle((12,12,1012,1012),radius=244,fill=dark,outline=(74,68,104),width=15)
    bg.alpha_composite(mark.resize((960,960),Image.Resampling.LANCZOS),(32,32))
    bg.resize((256,256),Image.Resampling.LANCZOS).save(out/"mark.png")
    bg.save(out/"void.ico",sizes=[(i,i) for i in (16,24,32,48,64,128,256)])
    adaptive=Image.new("RGBA",(1536,1536))
    adaptive.alpha_composite(mark,(256,256))
    for density,m in [('mdpi',1),('hdpi',1.5),('xhdpi',2),('xxhdpi',3),('xxxhdpi',4)]:
        save(bg,'mipmap-'+density,'ic_void.png',int(48*m))
        save(adaptive,'drawable-'+density,'orbit.png',int(108*m))
    (res/'values').mkdir(exist_ok=True)
    (res/'values/colors.xml').write_text('<resources><color name="night">#0e0f1a</color></resources>')
    path=res/'mipmap-anydpi-v26'
    path.mkdir(exist_ok=True)
    (path/'ic_void.xml').write_text('<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android"><background android:drawable="@color/night"/><foreground android:drawable="@drawable/orbit"/></adaptive-icon>')
