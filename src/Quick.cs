using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Leitschm {
class QuickPanel:Panel {
    public Action<int,MouseEventArgs> SelectItem;
    public Func<Entry,bool> Picked;
    public Func<Entry,string> TipText;
    Entry[] entries=new Entry[0];
    public int Count {get{return entries.Length;}}
    public Entry this[int i] {get{return entries[i];}}
    readonly Dictionary<string,int> titleWidths=new Dictionary<string,int>();
    int[] widths=new int[0];
    readonly List<Rectangle> cells=new List<Rectangle>();
    int hot=-1,focus=-1,layoutWidth=-1,noScrollHeight;
    bool needsLayout=true,hasVScroll;
#if CHECK
    internal int LayoutCount;
    internal string TipFor(int i){return i>=0&&i<entries.Length?(TipText!=null?TipText(entries[i]):entries[i].Body):null;}
#endif
    public int FocusedIndex {get{return focus;}}
    public Entry FocusedEntry {get{return focus>=0&&focus<entries.Length?entries[focus]:null;}}
    ToolTip hint=new ToolTip{InitialDelay=450,ReshowDelay=100};
    static int U(int n){return Classic.U(n);}
    const TextFormatFlags flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine;
    public QuickPanel(){
        DoubleBuffered=true;AutoScroll=true;BorderStyle=BorderStyle.Fixed3D;
        BackColor=Color.White;SetStyle(ControlStyles.Selectable,true);
    }
    public void ResetWidths(){titleWidths.Clear();needsLayout=true;layoutWidth=-1;}
    bool SameItems(Entry[] items){
        if(entries.Length!=items.Length)return false;
        for(int i=0;i<items.Length;i++)if(entries[i]!=items[i])return false;
        return true;
    }
    public void FillItems(Entry[] items,bool clearFocus=false){
        if(!needsLayout&&SameItems(items)){
            if(clearFocus)SetFocusIndex(-1,false);
            return;
        }
        needsLayout=false;
        entries=items;
        if(widths.Length<items.Length)widths=new int[items.Length];
        Graphics g=null;
        try{
            for(int i=0;i<items.Length;i++){
                int w;var p=items[i];
                if(!titleWidths.TryGetValue(p.Title,out w)){
                    if(g==null)g=CreateGraphics();
                    titleWidths[p.Title]=w=TextRenderer.MeasureText(g,p.Title,Font,Size.Empty,flags).Width;
                }
                widths[i]=w+U(p.Combo?22:12);
            }
        }finally{if(g!=null)g.Dispose();}
        hot=-1;focus=-1;Cursor=Cursors.Default;hint.SetToolTip(this,null);AutoScrollPosition=Point.Empty;ArrangeCells();
    }
    protected override void OnSizeChanged(EventArgs e){
        base.OnSizeChanged(e);
        if(!needsLayout&&Width==layoutWidth){
            int innerH=Height-SystemInformation.Border3DSize.Height*2;
            if((noScrollHeight>innerH)==hasVScroll)return;
        }
        ArrangeCells();
    }
    void ArrangeCells(){
        if(Width<U(50))return;
        int pad=U(3),x=pad,y=pad,h=U(22);
        int innerH=Height-SystemInformation.Border3DSize.Height*2;
        bool vscroll=false;
        int fitH=0;
        for(int pass=0;pass<2;pass++){
            int right=Width-SystemInformation.Border3DSize.Width*2-pad-(pass==0?0:SystemInformation.VerticalScrollBarWidth);
            int maxW=Math.Max(U(12),right-pad);
            cells.Clear();x=y=pad;
            for(int i=0;i<entries.Length;i++){
                int w=Math.Min(maxW,widths[i]);
                if(x+w>right&&x>pad){y+=h+pad;x=pad;}
                cells.Add(new Rectangle(x,y,w,h));x+=w+pad;
            }
            int totalH=entries.Length==0?0:y+h+pad;
            if(pass==0)fitH=totalH;
            vscroll=pass==1;
            if(totalH<=innerH)break;
        }
        layoutWidth=Width;
        noScrollHeight=fitH;
        hasVScroll=vscroll;
        int contentH=entries.Length==0?0:y+h+pad;
#if CHECK
        LayoutCount++;
#endif
        if(AutoScrollMinSize.Height!=contentH)AutoScrollMinSize=new Size(0,contentH);
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;var offset=AutoScrollPosition;
        for(int i=FirstVisible(e.ClipRectangle.Top-offset.Y);i<cells.Count;i++){
            var r=cells[i];r.Offset(offset);
            if(r.Top>=e.ClipRectangle.Bottom)break;
            if(!e.ClipRectangle.IntersectsWith(r))continue;
            bool on=Picked(entries[i]),focused=i==focus;
            g.FillRectangle(on?Brushes.Navy:focused||i==hot?Brushes.WhiteSmoke:Brushes.Gainsboro,r);
            Classic.Frame(g,r,on);
            if(focused){
                var fr=r;fr.Inflate(-U(2),-U(2));
                ControlPaint.DrawFocusRectangle(g,fr,on?Color.White:Color.Black,on?Classic.Navy:Color.WhiteSmoke);
            }
            if(entries[i].Combo){
                int y=r.Top+(r.Height-U(7))/2;
                g.DrawRectangle(on?Pens.White:Pens.Navy,r.X+U(4),y-U(1),U(6),U(6));
                g.DrawRectangle(on?Pens.White:Pens.Navy,r.X+U(6),y+U(1),U(6),U(6));
                r.X+=U(10);r.Width-=U(10);
            }
            r.Inflate(-U(3),0);
            TextRenderer.DrawText(g,entries[i].Title,Font,r,on?Color.White:Color.Black,
                flags|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.EndEllipsis);
        }
    }
    void InvalidateCell(int index){
        if(index<0||index>=cells.Count)return;
        var r=cells[index];r.Offset(AutoScrollPosition);Invalidate(r);
    }
    public void InvalidateItem(Entry p){
        InvalidateCell(Array.IndexOf(entries,p));
    }
    void EnsureVisible(int index){
        if(index<0||index>=cells.Count)return;
        var r=cells[index];
        int scrollY=-AutoScrollPosition.Y,viewH=ClientSize.Height;
        if(r.Top<scrollY)AutoScrollPosition=new Point(0,r.Top);
        else if(r.Bottom>scrollY+viewH)AutoScrollPosition=new Point(0,Math.Max(0,r.Bottom-viewH));
    }
    public void SetFocusIndex(int index,bool scroll=true){
        if(index<0||index>=entries.Length)index=-1;
        if(index==focus)return;
        int prev=focus;focus=index;
        InvalidateCell(prev);InvalidateCell(focus);
        if(scroll&&focus>=0)EnsureVisible(focus);
    }
    public bool StepLinear(int delta){
        if(entries.Length==0)return false;
        SetFocusIndex(focus<0?0:Math.Max(0,Math.Min(entries.Length-1,focus+delta)));
        return true;
    }
    public bool MoveFocus(Keys key){
        if(entries.Length==0||cells.Count!=entries.Length)return false;
        if(focus<0){SetFocusIndex(0);return true;}
        if(key==Keys.Left){SetFocusIndex(Math.Max(0,focus-1));return true;}
        if(key==Keys.Right){SetFocusIndex(Math.Min(entries.Length-1,focus+1));return true;}
        if(key!=Keys.Up&&key!=Keys.Down)return false;
        int curY=cells[focus].Top,curCx=cells[focus].Left+cells[focus].Width/2;
        int targetY=-1,best=-1,bestDist=int.MaxValue;
        if(key==Keys.Down){
            for(int i=focus+1;i<cells.Count;i++){
                int y=cells[i].Top;
                if(y<=curY)continue;
                if(targetY<0)targetY=y;
                else if(y>targetY)break;
                int dist=Math.Abs(cells[i].Left+cells[i].Width/2-curCx);
                if(dist<bestDist){bestDist=dist;best=i;}
            }
        }else{
            for(int i=focus-1;i>=0;i--){
                int y=cells[i].Top;
                if(y>=curY)continue;
                if(targetY<0)targetY=y;
                else if(y<targetY)break;
                int dist=Math.Abs(cells[i].Left+cells[i].Width/2-curCx);
                if(dist<bestDist){bestDist=dist;best=i;}
            }
        }
        if(best>=0)SetFocusIndex(best);
        return true;
    }
    void UpdateHot(Point pt){
        int i=ClientRectangle.Contains(pt)?At(pt):-1;
        if(i==hot)return;
        int prev=hot;hot=i;
        InvalidateCell(prev);InvalidateCell(i);
        var cur=i>=0?Cursors.Hand:Cursors.Default;
        if(Cursor!=cur)Cursor=cur;
        hint.SetToolTip(this,i<0?null:(TipText!=null?TipText(entries[i]):entries[i].Body));
    }
    // Cells are ordered by row, including after reflow or filtering.
    int FirstVisible(int y){
        int lo=0,hi=cells.Count;
        while(lo<hi){
            int mid=lo+(hi-lo)/2;
            if(cells[mid].Bottom<=y)lo=mid+1;else hi=mid;
        }
        return lo;
    }
    int At(Point pt){
        pt.Offset(-AutoScrollPosition.X,-AutoScrollPosition.Y);
        if(hot>=0&&hot<cells.Count&&cells[hot].Contains(pt))return hot;
        for(int i=FirstVisible(pt.Y);i<cells.Count&&cells[i].Top<=pt.Y;i++)if(cells[i].Contains(pt))return i;
        return -1;
    }
    internal void Pick(MouseEventArgs e){
        int i=At(e.Location);
        if(i>=0){SetFocusIndex(-1,false);SelectItem(i,e);}
        else if(e.Button==MouseButtons.Right)SelectItem(i,e);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);Focus();Pick(e);
    }
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);UpdateHot(e.Location);}
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);
        if(hot<0)return;
        int prev=hot;hot=-1;
        InvalidateCell(prev);
        if(Cursor!=Cursors.Default)Cursor=Cursors.Default;
        hint.SetToolTip(this,null);
    }
    protected override void OnScroll(ScrollEventArgs se){base.OnScroll(se);UpdateHot(PointToClient(Cursor.Position));}
    protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);UpdateHot(PointToClient(Cursor.Position));}
    protected override void Dispose(bool disposing){if(disposing)hint.Dispose();base.Dispose(disposing);}
}
}
