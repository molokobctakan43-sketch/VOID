using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed partial class Desk{
    Form legacy,panel;
    bool menu;
    int viewW,viewH;
    PointF cursor;
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr a,IntPtr b);
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if(m.Msg==0x02E0&&m.LParam!=IntPtr.Zero){
            int[] r=new int[4];Marshal.Copy(m.LParam,r,0,4);
            if(!cinema&&WindowState==FormWindowState.Normal)Bounds=Rectangle.FromLTRB(r[0],r[1],r[2],r[3]);
            Repaint();return;
        }
        if(m.Msg!=0x84||cinema||WindowState!=FormWindowState.Normal)return;
        var pt=PointToClient(new Point(unchecked((int)m.LParam.ToInt64())));
        int a=pt.X<6?1:pt.X>=ClientSize.Width-6?2:0;
        int b=pt.Y<6?1:pt.Y>=ClientSize.Height-6?2:0;
        if(a+b!=0)m.Result=(IntPtr)(b==1?12+a:b==2?15+a:9+a);
    }
    void Maximize(){
        if(cinema){Full();return;}
        MaximizedBounds=Screen.FromControl(this).WorkingArea;
        WindowState=WindowState==FormWindowState.Normal?FormWindowState.Maximized:FormWindowState.Normal;
    }
    void Full(){
        if(!cinema){
            oldState=WindowState;WindowState=FormWindowState.Normal;oldBounds=Bounds;
            Bounds=Screen.FromControl(this).Bounds;
        }else{Bounds=oldBounds;WindowState=oldState;}
        cinema=!cinema;
    }
    internal void Embed(Form f){
        if(panel!=null)return;
        menu=false;panel=f;if(legacy!=null)legacy.Visible=false;
        f.AutoScaleMode=AutoScaleMode.None;
        float k=Math.Max(1,Math.Min(scale,1.65f));
        if(k>1.04f){
            f.Scale(new SizeF(k,k));f.Font=F(15*k);
            foreach(Control ctl in f.Controls)ctl.Font=F(ctl is TextBox?18*k:15*k);
        }
        f.TopLevel=false;f.FormBorderStyle=FormBorderStyle.None;f.BackColor=Card;f.ForeColor=Fg;
        f.FormClosed+=delegate{panel=null;if(legacy!=null)legacy.Visible=true;Repaint();};
        Controls.Add(f);PlacePages();f.Show();f.BringToFront();f.SelectNextControl(null,true,true,true,false);Repaint();
    }
    void PlacePages(){
        if(panel!=null){
            if(panel.Height>ClientSize.Height-65){panel.AutoScroll=true;panel.Height=ClientSize.Height-65;}
            panel.Location=new Point((ClientSize.Width-panel.Width)/2,(ClientSize.Height-panel.Height+50)/2);
        }
        if(legacy!=null)legacy.Bounds=new Rectangle(5,(int)(63*scale),ClientSize.Width-10,ClientSize.Height-(int)(63*scale)-6);
    }
    void Workspace(){
        if(!SaveNote())return;
        if(legacy!=null){legacy.Close();return;}
        menu=false;expanded=false;
        Mount(Program.WorkspaceForm());
    }
    void Mount(Form page){
        legacy=page;note.Hide();page.TopLevel=false;page.FormBorderStyle=FormBorderStyle.None;
        page.MinimumSize=Size.Empty;Controls.Add(page);PlacePages();
        page.FormClosed+=delegate{
            legacy=null;
            if(IsDisposed||Disposing)return;
            if(Program.fallback&&!(page is Classic)){
                Program.fallback=false;
                BeginInvoke(new Action(()=>Mount(new Classic())));
            }else{today=clock().Date;Reload(true);}
            Repaint();
        };
        page.Show();page.BringToFront();Repaint();
    }
    void Diary(){
        menu=false;expanded=false;
        if(cfg.tiles[7].hide){cfg.tiles[7].hide=false;Persist();}
        cfg.order.Remove(7);cfg.order.Add(7);
        Repaint();Update();note.Focus();
    }
    void Header(int w){
        Box(0,0,w,60,Color.Black,Color.Transparent);
        for(int n=0;n<12;n++){
            float x=(float)Math.Cos(n*Math.PI/6),y=(float)Math.Sin(n*Math.PI/6);
            Line(32+x*4,31+y*4,32+x*15,31+y*15,Fg,2);
        }
        Txt(Program.Resource("name").Trim(),57,30,22,Fg,0,false,true,site:80);
        if(!studio&&legacy==null){
            Chip("☰",116,15,37,()=>menu=!menu,menu);
            Box(168,12,201,38,Card,Hit(168,12,201,38,FindItem)?Sub:Rule,6);
            using(var p=new Pen(Sub,1.3f))g.DrawEllipse(p,181,24,11,11);
            Line(190,33,195,38,Sub,1.5f);Txt("Найти дело",205,31,14,Sub,site:85);Txt("Ctrl K",358,31,12,Dim,2,true,site:85);
            Chip("Сегодня",386,15,86,()=>{menu=false;SetDay(today);offset["task"]=offset["habit"]=0;},chosen==today);
            Chip("Дневник",477,15,86,Diary);
            Chip("Рабочий стол",567,15,121,Workspace);
            Chip("Оформление",694,15,124,Edit);
            Dot(w-279,31,3,Mint);Txt(clock().ToString("dd MMM  HH:mm",Ru),w-266,31,14,Sub,0,true,site:90);
        }else if(studio){
            Txt("Редактор",137,30,18,Sub,site:92);
            Chip("Отменить",264,15,94,Undo);Chip("Повторить",363,15,100,Redo);
            Chip("Свободно",485,15,104,()=>Change(()=>cfg.snap=false),!cfg.snap);
            Chip("По сетке",594,15,96,()=>Change(()=>cfg.snap=true),cfg.snap);
            Chip("Отмена",w-360,15,90,()=>FinishEdit(false));
            Chip("Сохранить",w-265,15,109,()=>FinishEdit(true),true);
        }else{
            Chip("‹  Вернуться в обзор",140,15,192,Workspace,true);
            Txt("Рабочий стол",355,30,17,Sub,site:100);
        }
        for(int i=0;i<3;i++){
            int k=i,x=w-139+43*i;
            if(Hit(x,9,42,41,()=>{if(k==0)WindowState=FormWindowState.Minimized;else if(k==1)Maximize();else Close();}))
                Box(x,9,42,41,k==2?Hex("982833"):Panel2,Color.Transparent,4);
            if(i==0)Line(x+15,31,x+27,31,Fg);
            if(i==1)Box(x+16,25,10,10,Color.Transparent,Fg);
            if(i==2){Line(x+15,24,x+27,36,Fg);Line(x+15,36,x+27,24,Fg);}
        }
        Line(0,60,w,60,Rule);
    }
    void Overlay(int w,int h){
        PlacePages();
        if(menu){
            targets.Clear();Hit(0,0,w,h,()=>menu=false);
            Box(0,61,w,h-61,Color.FromArgb(100,Color.Black),Color.Transparent);
            Box(0,61,265,h-61,Card,Rule);
            Txt("НАВИГАЦИЯ",29,101,14,Mint,0,true,true,site:118);
            string[] label={"Сегодня","Поиск   Ctrl K","Дневник","Рабочий стол","Оформление   Ctrl E","Во весь экран   F11"};
            Action[] act={()=>SetDay(today),FindItem,Diary,Workspace,Edit,Full};
            for(int i=0;i<label.Length;i++){
                int j=i;Chip(label[i],18,132+i*43,226,()=>{menu=false;act[j]();},i==0);
            }
        }
        if(panel!=null){
            targets.Clear();
            Box(0,0,w,h,Color.FromArgb(182,Color.Black),Color.Transparent);
            float x=panel.Left/scale,y=panel.Top/scale,p=panel.Width/scale;
            Box(x-1,y-53,p+2,panel.Height/scale+56,Card,Rule,7);
            Txt(panel.Text,x+16,y-27,17,Fg,0,false,true,p-68,site:130);
            Chip("×",x+p-45,y-42,35,()=>panel.Close());
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);if(scale==0)return;
        PointF prior=cursor;
        cursor=new PointF(e.X/scale,e.Y/scale);
        if(drag>=0){MoveTile(cursor);Repaint();return;}
        var item=targets.LastOrDefault(t=>t.Item1.Contains(cursor));
        Cursor=item!=null?Cursors.Hand:Cursors.Default;
        // A mouse move within an unchanged hit area only affects the live layers.
        if(item!=targets.LastOrDefault(t=>t.Item1.Contains(prior))||
           (chartArea.Contains(cursor)&&ChartSample(cursor.X)!=ChartSample(prior.X)))Repaint();
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(drag<0)cursor=new PointF(-1,-1);Repaint();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(drag>=0){drag=-1;Capture=false;Repaint();}}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)drag=-1;}
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);if(e.Button==MouseButtons.Right&&studio&&panel==null){PickCaption(new PointF(e.X/scale,e.Y/scale));return;}if(e.Button!=MouseButtons.Left||scale==0)return;
        cursor=new PointF(e.X/scale,e.Y/scale);
        var target=targets.LastOrDefault(t=>t.Item1.Contains(cursor));
        if(target==null){
            if(cursor.Y<60&&!cinema&&panel==null){
                if(e.Clicks>1)Maximize();
                else if(WindowState==FormWindowState.Normal){ReleaseCapture();SendMessage(Handle,0xa1,(IntPtr)2,IntPtr.Zero);}
            }
            return;
        }
        if(e.Clicks>1&&!studio)return;
        ActiveControl=null;
        try{target.Item2();}catch(Exception){Notice("Не удалось выполнить действие");}
        if(!IsDisposed)Repaint();
    }
}
