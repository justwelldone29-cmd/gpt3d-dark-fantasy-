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
        getWindow().setFlags(1024,1024);
        getWindow().setNavigationBarColor(Color.BLACK);
        getWindow().getDecorView().setSystemUiVisibility(5894);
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
        l.addView(open);open.setOnClickListener(v->showRose());
        place(f,l,-1,-2,Gravity.CENTER,0);
        setContentView(f);
    }
    private void showRose(){
        FrameLayout f=base();rose=new RoseView();place(f,rose,-1,-1,Gravity.CENTER,0);
        TextView dedication=text("for you <3",19,PINK);place(f,dedication,-1,dp(50),Gravity.BOTTOM,94);
        TextView photo=text("Выбрать фото",15,PINK);place(f,photo,-1,dp(54),Gravity.BOTTOM,32);
        photo.setOnClickListener(v->{Intent i=new Intent(Intent.ACTION_OPEN_DOCUMENT);i.setType("image/*");i.addCategory(Intent.CATEGORY_OPENABLE);try{startActivityForResult(i,77);}catch(Exception e){Toast.makeText(this,"Галерея недоступна",Toast.LENGTH_SHORT).show();}});
        TextView back=text("[ открытка ]",11,0xff8b6075);place(f,back,-1,dp(32),Gravity.BOTTOM,3);back.setOnClickListener(v->showCard());
        setContentView(f);
    }
    @Override protected void onActivityResult(int request,int result,Intent data){
        super.onActivityResult(request,result,data);
        if(request==77&&result==RESULT_OK&&data!=null&&rose!=null){
            try{
                BitmapFactory.Options o=new BitmapFactory.Options();o.inJustDecodeBounds=true;
                try(InputStream s=getContentResolver().openInputStream(data.getData())){BitmapFactory.decodeStream(s,null,o);}
                o.inSampleSize=1;while(Math.max(o.outWidth,o.outHeight)/o.inSampleSize>1024)o.inSampleSize*=2;
                o.inJustDecodeBounds=false;
                try(InputStream s=getContentResolver().openInputStream(data.getData())){Bitmap b=BitmapFactory.decodeStream(s,null,o);if(b!=null)rose.setPhoto(b);}
            }catch(Exception e){Toast.makeText(this,"Не удалось открыть фото",Toast.LENGTH_SHORT).show();}
        }
    }
    class RoseView extends View {
        private final Paint p=new Paint(3);
        private final String glyphs=" .,:;ox%#@";
        private final int N=51;
        private final float[][] values=new float[N][N];
        private final char[][] chars=new char[N][N];
        private final long start=android.os.SystemClock.uptimeMillis();
        private boolean photo=false;
        RoseView(){super(MainActivity.this);p.setTypeface(Typeface.MONOSPACE);p.setTextAlign(Paint.Align.CENTER);makeRose();}
        void makeRose(){
            Bitmap b=Bitmap.createBitmap(480,480,Bitmap.Config.ARGB_8888);
            Canvas c=new Canvas(b);c.drawColor(Color.BLACK);c.translate(240,240);
            Paint q=new Paint(3);Random r=new Random(31);
            // Overlapping, curved and shaded petals, outer ring to center.
            float[] rings={178,151,119,89,61,35,16};
            int[] num={8,7,6,5,4,3,2};
            for(int ring=0;ring<rings.length;ring++){
                float radius=rings[ring];
                for(int i=0;i<num[ring];i++){
                    float a=(float)(360.0*i/num[ring]+ring*35+8*r.nextDouble());
                    c.save();c.rotate(a);
                    float w=radius*(ring<2?.83f:.92f);
                    Path path=new Path();
                    path.moveTo(-radius*.12f,radius*.14f);
                    path.cubicTo(-w*.8f,-radius*.08f,-w*1.02f,-radius*.68f,-w*.53f,-radius*.91f);
                    path.cubicTo(-w*.17f,-radius*1.16f,w*.64f,-radius*1.04f,w*.86f,-radius*.59f);
                    path.cubicTo(w*1.03f,-radius*.23f,w*.39f,radius*.19f,-radius*.12f,radius*.14f);
                    path.close();
                    q.setStyle(Paint.Style.FILL);
                    q.setShader(new RadialGradient(-w*.16f,-radius*.79f,Math.max(1,radius*.98f),new int[]{0xfff4f4f4,0xffa0a0a0,0xff515151,0xff090909},new float[]{0f,.26f,.57f,1f},Shader.TileMode.CLAMP));
                    c.drawPath(path,q);q.setShader(null);
                    q.setStyle(Paint.Style.STROKE);q.setStrokeWidth(Math.max(1f, radius*.025f));q.setColor(0xffc7c7c7);
                    Path rim=new Path();rim.moveTo(-w*.81f,-radius*.56f);rim.cubicTo(-w*.60f,-radius*1.12f,w*.50f,-radius*1.12f,w*.81f,-radius*.61f);c.drawPath(rim,q);
                    c.restore();
                }
            }
            q.setStyle(Paint.Style.FILL);q.setShader(new RadialGradient(0,-5,18,new int[]{0xff141414,0xff707070,0xff161616},null,Shader.TileMode.CLAMP));c.drawCircle(0,0,18,q);q.setShader(null);
            sample(b);b.recycle();
        }
        void setPhoto(Bitmap b){photo=true;sample(b);b.recycle();invalidate();}
        void sample(Bitmap b){
            Bitmap scaled=Bitmap.createScaledBitmap(b,N,N,true);
            Random r=new Random(91);
            for(int y=0;y<N;y++)for(int x=0;x<N;x++){
                int color=scaled.getPixel(x,y);
                float lum=(.299f*Color.red(color)+.587f*Color.green(color)+.114f*Color.blue(color))/255f;
                lum*=Color.alpha(color)/255f;
                values[y][x]=lum<.065f?0:lum;
                int index=Math.max(1,Math.min(glyphs.length()-1,(int)(lum*(glyphs.length()-1)+r.nextFloat()*.8f)));
                chars[y][x]=glyphs.charAt(index);
            }
            if(scaled!=b)scaled.recycle();
        }
        @Override protected void onDraw(Canvas c){
            super.onDraw(c);c.drawColor(Color.BLACK);
            float time=(android.os.SystemClock.uptimeMillis()-start)/1000f;
            float size=Math.min(getWidth()*.66f,getHeight()*.45f);
            float cell=size/N;
            float cx=getWidth()/2f,cy=getHeight()*.45f;
            float scale=1f+.018f*(float)Math.sin(time*1.65f);
            c.save();c.translate(cx,cy);c.scale(scale,scale);
            p.setTextSize(cell*1.12f);
            float baseline=-(p.ascent()+p.descent())*.5f;
            for(int y=0;y<N;y++)for(int x=0;x<N;x++){
                float v=values[y][x];if(v<=0)continue;
                float shimmer=.94f+.06f*(float)Math.sin(time*1.7+x*.39+y*.18);
                float br=(.16f+.84f*(float)Math.pow(v,.65))*shimmer;
                p.setColor(Color.rgb(Math.min(255,(int)(246*br)),Math.min(255,(int)(165*br)),Math.min(255,(int)(200*br))));
                c.drawText(String.valueOf(chars[y][x]),(x-(N-1)/2f)*cell,(y-(N-1)/2f)*cell+baseline,p);
            }
            c.restore();postInvalidateDelayed(65);
        }
    }
}
