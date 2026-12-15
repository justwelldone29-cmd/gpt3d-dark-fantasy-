package com.asciilove.gift;

import android.app.Activity;
import android.os.Bundle;
import android.content.Intent;
import android.graphics.*;
import android.view.*;
import android.widget.*;
import java.io.InputStream;
import java.util.Random;

public class MainActivity extends Activity {
    private RoseView rose;
    private static final int PINK=0xffefb4cc;
    private int dp(float n){return Math.round(n*getResources().getDisplayMetrics().density);}
    @Override public void onCreate(Bundle b){
        super.onCreate(b);
        getWindow().setFlags(WindowManager.LayoutParams.FLAG_FULLSCREEN, WindowManager.LayoutParams.FLAG_FULLSCREEN);
        getWindow().setNavigationBarColor(Color.BLACK);
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY);
        showCard();
    }
    private TextView text(String s,int size,int color){
        TextView t=new TextView(this);t.setText(s);t.setTextSize(size);t.setTextColor(color);t.setGravity(Gravity.CENTER);t.setTypeface(Typeface.MONOSPACE);return t;
    }
    private void place(FrameLayout parent,View view,int w,int h,int gravity,int bottom){
        FrameLayout.LayoutParams p=new FrameLayout.LayoutParams(w,h,gravity);p.bottomMargin=dp(bottom);parent.addView(view,p);
    }
    private FrameLayout base(){FrameLayout f=new FrameLayout(this);f.setBackgroundColor(Color.BLACK);return f;}
    private void showCard(){
        FrameLayout f=base();
        LinearLayout l=new LinearLayout(this);l.setOrientation(1);l.setGravity(Gravity.CENTER);l.setPadding(dp(24),dp(24),dp(24),dp(24));
        TextView top=text("[ a little message for you ]",12,0xffae7f96);l.addView(top);
        TextView title=text("Для тебя.",32,PINK);title.setPadding(0,dp(28),0,dp(22));l.addView(title);
        TextView body=text("Среди всех людей\nмне повезло встретить тебя.\n\nСпасибо, что ты есть.\nТы — моё самое тёплое\nсовпадение.",17,0xffe6c6d5);
        body.setLineSpacing(dp(5),1);l.addView(body);
        TextView open=text("[ открыть цветок ]",16,PINK);open.setPadding(dp(18),dp(22),dp(18),dp(22));
        l.addView(open);open.setOnClickListener(new View.OnClickListener(){ public void onClick(View v){ showRose(); }});
        place(f,l,-1,-2,Gravity.CENTER,0);
        setContentView(f);
    }
    private void showRose(){
        FrameLayout f=base();rose=new RoseView();place(f,rose,-1,-1,Gravity.CENTER,0);
        TextView dedication=text("for you <3",19,PINK);place(f,dedication,-1,dp(50),Gravity.BOTTOM,76);
        TextView photo=text("Выбрать фото",15,PINK);place(f,photo,-1,dp(54),Gravity.BOTTOM,4);
        photo.setOnClickListener(new View.OnClickListener(){ public void onClick(View v){ Intent i=new Intent(Intent.ACTION_OPEN_DOCUMENT);i.setType("image/*");i.addCategory(Intent.CATEGORY_OPENABLE);try{startActivityForResult(i,77);}catch(Exception e){Toast.makeText(MainActivity.this,"Галерея недоступна",Toast.LENGTH_SHORT).show();} }});
        TextView back=text("[ открытка ]",11,0xffb889a0);place(f,back,-1,dp(26),Gravity.TOP,0);back.setOnClickListener(new View.OnClickListener(){public void onClick(View v){showCard();}});
        setContentView(f);
        dedication.setAlpha(0f);photo.setAlpha(0f);back.setAlpha(0f);
        dedication.animate().alpha(1f).setStartDelay(2200).setDuration(1000).start();
        photo.animate().alpha(1f).setStartDelay(3400).setDuration(600).start();
        back.animate().alpha(1f).setStartDelay(3400).setDuration(600).start();
    }
    @Override protected void onActivityResult(int request,int result,Intent data){
        super.onActivityResult(request,result,data);
        if(request==77&&result==RESULT_OK&&data!=null&&data.getData()!=null&&rose!=null){
            try{
                BitmapFactory.Options o=new BitmapFactory.Options();o.inJustDecodeBounds=true;
                try(InputStream s=getContentResolver().openInputStream(data.getData())){BitmapFactory.decodeStream(s,null,o);}
                o.inSampleSize=1;while(Math.max(o.outWidth,o.outHeight)/o.inSampleSize>1024)o.inSampleSize*=2;
                o.inJustDecodeBounds=false;
                try(InputStream s=getContentResolver().openInputStream(data.getData())){Bitmap b=BitmapFactory.decodeStream(s,null,o);if(b!=null)rose.setPhoto(b);}
            }catch(Exception | OutOfMemoryError e){Toast.makeText(this,"Не удалось открыть фото",Toast.LENGTH_SHORT).show();}
        }
    }
    class RoseView extends View {
        private final String[] reference = {"000000000000000000000000000000000000000000000000000000000000",
"000000000000000000000000000343444556000000000000000000000000",
"000000000000000008886223343556677688881000000000000000000000",
"000000000000000888822343688832222222285981000000000000000000",
"000000000000078877295889222273844455522288911400000000000000",
"000000000000788822478833688578988888655527767111000000000000",
"000000000058882265588267776678998888866772726556223000000000",
"000000000498222212282777676622228888876677282889628700000000",
"000000000892447777222877621144342788727688888289862788000000",
"000000008837477651446787135554434278282678988838886288000000",
"000000078838655614465652465654342422887178887973888722800000",
"000008588837655224454413545554432311767727778882899862800000",
"000096888825586247664413442344322327566872777889288876280000",
"000888888834587277765143322343322315556742677888288875280000",
"000889888824472877775153322223321214466892677888733223635000",
"000888888724762887766414222222211253567882677989718888716000",
"009899877727882887876514221122211134577772788899287898728700",
"008889877288882887766542121112221123676727788888727778828500",
"088877777288882887765444112001111434666527888889266788156870",
"068887777298872677655341461000011235556728888988267668156840",
"058887772588787266654332116777800114452177888888265778156750",
"088822232888877286654322220118655561615667787788166678257855",
"077488777288876617654432211120000123145556677782566782667837",
"088988733287776551663221110210000011334466678926556781568940",
"008887677388765641775534333233322222221222882266567782678880",
"088977766528762253111544555565554444446678227766667462677880",
"088777676651624555333114556666666665667882677766674452767820",
"088776666776155275446421156666766889621127777777685581167900",
"087776767776277787763545511477778766155677777777755674822200",
"097777777777248871556665665221118411456678777778455249899500",
"087777677788244336776777776656562132446676777784562556898800",
"008776777887724556777777777766665564455558467843425565577880",
"008877788888882457777778877877767467555648828422577777774880",
"000777888888888226777777877777777627775556882242227777728800",
"000077888888888872567788888777676674277774882666662222288900",
"000087889888888887256777767777776777734449926666666677888100",
"000008889888787777722677766788777788998892266666566678890000",
"000000988888887877877227777788999898222227776665667888800000",
"000000889998888877777732119896672222877777676666577798500000",
"000000189998887777777726663283226777777777666666678778000000",
"000000088998888877777726667898277677777777776677778760000000",
"000000088888898887777827668882666777777777777778778000000000",
"000000008898888988787884668892666777877788887687781000000000",
"000000008898888988888873768826677677888888656588800000000000",
"000000000008899988888889788366666778789666567788500000000000",
"000000000000000577755000000005777755666567799885000000000000",
"000000000000000000000000000000000056044600000000000000000000"};
        private final Paint p=new Paint(3);
        private final String glyphs=" .:ox%#&@#";
        private int cols=60,rows=reference.length;
        private int[] values=new int[cols*rows];
        private long start=android.os.SystemClock.uptimeMillis();
        private boolean photo=false;
        RoseView(){
            super(MainActivity.this);
            p.setTypeface(Typeface.MONOSPACE);p.setTextAlign(Paint.Align.CENTER);p.setFakeBoldText(true);
            for(int y=0;y<rows;y++)for(int x=0;x<Math.min(cols,reference[y].length());x++)values[y*cols+x]=Math.max(0,Math.min(9,reference[y].charAt(x)-'0'));
            setContentDescription("ASCII роза. Нажмите для повторного раскрытия.");
            setOnClickListener(new View.OnClickListener(){ public void onClick(View v){start=android.os.SystemClock.uptimeMillis();invalidate();} });
        }
        float smooth(float a){a=Math.max(0,Math.min(1,a));return a*a*(3-2*a);}
        void setPhoto(Bitmap b){
            photo=true;cols=60;rows=Math.max(1,Math.min(90,Math.round(60f*b.getHeight()/b.getWidth()/1.4f)));
            Bitmap scaled=Bitmap.createScaledBitmap(b,cols,rows,true);
            values=new int[cols*rows];
            for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){
                int color=scaled.getPixel(x,y);
                float lum=(.299f*Color.red(color)+.587f*Color.green(color)+.114f*Color.blue(color))/255f;
                values[y*cols+x]=Math.min(9,Math.round(lum*9));
            }
            if(scaled!=b)scaled.recycle();b.recycle();start=android.os.SystemClock.uptimeMillis();invalidate();
        }
        @Override protected void onDraw(Canvas c){
            super.onDraw(c);c.drawColor(Color.BLACK);
            float t=(android.os.SystemClock.uptimeMillis()-start)/1000f;
            if(getWidth()<=0||getHeight()<=0||cols<=0||rows<=0)return;
            float dx=Math.min(getWidth()*.565f/cols,getHeight()*.36f/(rows*1.40f)),dy=dx*1.40f;
            float cx=getWidth()*.49f,cy=getHeight()*.487f;
            p.setTextSize(dx*1.60f);
            float baseline=-(p.ascent()+p.descent())*.5f;
            for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){
                int v=values[y*cols+x];if(v==0)continue;
                float px=(x-(cols-1)/2f)*dx,py=(y-(rows-1)/2f)*dy;
                float r=(float)Math.hypot(px,py)/(cols*dx*.69f);
                float angle=(float)Math.atan2(py,px);
                float reveal=smooth((t-r*2.35f-.13f*(float)Math.sin(angle*5))/1.3f);
                if(reveal<=0)continue;
                float fold=.22f+.78f*reveal, twist=(1-reveal)*.65f;
                float xx=(float)(px*Math.cos(twist)-py*Math.sin(twist))*fold;
                float yy=(float)(px*Math.sin(twist)+py*Math.cos(twist))*fold;
                float shade=(.12f+.88f*v/9f)*(.98f+.02f*(float)Math.sin(t*1.3+x*.3+y*.17));
                p.setColor(Color.rgb((int)(207*shade),(int)(163*shade),(int)(185*shade)));
                p.setAlpha((int)(255*reveal));
                char ch=glyphs.charAt(Math.min(glyphs.length()-1,v));
                if(v>=7)ch="##%@&".charAt((x*13+y*7)%5); 
                c.drawText(String.valueOf(ch),cx+xx,cy+yy+baseline,p);
            }
            if(t<4f && isAttachedToWindow())postInvalidateDelayed(45);
        }
    }
}
