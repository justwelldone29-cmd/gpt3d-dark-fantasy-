package com.asciilove.gift;

import android.app.Activity;
import android.os.Bundle;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.animation.ObjectAnimator;
import android.animation.PropertyValuesHolder;
import android.view.Gravity;
import android.view.View;
import android.widget.*;
import android.content.res.ColorStateList;

public class MainActivity extends Activity {
    private int count=0;
    private TextView message, heart, progress;
    private Button next;
    private final String[] notes={
        "Ты делаешь обычные дни особенными.",
        "Твоя улыбка — мой любимый момент дня.",
        "С тобой даже молчать приятно.",
        "Хочу, чтобы ты улыбалась как можно чаще.",
        "Если день тяжёлый, помни: я рядом.",
        "Из всех случайностей ты — моя любимая.",
        "Просто знай: ты очень дорога мне."
    };
    private int dp(float x){return (int)(x*getResources().getDisplayMetrics().density+.5f);}
    private GradientDrawable bg(int color,int radius){GradientDrawable d=new GradientDrawable();d.setColor(color);d.setCornerRadius(dp(radius));return d;}
    private TextView text(String s,int size,int color){
        TextView t=new TextView(this); t.setText(s);t.setTextSize(size);t.setTextColor(color);t.setGravity(Gravity.CENTER);t.setIncludeFontPadding(true);return t;
    }
    private void add(LinearLayout l,View v,int top){LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);p.topMargin=dp(top);l.addView(v,p);}
    @Override public void onCreate(Bundle b){
        super.onCreate(b);
        getWindow().setStatusBarColor(0xff171021);getWindow().setNavigationBarColor(0xff171021);
        ScrollView scroll=new ScrollView(this);scroll.setFillViewport(true);
        LinearLayout root=new LinearLayout(this);root.setOrientation(1);root.setGravity(Gravity.CENTER);root.setPadding(dp(22),dp(24),dp(22),dp(24));
        root.setBackground(new GradientDrawable(GradientDrawable.Orientation.TL_BR,new int[]{0xff171021,0xff301a35,0xff181121}));
        scroll.addView(root,new ScrollView.LayoutParams(-1,-1));
        TextView label=text("[ PRIVATE MESSAGE / 01 ]",12,0xffdba8c7);label.setTypeface(Typeface.MONOSPACE);add(root,label,0);
        TextView title=text("Для тебя",36,0xffffedf5);title.setTypeface(Typeface.DEFAULT,Typeface.BOLD);add(root,title,18);
        heart=text("  ***     ***  \n *****   ***** \n******* *******\n***************\n ************* \n  ***********  \n   *********   \n    *******    \n     *****     \n      ***      \n       *       ",21,0xffff80b1);
        heart.setTypeface(Typeface.MONOSPACE,Typeface.BOLD);heart.setMaxLines(11);heart.setContentDescription("Сердце");add(root,heart,22);
        ObjectAnimator pulse=ObjectAnimator.ofPropertyValuesHolder(heart,PropertyValuesHolder.ofFloat("scaleX",1f,1.045f,1f),PropertyValuesHolder.ofFloat("scaleY",1f,1.045f,1f));pulse.setDuration(1900);pulse.setRepeatCount(-1);pulse.start();
        message=text("Я сделал это маленькое приложение, чтобы ты улыбнулась.",20,0xffffedf5);message.setMinHeight(dp(112));message.setPadding(dp(16),dp(14),dp(16),dp(14));message.setBackground(bg(0xff39243e,20));add(root,message,18);
        next=new Button(this);next.setText("Открыть сюрприз <3");next.setAllCaps(false);next.setTextSize(17);next.setTextColor(0xff2e1729);next.setBackgroundTintList(ColorStateList.valueOf(0xffffa4c7));next.setMinHeight(dp(54));add(root,next,18);
        progress=text("♡  0 / 7",12,0xffdba8c7);progress.setTypeface(Typeface.MONOSPACE);add(root,progress,8);
        TextView foot=text("made with love  :)",12,0xffb895b0);foot.setTypeface(Typeface.MONOSPACE);add(root,foot,20);
        next.setOnClickListener(v->reveal());heart.setOnClickListener(v->reveal());
        setContentView(scroll);
    }
    private void reveal(){
        if(count==notes.length){count=0;message.setText("Я сделал это маленькое приложение, чтобы ты улыбнулась.");next.setText("Открыть сюрприз <3");}
        else {message.setText(notes[count++]);next.setText(count==notes.length?"Прочитать снова ♡":"Ещё одно признание →");}
        progress.setText("♡  "+count+" / "+notes.length);
        message.setAlpha(.2f);message.animate().alpha(1f).setDuration(350).start();
    }
}
