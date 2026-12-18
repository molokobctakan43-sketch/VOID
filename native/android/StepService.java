package app.voidtracker.local;
import android.app.*;
import android.content.Intent;
import android.database.Cursor;
import android.database.sqlite.SQLiteDatabase;
import android.hardware.*;
import android.os.IBinder;
import android.widget.Toast;
import java.text.SimpleDateFormat;
import java.util.*;

public final class StepService extends Service implements SensorEventListener {
    static volatile boolean running;
    SensorManager sensors;
    SQLiteDatabase db;
    int previous=-1;
    public IBinder onBind(Intent i){return null;}
    @Override public void onCreate(){
        super.onCreate();
        String channel="void_steps";
        NotificationManager manager=getSystemService(NotificationManager.class);
        manager.createNotificationChannel(new NotificationChannel(channel,"Шагомер",NotificationManager.IMPORTANCE_LOW));
        PendingIntent open=PendingIntent.getActivity(this,1,new Intent(this,MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP),PendingIntent.FLAG_IMMUTABLE);
        PendingIntent stop=PendingIntent.getService(this,2,new Intent(this,StepService.class).setAction("stop"),PendingIntent.FLAG_IMMUTABLE);
        try{
            startForeground(12,new Notification.Builder(this,channel).setSmallIcon(android.R.drawable.ic_menu_compass)
                .setContentTitle("VOID · Шагомер").setContentText("Идёт подсчёт шагов").setContentIntent(open)
                .setOngoing(true).addAction(new Notification.Action.Builder(null,"Остановить",stop).build()).build());
            sensors=getSystemService(SensorManager.class);
            Sensor sensor=sensors.getDefaultSensor(Sensor.TYPE_STEP_COUNTER);
            if(sensor==null||!sensors.registerListener(this,sensor,SensorManager.SENSOR_DELAY_NORMAL))throw new IllegalStateException();
            db=openOrCreateDatabase("void.db",MODE_PRIVATE,null);
            running=true;
        }catch(Exception ignored){
            Toast.makeText(this,"Нет доступа к датчику шагов",Toast.LENGTH_LONG).show();stopSelf();
        }
    }
    @Override public int onStartCommand(Intent i,int flags,int id){
        if(i!=null&&"stop".equals(i.getAction()))stopSelf();
        return START_NOT_STICKY;
    }
    @Override public void onSensorChanged(SensorEvent e){
        if(!running)return;
        final int current=Math.round(e.values[0]);
        int delta=previous<0||current<previous?0:current-previous;
        long ms=System.currentTimeMillis()-(android.os.SystemClock.elapsedRealtimeNanos()-e.timestamp)/1000000;
        String day=new SimpleDateFormat("yyyy-MM-dd",Locale.US).format(new Date(ms));
        try{
            db.beginTransaction();
            try{
                db.execSQL("INSERT OR IGNORE INTO wellbeing(day,steps) VALUES(?,0)",new Object[]{day});
                db.execSQL("UPDATE wellbeing SET steps=coalesce(steps,0)+? WHERE day=?",new Object[]{delta,day});
                db.setTransactionSuccessful();
            }finally{db.endTransaction();}
            previous=current;
        }catch(Exception ignored){stopSelf();}
    }
    @Override public void onAccuracyChanged(Sensor sensor,int accuracy){}
    @Override public void onDestroy(){
        running=false;if(sensors!=null)sensors.unregisterListener(this);if(db!=null)db.close();
        stopForeground(STOP_FOREGROUND_REMOVE);super.onDestroy();
    }
}