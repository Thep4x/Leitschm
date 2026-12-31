using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Leitschm {
static class Glyph {
    // 16x16 integer-grid polygons stored as flat x,y byte pairs: Star(36), Cursor(7).
    static readonly byte[] Shapes={
        7,1,9,1,9,3,10,3,10,5,15,5,15,7,14,7,14,8,13,8,13,9,12,9,12,11,13,11,13,15,11,15,11,14,9,14,9,13,7,13,7,14,5,14,5,15,3,15,3,11,4,11,4,9,3,9,3,8,2,8,2,7,1,7,1,5,6,5,6,3,7,3,
        2,1,2,14,5,11,7,15,10,14,8,10,13,10
    };
    static int scaledSize;
    static Point[] scaledStar,scaledCursor;
    static Point[] Scale(int offset,int count,int sz){
        var dst=new Point[count];
        for(int i=0;i<count;i++)dst[i]=new Point((Shapes[offset+i*2]*sz+8)/16,(Shapes[offset+i*2+1]*sz+8)/16);
        return dst;
    }
    static void EnsureScaled(int sz){
        if(scaledSize==sz)return;
        scaledSize=sz;
        scaledStar=Scale(0,36,sz);scaledCursor=Scale(72,7,sz);
    }
    public static void Draw(Graphics g,Rectangle r,bool favorite,bool on,bool inverse){
        int sz=Classic.U(15),x=r.X+(r.Width-sz)/2,y=r.Y+(r.Height-sz)/2;
        EnsureScaled(sz);
        var pts=favorite?scaledStar:scaledCursor;
        g.TranslateTransform(x,y);
        try{
            g.FillPolygon(favorite?(on?Brushes.Gold:inverse?Brushes.Navy:Brushes.White):(on?Brushes.Navy:Brushes.White),pts);
            g.DrawPolygon(inverse&&!on?Pens.White:favorite&&!on?Pens.Gray:Pens.Black,pts);
            if(!favorite){
                var pen=on?Pens.Navy:Pens.Gray;
                g.DrawLine(pen,sz*7/16,sz/8,sz*13/16,sz/8);
                g.DrawLine(pen,sz*14/16,sz/8,sz*14/16,sz/2);
            }
        }finally{g.TranslateTransform(-x,-y);}
    }
}
class FilterButton:Button {
    public bool Active;
    public int NaturalWidth;
    public FilterButton(){
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.FillRectangle(Active?Brushes.Navy:Brushes.Silver,ClientRectangle);
        Classic.Frame(g,ClientRectangle,Active);
        TextRenderer.DrawText(g,Text,Font,Rectangle.Inflate(ClientRectangle,-Classic.U(3),-Classic.U(1)),Active?Color.White:Color.Black,
            TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
    }
}
class QuickSplitter:Control {
    bool hovered,dragging;
    public QuickSplitter(){
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);
        Cursor=Cursors.SizeNS;BackColor=Classic.Silver;TabStop=false;
    }
    public bool Dragging {
        get{return dragging;}
        set{if(dragging!=value){dragging=value;Invalidate();}}
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.Clear(Classic.Silver);
        int w=Math.Min(Classic.U(42),Math.Max(Classic.U(16),Width/4));
        int x=(Width-w)/2,y=Height/2;
        g.DrawLine(dragging||hovered?Pens.Navy:Pens.Gray,x,y-1,x+w,y-1);
        g.DrawLine(Pens.White,x,y,x+w,y);
    }
}
class PinDialog:Classic {
    public List<string> Result;
    readonly string[] keys;
    readonly CheckedListBox ls;
    readonly Label count;
    public PinDialog(string[] choices,List<string> selected):base(T.S("快捷常驻标签"),304,356){
        var choiceSet=new HashSet<string>(choices);
        var ordered=new List<string>(choices.Length);
        var added=new HashSet<string>();
        for(int i=0;i<selected.Count;i++){string k=selected[i];if(choiceSet.Contains(k)&&added.Add(k))ordered.Add(k);}
        for(int i=0;i<choices.Length;i++){string k=choices[i];if(added.Add(k))ordered.Add(k);}
        keys=ordered.ToArray();
        ls=Put(new CheckedListBox{CheckOnClick=true,IntegralHeight=false},12,39,280,260);
        for(int i=0;i<keys.Length;i++){
            string k=keys[i];bool first=k[0]=='1';string label=first?k.Substring(1):T.DisplayTag(k.Substring(1));
            ls.Items.Add((first?T.S("一级    "):T.S("二级    "))+label,selected.Contains(k));
        }
        count=Lab(ls.CheckedItems.Count+" / 10",14,312,80,28);
        ls.ItemCheck+=OnItemCheck;
        Btn(T.S("确定"),122,312,82,28,Accept);
        Btn(T.S("取消"),210,312,82,28,OnCloseClick);
    }
    void OnItemCheck(object o,ItemCheckEventArgs e){
        if(e.NewValue==CheckState.Checked&&ls.CheckedItems.Count>=10)e.NewValue=CheckState.Unchecked;
        count.Text=(ls.CheckedItems.Count+(e.NewValue==e.CurrentValue?0:e.NewValue==CheckState.Checked?1:-1))+" / 10";
    }
    void Accept(object s,EventArgs e){
        Result=new List<string>(Math.Min(10,ls.CheckedIndices.Count));
        for(int i=0;i<ls.CheckedIndices.Count&&Result.Count<10;i++)Result.Add(keys[ls.CheckedIndices[i]]);
        DialogResult=DialogResult.OK;
    }
}
public partial class Window {
    Panel strip;
    Button choose,starButton;
    string[] Choices(){
        var all=AllTags;
        // Groups and AllTags are unique within each level. AllTags excludes ComboTag.
        var choices=new string[db.Groups.Count+all.Length+1];
        int n=0;
        for(int i=0;i<db.Groups.Count;i++)choices[n++]="1"+db.Groups[i];
        choices[n++]="2"+Library.ComboTag;
        foreach(string tag in all)choices[n++]="2"+tag;
        return choices;
    }
    void EditPins(){
        using(var d=new PinDialog(Choices(),db.Pins)){
            if(OpenDialog(d)!=DialogResult.OK)return;
            bool wasDirty=dirty;var oldPins=db.Pins;
            db.Pins=d.Result;
            if(!Persist()){db.Pins=oldPins;dirty=wasDirty;return;}
            RebuildStrip();
        }
    }
    void RebuildStrip(){
        strip.SuspendLayout();
        try{
            while(strip.Controls.Count>0){
                var c=strip.Controls[0];
                tips.SetToolTip(c,null);
                c.Dispose();
            }
            var valid=new HashSet<string>(Choices());
            for(int i=0;i<db.Pins.Count;i++){
                string k=db.Pins[i];
                if(!valid.Contains(k))continue;
                string name=k.Substring(1);bool first=k[0]=='1';string label=first?name:T.DisplayTag(name);
                var b=new FilterButton{Text=label,Tag=k,UseMnemonic=false,AutoEllipsis=true,TabStop=false};
                new BackgroundClick(b);
                b.NaturalWidth=TextRenderer.MeasureText(label,Font).Width+U(12);
                tips.SetToolTip(b,(first?T.S("一级 · "):T.S("二级 · "))+label);
                b.Click+=OnFilterButtonClick;
                strip.Controls.Add(b);
            }
        }finally{strip.ResumeLayout(false);}
        StyleStrip();LayoutStrip();
    }
    void OnFilterButtonClick(object s,EventArgs e){
        string k=(string)((Control)s).Tag;
        bool first=k[0]=='1';string name=k.Substring(1);
        var box=first?groups:tags;
        var set=first?firstFilters:secondFilters;
        if(!set.Remove(name))set.Add(name);
        busy=true;SyncBox(box,set,!first);busy=false;RefreshList(null);
    }
    void StyleStrip(){
        foreach(FilterButton b in strip.Controls){
            string key=(string)b.Tag;
            bool active=(key[0]=='1'?firstFilters:secondFilters).Contains(key.Substring(1));
            if(b.Active!=active){b.Active=active;b.Invalidate();}
        }
    }
    readonly HashSet<string> firstFilters=new HashSet<string>();
    readonly HashSet<string> secondFilters=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static int FindBoxIndex(ComboBox box,string value,bool ignoreCase){
        var cmp=ignoreCase?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
        for(int i=1;i<box.Items.Count;i++){
            if(String.Equals((string)box.Items[i],value,cmp))return i;
        }
        return -1;
    }
    void SyncBox(ComboBox box,HashSet<string> set,bool ignoreCase){
        if(set.Count>0){
            List<string> drop=null;
            foreach(string t in set)if(FindBoxIndex(box,t,ignoreCase)<1){if(drop==null)drop=new List<string>();drop.Add(t);}
            if(drop!=null)for(int i=0;i<drop.Count;i++)set.Remove(drop[i]);
        }
        string first=null;
        if(set.Count>0)foreach(string t in set){first=t;break;}
        box.SelectedIndex=first==null?0:FindBoxIndex(box,first,ignoreCase);
        box.Invalidate();
    }
    void InitFilter(ComboBox box,HashSet<string> set){
        box.Tag=set;
        box.DrawMode=DrawMode.OwnerDrawFixed;box.ItemHeight=U(16);
        box.DrawItem+=OnFilterDrawItem;
        box.SelectedIndexChanged+=OnFilterSelectedIndexChanged;
        box.SelectionChangeCommitted+=OnFilterCommitted;
    }
    void OnFilterDrawItem(object sender,DrawItemEventArgs e){
        var box=(ComboBox)sender;var set=(HashSet<string>)box.Tag;
        bool field=(e.State&DrawItemState.ComboBoxEdit)!=0;
        string raw=e.Index<0||e.Index>=box.Items.Count?null:box.Items[e.Index].ToString();
        string title=e.Index<=0||raw==null?T.S("所有"):(box==tags&&e.Index==1?T.S(Library.ComboTag):raw);
        bool on=field?set.Count>0:(e.State&DrawItemState.Selected)!=0;
        if(field&&set.Count>1)title=T.F("已选 {0} 项",set.Count);
        else if(!field&&set.Count>1&&e.Index>0&&set.Contains(raw))title="✓ "+title;
        e.Graphics.FillRectangle(on?Brushes.Navy:Brushes.White,e.Bounds);
        TextRenderer.DrawText(e.Graphics,title,Font,e.Bounds,on?Color.White:Color.Black,
            TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
    }
    void ApplyFilterBox(ComboBox box){
        if(busy)return;
        var set=(HashSet<string>)box.Tag;
        string pickedItem=box.SelectedIndex>0?(string)box.SelectedItem:null;
        if(pickedItem==null&&set.Count==0)return;
        if(pickedItem!=null&&set.Count==1&&set.Contains(pickedItem))return;
        set.Clear();
        if(pickedItem!=null)set.Add(pickedItem);
        box.Invalidate();RefreshList(null);
    }
    void OnFilterSelectedIndexChanged(object o,EventArgs e){ApplyFilterBox((ComboBox)o);}
    void OnFilterCommitted(object o,EventArgs e){var box=(ComboBox)o;if(((HashSet<string>)box.Tag).Count>1)ApplyFilterBox(box);}
    List<Entry> Results(){
        return db.Filter(view,firstFilters,secondFilters,search.Text);
    }
    int QuickMinDescTop(){return strip.Bottom+U(2)+U(44)+U(6);}
    int QuickMaxDescTop(){return edit.Top-U(8)-U(68);}
    int QuickDescTop(){
        int defTop=list.Bottom+U(4)+U(25);
        if(db.QuickH<=0)return defTop;
        int minTop=QuickMinDescTop(),maxTop=QuickMaxDescTop();
        int desired=edit.Top-U(8)-U(db.QuickH);
        return minTop>=maxTop?maxTop:Clamp(desired,minTop,maxTop);
    }
    void LayoutStrip(){
        if(view!=0||strip==null||choose==null||quick==null||quickSplit==null||edit==null||preview==null||list.Width<U(100))return;
        int w=list.Width-U(29),x=0,row=0,h=U(24),cap=(w-U(8))/5;
        strip.SuspendLayout();
        try{
            foreach(FilterButton b in strip.Controls){
                int width=Math.Min(cap,b.NaturalWidth);
                if(x+width>w&&x>0){row++;x=0;}
                if(b.Left!=x||b.Top!=h*row||b.Width!=width||b.Height!=h-U(1))
                    b.SetBounds(x,h*row,width,h-U(1));
                x+=width+U(2);
            }
        }finally{strip.ResumeLayout(false);}
        int stripH=h*(row+1);
        if(strip.Left!=list.Left||strip.Top!=list.Top||strip.Width!=w||strip.Height!=stripH)
            strip.SetBounds(list.Left,list.Top,w,stripH);
        int chooseX=list.Right-U(27);
        if(choose.Left!=chooseX||choose.Top!=list.Top||choose.Width!=U(27)||choose.Height!=h-U(1))
            choose.SetBounds(chooseX,list.Top,U(27),h-U(1));
        LayoutQuickBody();
    }
    void LayoutQuickBody(){
        if(view!=0||strip==null||quick==null||quickSplit==null||edit==null||preview==null||list.Width<U(100))return;
        int descTop=QuickDescTop(),splitH=U(6),splitTop=descTop-splitH;
        int qTop=strip.Bottom+U(2),qH=Math.Max(U(30),splitTop-qTop);
        SuspendLayout();
        try{
            if(quickSplit.Left!=list.Left||quickSplit.Top!=splitTop||quickSplit.Width!=list.Width||quickSplit.Height!=splitH)
                quickSplit.SetBounds(list.Left,splitTop,list.Width,splitH);
            if(quick.Left!=list.Left||quick.Top!=qTop||quick.Width!=list.Width||quick.Height!=qH)
                quick.SetBounds(list.Left,qTop,list.Width,qH);
            LayoutBody();
        }finally{ResumeLayout(false);}
    }
}
}
