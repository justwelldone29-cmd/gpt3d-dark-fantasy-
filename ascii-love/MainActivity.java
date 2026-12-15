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
        l.addView(open);open.setOnClickListener(v->{open.setEnabled(false);l.animate().alpha(0f).translationY(-dp(12)).setDuration(380).withEndAction(()->showRose()).start();});
        place(f,l,-1,-2,Gravity.CENTER,0);
        setContentView(f);
    }
    private void showRose(){
        FrameLayout f=base();rose=new RoseView();place(f,rose,-1,-1,Gravity.CENTER,0);
        TextView dedication=text("for you <3",19,PINK);place(f,dedication,-1,dp(50),Gravity.BOTTOM,94);
        TextView photo=text("Выбрать фото",15,PINK);place(f,photo,-1,dp(54),Gravity.BOTTOM,32);
        photo.setOnClickListener(v->{Intent i=new Intent(Intent.ACTION_OPEN_DOCUMENT);i.setType("image/*");i.addCategory(Intent.CATEGORY_OPENABLE);try{startActivityForResult(i,77);}catch(Exception e){Toast.makeText(this,"Галерея недоступна",Toast.LENGTH_SHORT).show();}});
        TextView back=text("[ открытка ]",11,0xffb889a0);place(f,back,-1,dp(32),Gravity.BOTTOM,3);back.setOnClickListener(v->showCard());
        setContentView(f);
        dedication.setAlpha(0f);photo.setAlpha(0f);back.setAlpha(0f);
        dedication.animate().alpha(1f).setStartDelay(2200).setDuration(1000).start();
        photo.animate().alpha(1f).setStartDelay(3400).setDuration(600).start();
        back.animate().alpha(1f).setStartDelay(3400).setDuration(600).start();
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
        private final Paint p=new Paint(3), q=new Paint(3);
        private final String glyphs=":;ox%#&@";
        private final int N=61;
        private final Bitmap canvasBitmap=Bitmap.createBitmap(366,366,Bitmap.Config.ARGB_8888);
        private final Bitmap small=Bitmap.createBitmap(N,N,Bitmap.Config.ARGB_8888);
        private final Canvas petals=new Canvas(canvasBitmap), sampler=new Canvas(small);
        private final Rect smallRect=new Rect(0,0,N,N);
        private final Paint filter=new Paint(Paint.FILTER_BITMAP_FLAG);
        private final int[] pixels=new int[N*N];
        private final String[] symbols=new String[glyphs.length()];
        private long start=android.os.SystemClock.uptimeMillis();
        private boolean photo=false, finished=false;
        RoseView(){
            super(MainActivity.this);
            p.setTypeface(Typeface.MONOSPACE);p.setTextAlign(Paint.Align.CENTER);p.setFakeBoldText(true);
            for(int i=0;i<symbols.length;i++)symbols[i]=String.valueOf(glyphs.charAt(i));
            setContentDescription("Раскрывающаяся роза. Нажмите, чтобы повторить.");
            setOnClickListener(v->{if(!photo){start=android.os.SystemClock.uptimeMillis();finished=false;invalidate();}});
        }
        float clamp(float a){return Math.max(0,Math.min(1,a));}
        float ease(float a){a=clamp(a);return a*a*(3-2*a);}
        void makeRose(float time){
            petals.drawColor(Color.BLACK);
            petals.save();petals.translate(183,183);
            // Each petal unfolds independently, from the inner bud to the outer rim.
            // Broad curled lips and asymmetrical overlapping layers create a rose, not a rosette of radial spokes.
            float[] lengths={156,137,111,85,62,43,26};
            int[] counts={5,5,5,4,4,3,2};
            for(int ring=0;ring<lengths.length;ring++){
                float delay=(lengths.length-1-ring)*.34f;
                for(int i=0;i<counts[ring];i++){
                    float a=ease((time-delay-i*.085f)/1.55f);
                    if(a<=.001f)continue;
                    float R=lengths[ring];
                    float L=R*(.15f+.85f*a);
                    float W=R*(.16f+.53f*a);
                    float angle=360f*i/counts[ring]+ring*42f+(i%2==0?7:-9)+(1-a)*36;
                    petals.save();petals.rotate(angle);
                    // The lip is offset and folds back; the dark base is covered by the following layers.
                    Path shape=new Path();
                    shape.moveTo(-W*.18f,L*.13f);
                    shape.cubicTo(-W*.82f,-L*.03f,-W*1.23f,-L*.49f,-W*.98f,-L*.77f);
                    shape.cubicTo(-W*.74f,-L*1.01f,-W*.24f,-L*1.08f,W*.17f,-L*.99f);
                    shape.cubicTo(W*.60f,-L*1.14f,W*1.14f,-L*.91f,W*1.12f,-L*.60f);
                    shape.cubicTo(W*1.08f,-L*.23f,W*.43f,L*.15f,-W*.18f,L*.13f);
                    shape.close();
                    q.setStyle(Paint.Style.FILL);q.setAlpha(255);
                    q.setShader(new LinearGradient(-W*.48f,-L*.97f,W*.32f,L*.09f,
                        new int[]{0xffffeeee,0xfff0a0b3,0xff8a435e,0xff3f1e32,0xff140910},
                        new float[]{0f,.19f,.43f,.74f,1f},Shader.TileMode.CLAMP));
                    petals.drawPath(shape,q);q.setShader(null);
                    petals.save();petals.clipPath(shape);
                    Path curl=new Path();curl.moveTo(-W*.96f,-L*.73f);
                    curl.cubicTo(-W*.58f,-L*1.05f,-W*.18f,-L*.86f,W*.18f,-L*.91f);
                    curl.cubicTo(W*.62f,-L*1.03f,W*.91f,-L*.81f,W*1.10f,-L*.60f);
                    q.setStyle(Paint.Style.STROKE);q.setStrokeCap(Paint.Cap.ROUND);q.setStrokeWidth(Math.max(2,L*.07f));q.setColor(0xff9d536d);petals.drawPath(curl,q);
                    q.setStrokeWidth(Math.max(1.3f,L*.027f));q.setColor(0xffffd6e0);petals.drawPath(curl,q);
                    petals.restore();petals.restore();
                }
            }
            petals.restore();
            sampler.drawBitmap(canvasBitmap,null,smallRect,filter);small.getPixels(pixels,0,N,0,0,N,N);
        }
        void setPhoto(Bitmap b){
            photo=true;float scale=Math.min(366f/b.getWidth(),366f/b.getHeight());
            int w=Math.round(b.getWidth()*scale),h=Math.round(b.getHeight()*scale);
            petals.drawColor(Color.BLACK);petals.drawBitmap(b,null,new Rect((366-w)/2,(366-h)/2,(366+w)/2,(366+h)/2),filter);
            sampler.drawBitmap(canvasBitmap,null,smallRect,filter);small.getPixels(pixels,0,N,0,0,N,N);
            b.recycle();invalidate();
        }
        @Override protected void onDraw(Canvas c){
            super.onDraw(c);c.drawColor(Color.BLACK);
            float time=(android.os.SystemClock.uptimeMillis()-start)/1000f;
            if(!photo&&!finished){makeRose(Math.min(time,4.1f));if(time>=4.1f)finished=true;}
            float size=Math.min(getWidth()*.86f,getHeight()*.49f);
            float cell=size/N;
            float cx=getWidth()/2f,cy=getHeight()*.44f;
            c.save();c.translate(cx,cy);
            float breathe=1f+(finished&&!photo?.008f*(float)Math.sin(time*1.8f):0);
            c.scale(breathe,breathe);
            p.setTextSize(cell*1.54f);
            float baseline=-(p.ascent()+p.descent())*.5f;
            for(int y=0;y<N;y++)for(int x=0;x<N;x++){
                int color=pixels[y*N+x];
                float lum=(.299f*Color.red(color)+.587f*Color.green(color)+.114f*Color.blue(color))/255f;
                if(lum<.04f)continue;
                float v=(float)Math.pow(lum,.58f);
                int ix=Math.min(glyphs.length()-1,(int)(v*(glyphs.length()-1)));
                float br=.26f+.74f*v;
                if(!photo)br*=.97f+.03f*(float)Math.sin(time*1.5+x*.34+y*.15);
                p.setColor(Color.rgb(Math.min(255,(int)(255*br)),Math.min(255,(int)((140+92*v)*br)),Math.min(255,(int)((178+62*v)*br))));
                c.drawText(symbols[ix],(x-(N-1)/2f)*cell,(y-(N-1)/2f)*cell+baseline,p);
            }
            c.restore();
            if(!photo)postInvalidateDelayed(finished?80:34);
        }
    }
}
