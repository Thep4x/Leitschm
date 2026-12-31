using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace Leitschm {
// One transient picker for the entire list. Rows only paint the two fields.
class TagPicker:ToolStripDropDown {
    readonly ListBox choices;
    readonly TextBox extra;
    readonly CheckedListBox checks;
    readonly Label title;
    readonly Action<string> commit;
    readonly string caption;
    static int U(int v){return Classic.U(v);}
    public TagPicker(Entry p,bool first,string[] values,Action<string> commit){
        this.commit=commit;
        Font=Classic.Ui;Padding=Padding.Empty;AutoSize=false;
        int w=U(216),h=U(20)*Math.Min(9,Math.Max(2,values.Length));
        var panel=new Panel{Font=Font,BackColor=Classic.Silver,BorderStyle=BorderStyle.Fixed3D,Size=new Size(w,h+U(64))};
        caption=(first?T.S("一级标签"):T.S("二级标签（多选）"))+" · "+p.Title;
        title=new Label{Text=caption,
            ForeColor=Classic.Navy,UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
        title.SetBounds(U(5),U(2),w-U(12),U(22));
        if(first){
            choices=new ListBox();
            choices.Items.AddRange(values);choices.SelectedItem=p.Group;
            choices.MouseUp+=OnChoicesMouseUp;
        }else{
            checks=new CheckedListBox{CheckOnClick=true};
            choices=checks;
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var labels=p.Labels;
            for(int i=0;i<labels.Length;i++)if(seen.Add(labels[i]))checks.Items.Add(labels[i],true);
            for(int i=0;i<values.Length;i++)if(seen.Add(values[i]))checks.Items.Add(values[i],false);
        }
        choices.IntegralHeight=false;
        choices.SetBounds(U(5),U(25),w-U(13),h);
        var add=new Label{Text=T.S("新增"),TextAlign=ContentAlignment.MiddleLeft};
        add.SetBounds(U(5),h+U(30),U(32),U(24));
        extra=new TextBox{AccessibleName=first?T.S("新增一级标签"):T.S("新增二级标签")};
        extra.SetBounds(U(38),h+U(31),U(109),U(24));
        extra.TextChanged+=OnExtraChanged;
        var ok=new Button{Text=T.S("应用"),BackColor=Classic.Silver};
        ok.SetBounds(U(151),h+U(29),U(57),U(26));
        ok.Click+=OnOkClick;
        panel.Controls.AddRange(new Control[]{title,choices,add,extra,ok});
        var host=new ToolStripControlHost(panel){AutoSize=false,Margin=Padding.Empty,Padding=Padding.Empty,Size=panel.Size};
        Items.Add(host);Size=panel.Size;
    }
    protected override void OnOpened(EventArgs e){base.OnOpened(e);choices.Focus();}
    void OnChoicesMouseUp(object s,MouseEventArgs e){
        int i=choices.IndexFromPoint(e.Location);
        if(e.Button==MouseButtons.Left&&i>=0&&i<choices.Items.Count&&i==choices.SelectedIndex)Apply((string)choices.Items[i]);
    }
    void OnExtraChanged(object s,EventArgs e){title.Text=caption;title.ForeColor=Classic.Navy;}
    void OnOkClick(object s,EventArgs e){AcceptSelection();}
    void Apply(string value){
        Close();
        commit(value);
    }
    void AcceptSelection(){
        if(checks==null){
            string group=extra.Text.Trim();
            int i=choices.SelectedIndex;
            if(group==""&&i>=0&&i<choices.Items.Count)group=(string)choices.Items[i];
            if(!String.IsNullOrEmpty(group))Apply(group);
        }else{
            var added=Entry.Split(extra.Text);
            for(int i=0;i<added.Length;i++){
                if(Library.IsReservedTag(added[i])){
                    title.Text=T.F("“{0}”是保留标签，请换个名称",added[i]);
                    title.ForeColor=Color.Maroon;extra.SelectAll();extra.Focus();
                    return;
                }
            }
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sb=new StringBuilder();
            for(int i=0;i<checks.CheckedItems.Count;i++){
                string t=(string)checks.CheckedItems[i];
                if(seen.Add(t)){if(sb.Length>0)sb.Append(' ');sb.Append(t);}
            }
            for(int i=0;i<added.Length;i++){
                if(seen.Add(added[i])){if(sb.Length>0)sb.Append(' ');sb.Append(added[i]);}
            }
            Apply(sb.ToString());
        }
    }
    protected override bool ProcessCmdKey(ref Message m,Keys key){
        if(key==Keys.Enter){AcceptSelection();return true;}
        if(key==Keys.Escape){Close();return true;}
        return base.ProcessCmdKey(ref m,key);
    }
}

public partial class Window {
    TagPicker rowPicker;
    Entry rowPickerEntry;
    int rowPickerColumn,lastPickerIndex=-1,lastPickerColumn,rowPickerClosedTick;
    int ColumnLeft(int column){
        int w=list.ClientSize.Width,x=w-U(26);
        if(column<=2)x-=Math.Min(w/4,U(160));
        if(column==1)x-=Math.Min(w/5,U(106));
        return x;
    }
    int TagColumn(int x){
        if(view!=1||x<ColumnLeft(1)||x>=ColumnLeft(3))return 0;
        return x<ColumnLeft(2)?1:2;
    }
    void DrawTagCell(Graphics g,Rectangle row,int column,string text,bool selected){
        int x=ColumnLeft(column),right=ColumnLeft(column+1);
        g.DrawLine(selected?Pens.SteelBlue:Pens.Gainsboro,x,row.Top+U(4),x,row.Bottom-U(4));
        TextRenderer.DrawText(g,text,Ui,new Rectangle(x+U(5),row.Y,right-x-U(20),row.Height),
            selected?Color.White:Color.FromArgb(65,65,65),TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|
            TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        int cx=right-U(8),cy=row.Top+row.Height/2,half=U(3);
        for(int i=0;i<=half;i++)
            g.FillRectangle(selected?Brushes.White:Brushes.DimGray,cx-half+i,cy-half/2+i,(half-i)*2+1,1);
    }
    bool OpenTagCell(Point pt){
        int column=TagColumn(pt.X);
        if(column==0)return false;
        int index=list.IndexFromPoint(pt);
        if(index<0||index>=list.Items.Count)return false;
        if(index==lastPickerIndex&&column==lastPickerColumn&&(uint)(Environment.TickCount-rowPickerClosedTick)<250){
            lastPickerIndex=-1;
            return true;
        }
        ShowTagPicker(index,column);
        return true;
    }
    void OnRowPickerCommit(string value){
        var entry=rowPickerEntry;rowPickerEntry=null;
        if(entry!=null)SetRowTag(entry,rowPickerColumn,value);
    }
    void OnRowPickerClosed(object s,ToolStripDropDownClosedEventArgs e){
        var picker=(TagPicker)s;
        if(rowPicker==picker){
            rowPicker=null;
            if(e.CloseReason==ToolStripDropDownCloseReason.AppClicked)rowPickerClosedTick=Environment.TickCount;
            else lastPickerIndex=-1;
        }
        DeferDispose(picker);
    }
    void ShowTagPicker(int index,int column){
        if(index<0||index>=list.Items.Count)return;
        if(rowPicker!=null)rowPicker.Close();
        rowPickerEntry=(Entry)list.Items[index];
        rowPickerColumn=column;
        lastPickerIndex=index;lastPickerColumn=column;
        var picker=rowPicker=new TagPicker(rowPickerEntry,column==1,column==1?db.Groups.ToArray():AllTags,OnRowPickerCommit);
        picker.Closed+=OnRowPickerClosed;
        var r=list.GetItemRectangle(index);
        if(Opacity==0)picker.Opacity=0;
        picker.Show(list,new Point(Math.Max(0,ColumnLeft(column+1)-picker.Width),r.Bottom));
    }
    void SetRowTag(Entry p,int column,string value){
        bool first=column==1;
        if(!db.Items.Contains(p)||value==(first?p.Group:p.Tags))return;
        string group=p.Group,tagsBefore=p.Tags;
        bool mine=p.Mine,wasDirty=dirty,newGroup=first&&!db.Groups.Contains(value);
        if(first){p.Group=value;db.AddGroup(value);}else{p.Tags=value;InvalidateTags();}
        p.Mine=true;
        if(!Persist()){
            p.Group=group;p.Tags=tagsBefore;p.Mine=mine;
            if(newGroup)db.Groups.Remove(value);
            if(!first)InvalidateTags();
            dirty=wasDirty;
            return;
        }
        bool rebuild=newGroup;
        if(!rebuild&&!first){
            var all=AllTags;
            if(tags.Items.Count-2!=all.Length)rebuild=true;
            else for(int i=0;i<all.Length;i++)if((string)tags.Items[i+2]!=all[i]){rebuild=true;break;}
        }
        if(rebuild||search.TextLength>0||(first?firstFilters:secondFilters).Count>0){
            int top=list.TopIndex;
            if(rebuild)Reload(true,Current);else RefreshList(Current);
            if(top>0&&list.Items.Count>0)list.TopIndex=Math.Min(top,list.Items.Count-1);
        }else{
            int i=list.Items.IndexOf(p);
            if(i>=0)list.Invalidate(list.GetItemRectangle(i));
            if(picked.Count==0&&shown==p)RefreshBody();
        }
        Say(T.S("标签已更新"));
    }
}
}
