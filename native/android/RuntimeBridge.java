package app.voidtracker.local;

import android.content.*;
import android.webkit.JavascriptInterface;
import android.widget.Toast;
import android.util.Base64;
import java.io.*;
import java.net.URL;
import javax.net.ssl.HttpsURLConnection;
import org.json.JSONArray;

// Only fixed font files can be fetched. No user values or arbitrary URLs leave the app.
public final class RuntimeBridge {
    final MainActivity owner;
    final JSONArray fonts;
    RuntimeBridge(MainActivity a,String manifest)throws Exception{owner=a;fonts=new JSONArray(manifest);}
    File file(int id){return new File(owner.getFilesDir(),"font"+id+".bin");}
    @JavascriptInterface public void requestFont(final int id,final boolean online){
        if(id<2||id>5)return;
        new Thread(new Runnable(){public void run(){
            try{ if(online&&!file(id).isFile())fetch(id); }catch(Exception ignored){}
            owner.runOnUiThread(new Runnable(){public void run(){
                if(!owner.isDestroyed()&&owner.web!=null)owner.web.evaluateJavascript("window.fontResult("+id+")",null);
            }});
        }}).start();
    }
    void fetch(int id)throws Exception{
        URL url=new URL(fonts.getJSONArray(id).getString(1));
        HttpsURLConnection conn=(HttpsURLConnection)url.openConnection();
        conn.setConnectTimeout(10000);conn.setReadTimeout(18000);
        conn.setInstanceFollowRedirects(false);
        File part=File.createTempFile("typeface",".tmp",owner.getFilesDir());
        try{
            if(conn.getResponseCode()!=200)return;
            try(InputStream in=conn.getInputStream();FileOutputStream out=new FileOutputStream(part)){
                byte[] bytes=new byte[16384];int n,total=0;
                while((n=in.read(bytes))!=-1){total+=n;if(total>10000000)return;out.write(bytes,0,n);}
            }
            if(part.length()<1024)return;
            try(DataInputStream in=new DataInputStream(new FileInputStream(part))){
                int tag=in.readInt();if(tag!=0x00010000&&tag!=0x4f54544f)return;
            }
            part.renameTo(file(id));
        }finally{conn.disconnect();part.delete();}
    }
    @JavascriptInterface public String fontBytes(int id){
        if(id<2||id>5||!file(id).isFile())return "";
        try(DataInputStream in=new DataInputStream(new FileInputStream(file(id)))){
            byte[] data=new byte[(int)file(id).length()];in.readFully(data);
            return Base64.encodeToString(data,Base64.NO_WRAP);
        }catch(Exception ex){return "";}
    }
    @JavascriptInterface public boolean pedometer(){return StepService.running;}
    @JavascriptInterface public void steps(final boolean on){
        owner.runOnUiThread(new Runnable(){public void run(){
            Intent service=new Intent(owner,StepService.class);
            if(!on){owner.stopService(service);return;}
            if(android.os.Build.VERSION.SDK_INT>=29 && owner.checkSelfPermission("android.permission.ACTIVITY_RECOGNITION")!=0)
                owner.requestPermissions(new String[]{"android.permission.ACTIVITY_RECOGNITION"},510);
            else owner.startForegroundService(service);
        }});
    }
}