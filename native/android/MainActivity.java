package app.voidtracker.local;

import android.app.Activity;
import android.database.Cursor;
import android.database.sqlite.SQLiteDatabase;
import android.os.Bundle;
import android.content.Intent;
import android.net.Uri;
import android.webkit.*;
import android.widget.TextView;
import java.io.*;
import org.json.*;

public final class MainActivity extends Activity {
    WebView web;
    Store store;
    ValueCallback<Uri[]> pendingPhoto;
    @Override protected void onActivityResult(int request,int result,Intent data){
        super.onActivityResult(request,result,data);
        if(request==197 && pendingPhoto!=null){
            Uri uri=result==RESULT_OK && data!=null ? data.getData():null;
            pendingPhoto.onReceiveValue(uri!=null && "content".equals(uri.getScheme())?new Uri[]{uri}:null);
            pendingPhoto=null;
        }
    }
    private String asset(String file) throws IOException {
        try(InputStream in=getAssets().open(file); ByteArrayOutputStream out=new ByteArrayOutputStream()){
            byte[] buffer=new byte[8192]; int n;
            while((n=in.read(buffer))!=-1) out.write(buffer,0,n);
            return out.toString("UTF-8");
        }
    }
    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        getWindow().setStatusBarColor(0xff090a0d);
        getWindow().setNavigationBarColor(0xff090a0d);
        try {
            store=new Store(openOrCreateDatabase("void.db",MODE_PRIVATE,null),new JSONObject(asset("sql.json")));
            web=new WebView(this);
            web.setBackgroundColor(0xff090a0d);
            WebSettings settings=web.getSettings();
            settings.setJavaScriptEnabled(true);
            settings.setAllowFileAccess(false);
            settings.setAllowContentAccess(true);
            web.setWebChromeClient(new WebChromeClient(){
                @Override public boolean onShowFileChooser(WebView v,ValueCallback<Uri[]> cb,FileChooserParams params){
                    if(pendingPhoto!=null)pendingPhoto.onReceiveValue(null);
                    pendingPhoto=cb;
                    Intent pick=new Intent(Intent.ACTION_OPEN_DOCUMENT);
                    String[] types=params.getAcceptTypes();
                    boolean isFont=types.length>0 && types[0]!=null && !types[0].isEmpty()&&!types[0].startsWith("image");
                    pick.setType(isFont?"*/*":"image/*");
                    pick.addCategory(Intent.CATEGORY_OPENABLE);
                    pick.putExtra(Intent.EXTRA_LOCAL_ONLY,true);
                    try{startActivityForResult(pick,197);}
                    catch(android.content.ActivityNotFoundException ex){pendingPhoto=null;cb.onReceiveValue(null);}
                    return true;
                }
            });
            settings.setBlockNetworkLoads(true);
            settings.setCacheMode(WebSettings.LOAD_NO_CACHE);
            web.setImportantForAutofill(WebView.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
            web.setWebViewClient(new WebViewClient(){
                @Override public boolean shouldOverrideUrlLoading(WebView v,WebResourceRequest r){return true;}
            });
            web.addJavascriptInterface(store,"VoidHost");
            web.addJavascriptInterface(new RuntimeBridge(this,asset("fonts.json")),"VoidRuntime");
            setContentView(web);
            web.loadDataWithBaseURL(null,asset("index.html"),"text/html","UTF-8",null);
        } catch(Exception ex){
            TextView error=new TextView(this);error.setText("Ошибка открытия локальной базы или WebView");
            setContentView(error);
        }
    }
    @Override public void onRequestPermissionsResult(int request,String[] permissions,int[] granted){
        super.onRequestPermissionsResult(request,permissions,granted);
        if(request==510){
            if(granted.length>0&&granted[0]==0)startForegroundService(new Intent(this,StepService.class));
            else android.widget.Toast.makeText(this,"Шагомер отключён. Ручной ввод доступен.",android.widget.Toast.LENGTH_LONG).show();
        }
    }
    @Override public void onBackPressed(){
        if(web==null){finish();return;}
        web.evaluateJavascript("window.voidBack && window.voidBack()",new ValueCallback<String>(){
            public void onReceiveValue(String result){if(!"true".equals(result))moveTaskToBack(true);}
        });
    }
    @Override protected void onDestroy(){
        if(pendingPhoto!=null){pendingPhoto.onReceiveValue(null);pendingPhoto=null;}
        if(web!=null)web.destroy();
        if(store!=null)store.close();
        super.onDestroy();
    }
    public static final class Store {
        final SQLiteDatabase db;
        final JSONObject sql;
        Store(SQLiteDatabase db,JSONObject sql){
            this.db=db;this.sql=sql;db.setForeignKeyConstraintsEnabled(true);
        }
        synchronized void close(){db.close();}
        JSONArray run(JSONArray cmd) throws JSONException {
            String statement=sql.getString(cmd.getString(0));
            String[] args=new String[cmd.length()-1];
            for(int i=0;i<args.length;i++)args[i]=cmd.getString(i+1);
            JSONArray rows=new JSONArray();
            if(statement.startsWith("SELECT")||statement.equals("PRAGMA user_version")){
                try(Cursor c=db.rawQuery(statement,args)){
                    while(c.moveToNext()){
                        JSONObject row=new JSONObject();
                        for(int i=0;i<c.getColumnCount();i++){
                            Object v=c.isNull(i)?JSONObject.NULL:c.getType(i)==Cursor.FIELD_TYPE_INTEGER?
                                Long.valueOf(c.getLong(i)):c.getString(i);
                            row.put(c.getColumnName(i),v);
                        }
                        rows.put(row);
                    }
                }
            }else db.execSQL(statement,args);
            return rows;
        }
        @JavascriptInterface public synchronized String call(String data){
            int id=0;
            try{
                JSONObject msg=new JSONObject(data);
                id=msg.getInt("id");
                JSONArray batch=msg.getJSONArray("batch"),rows=new JSONArray();
                db.beginTransaction();
                try{
                    for(int i=0;i<batch.length();i++)rows.put(run(batch.getJSONArray(i)));
                    db.setTransactionSuccessful();
                }finally{db.endTransaction();}
                return new JSONObject().put("id",id).put("rows",rows).toString();
            }catch(Exception ex){return "{\"id\":"+id+",\"error\":true}";}
        }
    }
}