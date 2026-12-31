#if CHECK
using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Leitschm {
public partial class Window {
    static void Check(bool ok,string s){if(!ok)throw new Exception(s);}
    static IEnumerable<Entry> FilterSingle(Library db,int tab,string g,string t,string search){
        return db.Filter(tab,g==null?null:new HashSet<string>{g},
            t==null?null:new HashSet<string>(StringComparer.OrdinalIgnoreCase){t},search);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW")]
    static extern IntPtr TestMessage(IntPtr h,int msg,int w,int l);
    static void TestBackgroundClick(Window f){
        // Exercise the actual button path without ever injecting keys or writing the clipboard.
        IntPtr front=GetForegroundWindow();
        if(front==IntPtr.Zero||front==f.Handle)return;
        bool hadFocus=f.ContainsFocus;
        const int activate=(0x201<<16)|1,point=(10<<16)|12;
        foreach(Control c in new Control[]{f.quick,f.send,f.clear}){
            Check(TestMessage(c.Handle,0x21,f.Handle.ToInt32(),activate)==(IntPtr)3,"preserve focus on "+c.AccessibleName);
            TestMessage(c.Handle,0x201,1,point);
            if(c==f.send)f.target=null;
            TestMessage(c.Handle,0x202,0,point);
            Check(f.ContainsFocus==hadFocus&&f.send.Enabled==(c!=f.clear),"background pick or clear");
            if(c==f.send)Check(f.status.Text=="先点输入框"&&!f.sending,"background send button");
        }
    }
    static void TestSendKeys(){
        Check(LParamPoint(new IntPtr(0x000A000C))==new Point(12,10),"positive lparam point");
        Check(LParamPoint(new IntPtr(-1))==new Point(-1,-1),"negative lparam point");
        if(IntPtr.Size==8)Check(LParamPoint(unchecked((IntPtr)0xFFFFFFFFL))==new Point(-1,-1),"unsigned 32-bit lparam point on x64");
        Check(System.Runtime.InteropServices.Marshal.SizeOf(typeof(KeyInput))==(IntPtr.Size==8?40:28),"INPUT struct size");
        Check(headerSize==(IntPtr.Size==8?24:16)&&packetSize==(IntPtr.Size==8?48:40),"RAWINPUT struct sizes");
        Check(IgnoredTargetClass("Shell_TrayWnd")&&IgnoredTargetClass("NotifyIconOverflowWindow")&&
              IgnoredTargetClass("TopLevelWindowForOverflowXamlIsland")&&IgnoredTargetClass("Progman")&&
              IgnoredTargetClass("WorkerW")&&IgnoredTargetClass("XamlExplorerHostIslandWindow"),"ignore shell windows");
        Check(!IgnoredTargetClass("Notepad")&&!IgnoredTargetClass("Chrome_WidgetWin_1")&&
              !IgnoredTargetClass("CASCADIA_HOSTING_WINDOW_CLASS"),"allow editor windows");
        Check(Terminal("WindowsTerminal")&&Terminal("mintty")&&Terminal("pwsh")&&!Terminal("notepad"),"terminal guard");
        Check(PasteModeFor("WindowsTerminal")==PasteKind.CtrlShiftV&&PasteModeFor("mintty")==PasteKind.ShiftInsert&&
              PasteModeFor("cmd")==PasteKind.CtrlV&&PasteModeFor("notepad")==PasteKind.CtrlV&&
              PasteModeFor("chrome")==PasteKind.CtrlV,"paste shortcut routing");
        // Exercise actual edit controls without taking focus or touching the clipboard.
        using(var edit=new TextBox{Multiline=true})
        using(var rich=new RichTextBox())
        using(var button=new Button()){
            Check(NativeEditor(edit.Handle)&&NativeEditor(rich.Handle)&&!NativeEditor(button.Handle),"native edit classes");
            edit.Text="前选中后";edit.Select(1,2);
            Check(InsertNative(edit.Handle,"中文\n第二行😀")&&edit.Text=="前中文\r\n第二行😀后","native replace selection");
            edit.Undo();Check(edit.Text=="前选中后","undo insertion");
            edit.ReadOnly=true;
            Check(!InsertNative(edit.Handle,"X")&&edit.Text=="前选中后","readonly edit");
            rich.Text="前后";rich.Select(1,0);
            Check(InsertNative(rich.Handle,"ABC中文")&&rich.Text=="前ABC中文后","rich edit at caret");
            rich.ReadOnly=true;
            Check(IsReadOnlyEdit(rich.Handle)&&!InsertNative(rich.Handle,"Z")&&rich.Text=="前ABC中文后","readonly rich edit");
        }
        var lctrl=KeyInput.Key(Keys.LControlKey);
        var lctrlUp=KeyInput.Key(Keys.LControlKey,true);
        var ins=KeyInput.Key(Keys.Insert,false,true);
        var insUp=KeyInput.Key(Keys.Insert,true,true);
        var enter=KeyInput.Key(Keys.Enter);
        var enterUp=KeyInput.Key(Keys.Enter,true);
        Check(lctrl.type==1&&lctrl.u.keyboard.key==(ushort)Keys.LControlKey&&lctrl.u.keyboard.scan!=0&&lctrl.u.keyboard.flags==0&&lctrlUp.u.keyboard.flags==KEYEVENTF_KEYUP,"left ctrl key");
        Check(ins.u.keyboard.key==(ushort)Keys.Insert&&ins.u.keyboard.flags==KEYEVENTF_EXTENDEDKEY&&insUp.u.keyboard.flags==(KEYEVENTF_EXTENDEDKEY|KEYEVENTF_KEYUP),"extended insert key");
        Check(enter.u.keyboard.key==(ushort)Keys.Enter&&enter.u.keyboard.scan!=0&&enter.u.keyboard.flags==0&&enterUp.u.keyboard.flags==KEYEVENTF_KEYUP,"enter key");
        var clip=BuildTransientClipboardData("测试正文",null);
        Check((string)clip.GetData(DataFormats.UnicodeText)=="测试正文"&&
              clip.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing")&&
              clip.GetDataPresent("CanIncludeInClipboardHistory")&&
              clip.GetDataPresent("CanUploadToCloudClipboard"),"transient clipboard metadata");
        using(var snap=new ClipboardSnapshot{
            Text="纯文",
            Html="Version:0.9\r\n<html><body><b>纯文</b></body></html>",
            Rtf=@"{\rtf1\ansi test}",
            Image=new Bitmap(4,4),
            Png=new byte[]{137,80,78,71}
        }){
            var richClip=BuildTransientClipboardData(null,snap);
            Check((string)richClip.GetData(DataFormats.UnicodeText)=="纯文"&&
                  richClip.GetDataPresent(DataFormats.Html)&&
                  richClip.GetDataPresent(DataFormats.Rtf)&&
                  richClip.GetDataPresent(DataFormats.Bitmap)&&
                  richClip.GetDataPresent(PngClipboardFormat,false),"snapshot clipboard formats");
        }
        using(var emptySnap=new ClipboardSnapshot{WasEmpty=true})Check(!emptySnap.Empty,"empty clipboard snapshot");
        int writes=0,enters=0;
        Func<bool> write=()=>{writes++;return true;};
        Func<bool> enterFn=()=>{enters++;return true;};
        Check(DecideSendOutcome(write(),false,enterFn)==SendResult.Inserted&&writes==1&&enters==0,"write only");
        Check(DecideSendOutcome(write(),true,enterFn)==SendResult.Entered&&writes==2&&enters==1,"one Enter");
        Check(DecideSendOutcome(false,true,enterFn)==SendResult.Failed&&enters==1,"no Enter on failure");
        Check(DecideSendOutcome(write(),true,()=>false)==SendResult.Stopped,"cancel Enter after focus loss");
        // Verify palette-packed icons, 4bpp Win32 icon extraction, and no clrcompression.dll loaded.
        Check(Classic.AppIcon!=null&&Classic.AppIcon.Width>=16,"extracted app icon");
        foreach(var bmp in new[]{ActionIcons.Copy,ActionIcons.Edit,ActionIcons.Save,ActionIcons.Clear,ActionIcons.Send,ActionIcons.New}){
            bool nonEmpty=false;
            for(int y=0;y<bmp.Height&&!nonEmpty;y++)for(int x=0;x<bmp.Width;x++)if(bmp.GetPixel(x,y).A>0){nonEmpty=true;break;}
            Check(nonEmpty,"palette action icon non-empty");
        }
        bool hasCompression=false;
        foreach(ProcessModule mod in Process.GetCurrentProcess().Modules)
            if(mod.ModuleName.IndexOf("clrcompression",StringComparison.OrdinalIgnoreCase)>=0){hasCompression=true;break;}
        Check(!hasCompression,"no clrcompression.dll loaded");
    }
    static void TestRows(string dir){
        var db=Library.Default();
        var p=new Entry{Title="测试",Body="测试条目",Id="test-row",Group="小剧场",Tags="",Mine=true};
        db.AddGroup(p.Group);db.Items.Insert(0,p);
        using(var f=new Window(db,true)){
            f.Tab(1);f.Size=new Size(U(370),U(438));
            Snap(f,Path.Combine(dir,"rows.png"));
            var list=f.list;
            // LB_SETCURSEL simulates the interval before the list notifies its parent.
            list.ClearSelected();
            Check(list.SelectedItems.Count==0,"initial native selection");
            TestMessage(list.Handle,0x186,0,0);
            Check(f.Current==p,"native selection before notification");
            f.starButton.Refresh();
            TestMessage(list.Handle,0x186,-1,0);
            for(int i=0;i<8;i++){
                int pt=((list.ItemHeight/2)<<16)|U(8);
                TestMessage(list.Handle,0x201,1,pt);
                f.starButton.Refresh();
                TestMessage(list.Handle,0x202,0,pt);
                Check(f.picked.Count==(i%2==0?1:0),"native checkbox click "+i);
            }
            f.Toggle(p);
            using(var m=f.BuildItemMenu(p))Check(!m.MenuItems.Cast<MenuItem>().Any(t=>t.Text.Contains("组合")||t.Text.Contains("合并")||t.Text.Contains("已选")),"single menu");
            f.Toggle(db.Items[1]);
            using(var m=f.BuildItemMenu(p)){
                var texts=m.MenuItems.Cast<MenuItem>().ToList();
                Check(texts.Any(t=>t.Text.Contains("合并已选 2 条")&&t.Enabled)&&texts.Any(t=>t.Text.Contains("删除已选 2 条")),"multiple menu");
            }
            using(var pm=f.BuildPickedMenu())Check(pm.MenuItems.Cast<MenuItem>().Any(t=>t.Text.Contains("删除已选 2 条")),"picked blank menu");
            f.preview.Text="临时合并";
            f.SetRowTag(p,1,"新分组");
            Check(f.picked.Count==2&&f.preview.Text=="临时合并"&&db.Groups.Contains("新分组"),"preserve joined preview");
            f.Toggle(db.Items[1]);f.preview.Text="未保存正文";
            int a=f.ColumnLeft(1),b=f.ColumnLeft(2),c=f.ColumnLeft(3);
            Check(f.TagColumn(a-1)==0&&f.TagColumn(a)==1&&f.TagColumn(b)==2&&f.TagColumn(c)==0,"tag boundaries");
            int hit=(list.ItemHeight/2<<16)|(b+U(4));
            TestMessage(list.Handle,0x201,1,hit);
            TestMessage(list.Handle,0x202,0,hit);
            Check(f.rowPicker!=null&&f.rowPicker.Visible&&db.Recent.Count==0,"open secondary without copy");
            {
                var picker=f.rowPicker;
                var panel=((ToolStripControlHost)picker.Items[0]).Control;
                var checks=panel.Controls.OfType<CheckedListBox>().Single();
                checks.SetItemChecked(checks.Items.IndexOf("UI"),true);
                panel.Controls.OfType<TextBox>().Single().Text="组合";
                panel.Controls.OfType<Button>().Single().PerformClick();
                Check(picker.Visible&&p.Tags=="","reserved tag validation");
                panel.Controls.OfType<TextBox>().Single().Text="示例 ui";
                using(var bmp=new Bitmap(picker.Width,picker.Height)){
                    picker.DrawToBitmap(bmp,picker.ClientRectangle);bmp.Save(Path.Combine(dir,"picker.png"));
                }
                panel.Controls.OfType<Button>().Single().PerformClick();
            }
            var disk=Library.Read(DataFile).Items[0];
            Check(disk.Group=="新分组"&&disk.Tags=="UI 示例"&&disk.Body=="测试条目","persist only tags");
            Check(f.changed&&f.preview.Text=="未保存正文"&&f.shown==p,"retain single draft");
            Check(f.rowPicker==null,"close after applying");
            {
                f.ShowTagPicker(0,1);
                var picker=f.rowPicker;
                var controls=((ToolStripControlHost)picker.Items[0]).Control.Controls;
                controls.OfType<ListBox>().Single().SelectedItem=Library.DefaultGroup;
                picker.Close();
                Check(p.Group=="新分组","cancel picker");
            }
            // Regression: clicking the same tag cell after AppClicked closes TagPicker toggles it closed instead of reopening.
            {
                f.ShowTagPicker(0,1);
                f.rowPicker.Close(ToolStripDropDownCloseReason.AppClicked);
                Check(f.rowPicker==null,"picker closed on AppClicked");
                int sameCell=((list.ItemHeight/2)<<16)|(a+U(4));
                TestMessage(list.Handle,0x201,1,sameCell);
                Check(f.rowPicker==null,"same tag cell does not reopen immediately");
                TestMessage(list.Handle,0x201,1,sameCell);
                Check(f.rowPicker!=null,"second click opens tag cell again");
                f.rowPicker.Close(ToolStripDropDownCloseReason.AppClicked);
                int otherCell=((list.ItemHeight/2)<<16)|(b+U(4));
                TestMessage(list.Handle,0x201,1,otherCell);
                Check(f.rowPicker!=null&&f.rowPickerColumn==2,"other tag cell opens immediately");
                f.rowPicker.Close();
            }
            Snap(f,Path.Combine(dir,"row-edit.png"));
            f.groups.SelectedItem="新分组";
            Check(list.Items.Count==1,"filter on new group");
            f.ShowTagPicker(0,1);
            var groupList=((ToolStripControlHost)f.rowPicker.Items[0]).Control.Controls.OfType<ListBox>().Single();
            groupList.TopIndex=0;
            int row=(groupList.ItemHeight/2<<16)|U(8);
            TestMessage(groupList.Handle,0x201,1,row);
            TestMessage(groupList.Handle,0x202,0,row);
            Check(f.rowPicker==null&&p.Group==Library.DefaultGroup,"click group: "+p.Group+" index "+groupList.SelectedIndex+" open "+(f.rowPicker!=null));
            Check(list.Items.Count==0&&f.shown==p&&f.changed,"refilter and retain selection");
            f.ResetFilters();
            f.SetRowTag(p,2,"");
            Check(p.Labels.Length==0&&f.AllTags.All(t=>t!="示例"),"clear secondary labels");
            f.ClearSelection();list.SelectedIndex=0;
            f.SetRowTag(p,2,"UI");
            Check(f.desc.Text.Contains("#UI")&&list.SelectedIndex==0,"row-only tag update");
            // Multi-select delete rollback on persistence failure.
            var extra1=new Entry{Id="del-1",Title="批量删1",Group="新分组",Body="内容1",Tags="UI",Mine=true};
            var extra2=new Entry{Id="del-2",Title="批量删2",Group="新分组",Body="内容2",Tags="UI",Mine=true};
            db.Items.Add(extra1);db.Items.Add(extra2);db.Touch("del-1");db.Touch("del-2");
            f.Reload(false,null);f.Toggle(extra1);f.preview.Text="草稿1";f.Toggle(extra2);
            f.dirty=false;f.TestPersistHook=()=>false;
            Check(!f.RemoveEntries(new List<Entry>(f.picked)),"multi delete persist fail");
            Check(db.Items.Contains(extra1)&&db.Items.Contains(extra2)&&db.Recent.Contains("del-1")&&db.Recent.Contains("del-2"),"multi delete rollback data");
            Check(f.picked.Count==2&&f.picked.Contains(extra1)&&f.drafts[extra1]=="草稿1"&&!f.dirty,"multi delete rollback ui and drafts");
            Check(!f.CommitManage(()=>{db.RemoveGroup("新分组",true);db.ReplaceTag("UI","新标签");return true;}),"manage persist fail");
            Check(db.Items.Contains(extra1)&&db.Groups.Contains("新分组")&&extra1.Group=="新分组"&&extra1.Tags=="UI"&&db.Recent.Contains("del-1")&&!f.dirty,"manage rollback data");
            Check(f.picked.Contains(extra1)&&f.drafts[extra1]=="草稿1","manage rollback preserves references");
            bool favBefore=extra1.Fav;
            f.Favorite(extra1);
            Check(extra1.Fav==favBefore&&!f.dirty,"favorite rollback");
            f.SetRowTag(extra1,1,"不存在的新组");
            Check(extra1.Group=="新分组"&&!db.Groups.Contains("不存在的新组")&&!f.dirty,"row tag rollback");
            f.TestPersistHook=null;
            // Multi-select delete succeeds once persistence works.
            Check(f.RemoveEntries(new List<Entry>(f.picked)),"multi delete succeed");
            Check(!db.Items.Contains(extra1)&&!db.Items.Contains(extra2)&&!db.Recent.Contains("del-1")&&!db.Recent.Contains("del-2"),"multi delete data");
            Check(f.picked.Count==0&&!f.drafts.ContainsKey(extra1)&&!f.drafts.ContainsKey(extra2)&&f.drafts.ContainsKey(p)&&f.preview.ReadOnly,"multi delete ui");
            // Add enough rows to test scroll preservation on tag updates.
            for(int i=0;i<25;i++)db.Items.Add(new Entry{Id="pad-"+i,Title="占位"+i,Group=Library.DefaultGroup,Body="占位正文"+i,Tags="UI",Mine=true});
            f.Reload(false,null);
            list.TopIndex=20;f.SetRowTag(db.Items[22],2,"UI 示例");
            Check(list.TopIndex==20,"retain scroll");
        }
    }
    static void Snap(Form form,string path) {
        form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-15000,-15000);
        form.Opacity=0;form.Show();Application.DoEvents();
        using(var b=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(b,form.ClientRectangle);b.Save(path);}
    }
    static void TestEditing(string dir){
        using(var f=new Window(Library.Default(),true)){
            f.Size=new Size(U(370),U(410));
            Snap(f,Path.Combine(dir,"idle.png"));
            TestBackgroundClick(f);
            Check(!f.desc.Visible&&f.status.Text==""&&f.preview.Top==f.desc.Top,"no idle hints");
            Check(f.copy.Image==ActionIcons.Copy&&f.clear.Image==ActionIcons.Clear&&f.copy.Text==""&&f.clear.Text=="","icon buttons");
            Check(f.save.Right<f.status.Left&&f.status.Right<f.copy.Left&&f.copy.Width<U(100),"compact toolbar");
            Check(f.copy.Right<f.send.Left&&f.send.Right<=f.preview.Right+1&&!f.send.Enabled&&f.send.Image==ActionIcons.Send,"send placement");
            var click=new MouseEventArgs(MouseButtons.Left,1,5,5,0);
            var p=f.quick[0];var q=f.quick[1];
            string before=p.Body,other=q.Body;
            string draft=before+"\r\n请列出验证步骤。";
            Message m=new Message();
            f.quick.SelectItem(0,click);
            Check(f.shown==p&&f.preview.Text==before&&f.edit.Image==ActionIcons.Edit&&!f.restore.Visible,"selected body");
            Check(f.desc.Visible&&f.desc.Bottom<=f.preview.Top&&f.edit.AccessibleName=="编辑","selected layout");
            Check(f.send.Enabled&&f.send.AccessibleName=="写入"&&f.tips.GetToolTip(f.send).Contains("不按回车"),"insert by default");
            f.db.AutoEnter=true;f.UpdateSendTip();
            Check(f.send.AccessibleName=="发送"&&f.tips.GetToolTip(f.send).Contains("Enter"),"auto Enter mode");
            f.db.AutoEnter=false;f.UpdateSendTip();
            var fakeExternal=new InputTarget(new IntPtr(12345),999999);
            f.target=fakeExternal;f.OnActivation(IntPtr.Zero,IntPtr.Zero);
            Check(f.target==fakeExternal,"preserve remembered target across menu/deactivation");
            f.target=new InputTarget(f.Handle,GetCurrentProcessId());
            f.send.PerformClick();
            Check(!f.sending&&f.status.Text=="先点输入框"&&f.db.Recent.Count==0,"own window cannot be send target");
            f.target=null;
            f.send.PerformClick();
            Check(!f.sending&&f.status.Text=="先点输入框"&&f.db.Recent.Count==0,"no target stops send");
            f.NormalStatus();
            Snap(f,Path.Combine(dir,"selected.png"));
            f.preview.Text="X"+before.Substring(1);
            Check(f.edit.Image==ActionIcons.Save&&f.edit.AccessibleName=="保存"&&f.restore.Visible&&p.Body==before&&f.status.Text=="","equal length edit");
            f.preview.Text=before;
            Check(f.edit.Image==ActionIcons.Edit&&!f.changed&&!f.restore.Visible,"manual undo");
            f.preview.Text="   ";
            f.ProcessCmdKey(ref m,Keys.Control|Keys.S);
            Check(f.changed&&p.Body==before&&!p.Mine,"reject blank");
            f.restore.PerformClick();
            Check(!f.changed&&f.preview.Text==before,"restore");
            f.preview.Text=draft;
            Snap(f,Path.Combine(dir,"saving.png"));
            Check(f.desc.Right<f.restore.Left&&f.restore.Bottom<=f.preview.Top,"restore placement");
            f.quick.SelectItem(0,click);
            Check(f.Current==null&&f.shown==null&&f.preview.ReadOnly&&f.drafts[p]==draft&&!f.edit.Enabled,"park draft");
            Check(f.status.Cursor==Cursors.Hand,"draft link");
            f.ReviewDraft();
            Check(f.shown==p&&f.picked.Single()==p&&f.preview.Text==draft&&f.changed,"review draft");
            f.clear.PerformClick();
            f.quick.SelectItem(1,click);
            Check(f.preview.Text==other&&!f.changed,"separate draft");
            f.Favorite(q);
            var disk=Library.Read(DataFile);
            Check(disk.Items[1].Fav&&disk.Items[0].Body==before&&!disk.Items[0].Mine,"draft excluded from settings save");
            f.quick.SelectItem(0,click);
            string joined=other+f.db.Joiner+draft;
            Check(f.preview.Text==joined&&f.shown==null&&f.save.Enabled&&!f.edit.Enabled,"join in click order");
            f.preview.Text="临时组合";
            Check(f.changed&&f.shown==null&&f.PendingEdits==f.drafts.Count+1,"count unsaved composition on exit");
            f.Tab(1);f.search.Text="不存在的关键词";
            Check(f.preview.Text=="临时组合"&&!f.edit.Enabled&&f.save.Enabled,"temporary composition");
            f.restore.PerformClick();
            Check(f.preview.Text==joined&&p.Body==before&&q.Body==other,"restore composition");
            f.ResetFilters();f.list.SelectedIndex=1;f.Toggle(q);
            Check(f.Current==q&&f.shown==p&&f.StarTarget==p&&f.preview.Text==draft&&f.edit.Image==ActionIcons.Save,"save target follows preview");
            f.edit.PerformClick();
            Check(p.Mine&&p.Body==draft&&q.Body==other&&f.edit.Image==ActionIcons.Edit&&!f.changed&&f.drafts.Count==0,"save visible only");
            disk=Library.Read(DataFile);
            Check(disk.Items[0].Body==draft&&disk.Items[0].Mine&&disk.Items[0].Id==p.Id,"inline save on disk");
            Check(Library.Read(DataFile+".bak").Items[0].Body==before,"inline backup");
            f.clear.PerformClick();
            Check(f.list.SelectedIndex==-1&&!f.clear.Enabled&&!f.edit.Enabled&&!f.copy.Enabled&&f.preview.ReadOnly,"clear list");
            f.Tab(4);
            Check(f.list.Items.Count==1&&f.Current==null&&!f.edit.Enabled,"mine without auto select");
            f.list.SelectedIndex=0;
            f.preview.Text=draft+"\r\n测试专用补充";
            f.Tab(1);f.list.SelectedIndex=1;
            f.preview.Text=other+"\r\n暂存";
            f.list.SelectedIndex=0;
            Check(f.changed&&f.preview.Text.EndsWith("补充")&&f.drafts.Count==1,"recover across tabs");
            f.ProcessCmdKey(ref m,Keys.Control|Keys.S);
            disk=Library.Read(DataFile);
            Check(!f.changed&&disk.Items[0].Body.EndsWith("补充")&&disk.Items[1].Body==other,"Ctrl+S single draft");
            f.list.SelectedIndex=1;f.restore.PerformClick();
            Check(f.drafts.Count==0&&!f.changed&&f.preview.Text==other,"restore second draft");
            f.search.Text="测试专用补充";
            Check(f.list.Items.Count==1&&f.Current==null,"updated body searchable");
            f.list.SelectedIndex=0;f.preview.Text=before;f.SaveBody();
            Check(f.list.Items.Count==0&&f.Current==null&&f.preview.ReadOnly,"remove stale match");
            f.ResetFilters();f.Tab(0);
            f.quick.SelectItem(0,click);
            f.preview.Text=draft;
            f.Size=new Size(U(390),U(509));
            Snap(f,Path.Combine(dir,"inline.png"));
        }
    }
    static void TestSearchAndDataProtection(){
        var db=Library.Default();
        var many=new Library();
        for(int i=0;i<10;i++){
            many.Items.Add(new Entry{Id=i.ToString(),Group=i%2==0?"A":"B",Tags=i%3==0?"T":""});
            many.Touch(i.ToString());
        }
        Check(many.RemoveGroup("A",true)==5&&many.RemoveTag("t",true)==2,"remove interleaved groups and tags");
        Check(many.Items.Select(x=>x.Id).SequenceEqual(new[]{"1","5","7"})&&
              many.Recent.SequenceEqual(new[]{"7","5","1"}),"preserve survivors and recent order");
        const string body="    第一行\r\n\t第二行  \r\n\r\n";
        using(var editor=new Editor(new Entry{Title=" 示例 ",Group="Default",Body=body},db.Groups,db.AllTags())){
            var box=editor.Controls.OfType<TextBox>().Single(x=>x.Multiline);
            box.Text="  \r\n\t";
            editor.TestCmdKey(Keys.Control|Keys.S);
            Check(editor.DialogResult!=DialogResult.OK,"blank body blocked");
            box.Text=body;
            editor.TestCmdKey(Keys.Control|Keys.S);
            Check(editor.DialogResult==DialogResult.OK&&editor.Value.Body==body&&editor.Value.Title=="示例","preserve exact editor body");
        }
        using(var f=new Window(db,true)){
            f.Opacity=0;f.Show();Application.DoEvents();
            string copied=null;
            f.TestCopyHook=text=>copied=text;
            f.Toggle(db.Items[0]);
            f.preview.Text="保留的草稿";
            for(int view=0;view<=1;view++){
                f.Tab(view);f.ActiveControl=f.search;f.search.Text=db.Items[1].Title;
                copied=null;f.TestCmdKey(Keys.Enter);
                Check(copied==db.Items[1].Body&&f.preview.Text=="保留的草稿","Enter uses match with retained pick");
                f.search.Text="不存在的结果";copied=null;f.TestCmdKey(Keys.Enter);
                Check(copied==null&&f.status.Text=="没有匹配项","no stale copy when no match");
                f.TestCmdKey(Keys.Control|Keys.Enter);
                Check(copied=="保留的草稿","Ctrl+Enter copies preview");
            }
            f.ClearSelection();f.search.Text="调";f.list.SelectedIndex=1;
            f.search.Text="调试";Check(f.list.Items.Count>1&&f.Current==null&&f.shown==null,"query clears selection even with same rows");
            f.list.SelectedIndex=1;f.ActiveControl=f.search;f.TestCmdKey(Keys.Enter);
            Check(copied==f.Current.Body,"explicit list selection wins");
            f.search.Text=db.Items[0].Title;f.search.Text=db.Items[1].Title;
            Check(f.list.Items.Count==1&&f.list.Items[0]==db.Items[1],"same count different rows");
            f.Tab(0);f.search.Text="调";int qBefore=f.quick.Count,layoutsBefore=f.quick.LayoutCount;
            f.search.Text="调试";Check(f.quick.Count==qBefore&&qBefore>1&&f.quick.LayoutCount==layoutsBefore,"quick same-items reuse skips layout");
            f.search.Text=db.Items[1].Title;Check(f.quick.Count==1&&f.quick[0]==db.Items[1]&&f.quick.LayoutCount==layoutsBefore+1,"quick updates on count change");
            f.search.Text=db.Items[2].Title;Check(f.quick.Count==1&&f.quick[0]==db.Items[2]&&f.quick.LayoutCount==layoutsBefore+2,"quick updates on same count different item");
            f.search.Clear();

            // QuickPanel tooltip reflects live/parked drafts and truncates long bodies.
            f.ClearSelection();
            Check(f.quick.TipFor(0)=="[未保存] 保留的草稿","quick tip existing parked draft");
            var tipEntry=f.quick[1];
            Check(f.quick.TipFor(1)==tipEntry.Body,"quick tip default body");
            f.Toggle(tipEntry);f.preview.Text="草稿预览内容";
            Check(f.quick.TipFor(1)=="[未保存] 草稿预览内容","quick tip active draft");
            f.Toggle(tipEntry);
            Check(f.quick.TipFor(1)=="[未保存] 草稿预览内容","quick tip parked draft");
            f.drafts.Remove(tipEntry);
            string longBody=new String('长',300);
            string savedBody=tipEntry.Body;
            tipEntry.Body=longBody;
            string longTip=f.quick.TipFor(1);
            Check(longTip.EndsWith("…")&&longTip.Length<=241,"quick tip truncates long body");
            tipEntry.Body="1\n2\n3\n4\n5\n6\n7\n8\n9\n10";
            string multiLineTip=f.quick.TipFor(1);
            Check(multiLineTip.EndsWith("…")&&!multiLineTip.Contains("9"),"quick tip truncates excess lines");
            tipEntry.Body=savedBody;

            // Settings toggles debounce saves and preserve .bak from last content mutation.
            string bakBefore=null;
            db.Save(DataFile,false);
            var bakEntry=db.Items[0];string origBakBody=bakEntry.Body;
            bakEntry.Body=origBakBody+"-更新";
            Check(f.Persist(),"content persist writes bak");
            bakBefore=File.ReadAllText(DataFile+".bak",Encoding.UTF8);
            Check(Library.Read(DataFile+".bak").Items[0].Body==origBakBody,"content persist captured old body in bak");
            f.dirty=false;f.delay.Stop();
            f.OnToggleAfterCopy(f,EventArgs.Empty);
            Check(f.dirty&&f.delay.Enabled,"setting toggle defers save");
            f.OnDelayTick(null,EventArgs.Empty);
            Check(!f.dirty&&Library.Read(DataFile).AfterCopy==db.AfterCopy,"deferred setting flushed to main file");
            Check(File.ReadAllText(DataFile+".bak",Encoding.UTF8)==bakBefore,"routine state save preserves bak");
            bakEntry.Body=origBakBody;db.AfterCopy=false;

            int writes=0;
            f.TestPersistHook=delegate{writes++;return true;};
            f.ScheduleSave();
            f.suspended=true;f.OnDelayTick(null,EventArgs.Empty);
            Check(writes==0&&f.dirty&&f.delay.Enabled,"no intermediate writes during modal edit");
            f.suspended=false;f.OnDelayTick(null,EventArgs.Empty);
            Check(writes==1&&!f.dirty&&!f.delay.Enabled,"pending save resumes after modal edit");

            var custom=new DataObject();
            custom.SetData("Leitschm.Test.Private",false,new MemoryStream(new byte[]{1}));
            custom.SetData(DataFormats.UnicodeText,false,"例子");
            f.sendSnapshot=CaptureClipboard(custom);
            Check(f.sendSnapshot==null,"custom clipboard cannot be backed up");
            f.sending=true;f.BeginPaste(0);
            Check(!f.sending&&!f.sendTimer.Enabled&&f.status.Text=="无法备份剪贴板","reject unsupported clipboard without pasting");
            var plain=new DataObject();
            plain.SetData(DataFormats.UnicodeText,false,"例子");
            using(var snap=CaptureClipboard(plain))Check(snap!=null&&snap.Text=="例子","plain clipboard can be backed up");
            var ide=new DataObject();
            ide.SetData(DataFormats.UnicodeText,false,"int x=1;");
            ide.SetData("vscode-editor-data",false,new MemoryStream(new byte[]{123,125}));
            ide.SetData("text/plain",false,"int x=1;");
            using(var snap=CaptureClipboard(ide))Check(snap!=null&&snap.Text=="int x=1;","VS Code clipboard can be backed up");
            var browser=new DataObject();
            browser.SetData(DataFormats.UnicodeText,false,"链接文本");
            browser.SetData("Chromium internal source URL",false,"https://example.com");
            browser.SetData("text/plain;charset=utf-8",false,new MemoryStream(Encoding.UTF8.GetBytes("链接文本")));
            browser.SetData(DataFormats.Html,false,"<b>链接文本</b>\0\0");
            using(var snap=CaptureClipboard(browser))Check(snap!=null&&snap.Text=="链接文本"&&snap.Html=="<b>链接文本</b>","avoid accumulating CF_HTML terminators");
            var webCustom=new DataObject();
            webCustom.SetData(DataFormats.UnicodeText,false,"Notion块");
            webCustom.SetData("Chromium Web Custom MIME Data Format",false,new MemoryStream(new byte[]{1}));
            Check(CaptureClipboard(webCustom)==null,"web app custom MIME clipboard stays protected");
            var edp=new DataObject();
            edp.SetData(DataFormats.UnicodeText,false,"机密文本");
            edp.SetData("EnterpriseDataProtectionId",false,"corp.example.com");
            Check(CaptureClipboard(edp)==null,"enterprise DLP clipboard stays protected");
            var ole=new DataObject();
            ole.SetData(DataFormats.UnicodeText,false,"A1");
            ole.SetData("XML Spreadsheet",false,"<Workbook/>");
            Check(CaptureClipboard(ole)==null,"Excel OLE clipboard stays protected");
        }
    }
    static void TestLanguage(string dir,string path){
        // 1. English seed library structure and Lang persistence.
        var enDb=Library.Default(true);
        Check(enDb.Lang=="en"&&enDb.Items.Count==14&&enDb.Items.Count(p=>p.Combo)==2,"en seed counts");
        Check(enDb.AllTags().Length==4&&enDb.Groups.Count==2&&enDb.Groups.Contains("Notice"),"en seed tags and notice group");
        var enNotices=FilterSingle(enDb,1,"Notice",null,"").ToList();
        Check(enNotices.Count==4&&enNotices[0].Body.Contains("https://github.com/Thep4x")&&enNotices[1].Body.Contains("通过GitHub与我联系：https://github.com/Thep4x")&&enNotices[2].Body.Contains("\r\n")&&enNotices[3].Body.Contains("\r\n"),"en bilingual notice entries");
        Check(FilterSingle(enDb,1,"Default",null,"combo").Count()==2,"search english combo keyword");
        enDb.Save(path,false);
        Check(Library.Read(path).Lang=="en","persist en lang");
        File.WriteAllText(path,File.ReadAllText(path,Encoding.UTF8).Replace("\"Lang\":\"en\",",""),Encoding.UTF8);
        Check(Library.Read(path).Lang=="zh","legacy json without Lang defaults to zh");
        File.WriteAllText(path,File.ReadAllText(path,Encoding.UTF8).Replace("\"Version\":2","\"Lang\":\"fr\",\"Version\":2"),Encoding.UTF8);
        Check(Library.Read(path).Lang=="zh","unknown lang defaults to zh");

        // 2. English UI rendering, Uncategorized fallback, reserved Combo tag, singular/plural, and dialog snapshots.
        T.En=true;SyncFont();
        Check(T.N(1,"{0} 条")=="1 item"&&T.N(12,"{0} 条")=="12 items","en singular/plural count");
        Check(T.N(1,"还有 {0} 条正文未保存，放弃改动并退出吗？").Contains("1 unsaved draft")&&T.N(2,"还有 {0} 条正文未保存，放弃改动并退出吗？").Contains("2 unsaved drafts"),"en singular/plural quit");
        var rmEn=Library.Default(true);
        rmEn.AddGroup("TempGroup");
        var tmp=new Entry{Id="en-g1",Title="Sample",Group="TempGroup",Body="Hello",Tags="UI",Mine=true};
        rmEn.Items.Add(tmp);
        Check(rmEn.RemoveGroup("TempGroup",false)==0&&tmp.Group=="Uncategorized"&&rmEn.Groups.Contains("Uncategorized"),"en remove group moves to Uncategorized");
        Check(rmEn.RemoveGroup("Uncategorized",false)==0&&tmp.Group=="Uncategorized","en keep non-empty Uncategorized");
        Check(Library.IsReservedTag("Combo")&&Library.IsReservedTag("combo")&&Library.IsReservedTag(Library.ComboTag),"en reserves Combo and internal key");

        using(var f=new Window(Library.Default(true),true)){
            f.Size=new Size(U(390),U(509));
            Check(T.En&&f.Font==UiEn&&f.tabs[0].Text=="Quick"&&f.tabs[4].Text=="Mine","en window init");
            Check(f.manageButton.Text=="Manage Tags"&&f.optionsButton.Text=="Options ▾"&&f.save.Text=="Save Combo","en toolbar labels");
            Check(f.save.Right<f.status.Left&&f.status.Right<f.copy.Left,"en toolbar geometry");
            Check(f.strip.Controls.Count==5&&f.strip.Controls[0].Text=="Combo","en strip displays Combo");
            Check(f.groups.Items[0].ToString()=="All"&&f.tags.Items[0].ToString()=="All","en filter dropdowns");
            Check(f.count.Text=="14 items","en item count");
            Snap(f,Path.Combine(dir,"en-window.png"));
            f.Tab(1);f.Size=new Size(U(370),U(438));
            f.list.SelectedIndex=0;
            Snap(f,Path.Combine(dir,"en-rows.png"));
            using(var m=f.BuildOptionsMenu()){
                var items=m.MenuItems.Cast<MenuItem>().ToList();
                Check(items.Any(x=>x.Text=="Switch to 中文")&&items.Any(x=>x.Text=="Collapse after copy"),"en options menu");
            }
            using(var ed=new Editor(f.db.Items[0],f.db.Groups,f.AllTags))Snap(ed,Path.Combine(dir,"en-edit.png"));
            using(var gd=new GroupsDialog(f.db))Snap(gd,Path.Combine(dir,"en-groups.png"));
            using(var pd=new PinDialog(f.Choices(),f.db.Pins)){
                Snap(pd,Path.Combine(dir,"en-pins.png"));
                var ls=pd.Controls.OfType<CheckedListBox>().Single();
                Check(ls.Items.Cast<string>().Any(x=>x.Contains("Combo")),"en pin dialog displays Combo");
            }
            // Literal "All" group works alongside item 0 ("All") in English mode.
            f.db.AddGroup("All");f.Reload(false,null);
            f.firstFilters.Add("All");f.SyncBox(f.groups,f.firstFilters,false);
            Check(f.groups.SelectedIndex>0&&f.Group=="All","en literal All group");
        }

        // 3. Live in-place language toggle preserves selection, drafts, filters, search, and updates menus.
        T.En=false;SyncFont();
        using(var live=new Window(Library.Default(false))){
            live.Opacity=0;live.Show();Application.DoEvents();
            live.EnsureRail();live.rail.Opacity=0;live.rail.ByHover=false;
            var p0=live.db.Items[0];var p1=live.db.Items[1];
            live.Toggle(p0);live.preview.Text="unsaved live draft";
            live.Toggle(p0);live.Toggle(p1);live.preview.Text="active edit draft";
            live.secondFilters.Add(Library.ComboTag);
            live.SyncBox(live.tags,live.secondFilters,true);
            live.dirty=false;live.delay.Stop();

            using(var m=live.BuildOptionsMenu()){
                var sw=m.MenuItems.Cast<MenuItem>().Single(x=>x.Text=="切换为 English");
                sw.PerformClick();
            }
            Check(T.En&&live.db.Lang=="en"&&live.Font==UiEn&&live.dirty&&live.delay.Enabled,"live switch to en updates state and schedules save");
            Check(live.tabs[0].Text=="Quick"&&live.manageButton.Text=="Manage Tags"&&live.optionsButton.Text=="Options ▾","live switch updates main controls");
            Check(live.strip.Controls[0].Text=="Combo"&&live.groups.Items[0].ToString()=="All"&&live.tags.SelectedIndex==1,"live switch updates strip and keeps filter index");
            Check(live.picked.Count==1&&live.picked[0]==p1&&live.changed&&live.preview.Text=="active edit draft"&&live.drafts[p0]=="unsaved live draft","live switch preserves selection and drafts");
            Check(live.tray.ContextMenu.MenuItems.Cast<MenuItem>().Any(x=>x.Text=="Collapse")&&live.rail.ContextMenu.MenuItems.Cast<MenuItem>().Any(x=>x.Text=="Quit"),"live switch updates tray and rail menus");

            using(var m=live.BuildOptionsMenu()){
                var sw=m.MenuItems.Cast<MenuItem>().Single(x=>x.Text=="Switch to 中文");
                sw.PerformClick();
            }
            Check(!T.En&&live.db.Lang=="zh"&&live.Font==UiZh,"live switch back to zh");
            Check(live.tabs[0].Text=="快捷"&&live.manageButton.Text=="标签管理"&&live.strip.Controls[0].Text=="组合"&&live.tags.SelectedIndex==1,"live switch back restores zh controls");
            Check(live.picked.Count==1&&live.picked[0]==p1&&live.changed&&live.preview.Text=="active edit draft"&&live.drafts[p0]=="unsaved live draft","live switch back preserves selection and drafts");
            Check(live.tray.ContextMenu.MenuItems.Cast<MenuItem>().Any(x=>x.Text=="收起"),"live switch back updates tray menu");

            live.drafts.Clear();live.changed=false;live.dirty=false;live.delay.Stop();
            live.Quit();
        }
        T.En=false;SyncFont();
    }
    static int Test(string dir){
        Directory.CreateDirectory(dir);
        T.En=false;SyncFont();
        string log=Path.Combine(dir,"result.txt");string path=Path.Combine(dir,"test.json");
        try{
            var d=Library.Default();int n=d.Items.Count;int sets=d.Items.Count(p=>p.Combo);
            Check(n==14&&sets==2&&d.AllTags().Length==4&&d.Groups.Count==2&&d.Groups.Contains("使用须知"),"seed count and tags");
            var notices=FilterSingle(d,1,"使用须知",null,"").ToList();
            Check(notices.Count==4&&notices[0].Body.Contains("River")&&notices[0].Body.Contains("通过GitHub与我联系：https://github.com/Thep4x")&&notices[1].Body.Contains("https://github.com/Thep4x")&&notices[2].Body.Contains("\r\n")&&notices[3].Body.Contains("\r\n"),"notice group entries");
            Check(d.Items.Select(p=>p.Id).Distinct().Count()==n,"ids");
            Check(FilterSingle(d,1,"Default","Debug","集中").Any(),"Debug combos");
            var a=new Entry{Id="new",Title="测试",Group="中文分组",Body="正文\r\n第二行",Tags="日常 小工具",Mine=true};
            d.AddGroup(a.Group);d.Items.Add(a);d.Touch("new");d.Touch("new");
            Check(FilterSingle(d,3,a.Group,"小工具","日常 正文").Count()==1,"filters");
            Check(d.Merge(Library.Default())==0,"duplicate merge");
            d.Save(path,false);a.Fav=true;d.Save(path,true);
            var saved=Library.Read(path);Check(saved.Items.Last().Body==a.Body&&saved.Items.Last().Fav,"stored");
            Check(!Library.Read(path+".bak").Items.Last().Fav,"bak");
            var db=Library.Default();Check(db.Merge(saved)==1,"merge");
            saved.Groups.Add("unused-private-group");
            saved.Save(path,false,true);
            string shared=File.ReadAllText(path);
            Check(!shared.Contains("unused-private-group")&&!shared.Contains("\"new\"")&&!shared.Contains("\"Fav\"")&&!shared.Contains("\"AutoEnter\"")&&!shared.Contains("\"Pins\"")&&!shared.Contains("\"X\""),"share strips metadata");
            var prompts=Library.Read(path);
            Check(prompts.Recent.Count==0&&prompts.Items.Last().Body==a.Body&&prompts.Items.Last().Tags==a.Tags&&prompts.Items.Last().Group==a.Group&&!prompts.Items.Last().Fav&&Library.Default().Merge(prompts)==1,"share roundtrip");
            Check(saved.Items.Last().Fav&&saved.Recent.Contains("new"),"share keeps original");
            // Regression: Read deduplicates groups and prunes stale Recent ids.
            saved.Groups.Add(Library.DefaultGroup);saved.Recent.Add("missing-id");saved.Save(path,false);
            var cleaned=Library.Read(path);
            Check(cleaned.Groups.Count(g=>g==Library.DefaultGroup)==1&&!cleaned.Recent.Contains("missing-id"),"read cleanup");
            // Regression: ReplaceTag updates pins case-insensitively without duplicates.
            cleaned.Pins=new List<string>{"2debug","2Debug","1Default"};
            cleaned.ReplaceTag("Debug","调试");
            Check(cleaned.Pins.Count(x=>x=="2调试")==1&&!cleaned.Pins.Any(x=>x.Equals("2debug",StringComparison.OrdinalIgnoreCase)),"replace tag pins");
            Check(FilterSingle(cleaned,1,"Default","调试","").Any()&&!FilterSingle(cleaned,1,"Default","Debug","").Any(),"refresh cached tags");
            // Regression: RemoveGroup & RemoveTag support keeping or deleting entries.
            var rm=Library.Default();
            rm.AddGroup("G1");rm.AddGroup("G2");
            var g1=new Entry{Id="g1",Title="组1",Group="G1",Body="B1",Tags="T1 T2",Mine=true};
            var g2=new Entry{Id="g2",Title="组2",Group="G2",Body="B2",Tags="T1",Mine=true};
            rm.Items.Add(g1);rm.Items.Add(g2);rm.Touch("g1");rm.Touch("g2");
            rm.Pins.Add("1G1");rm.Pins.Add("1G2");rm.Pins.Add("2T1");rm.Pins.Add("2T2");
            Check(rm.RemoveGroup("G1",false)==0&&g1.Group=="未分类"&&rm.Groups.Contains("未分类")&&!rm.Groups.Contains("G1")&&!rm.Pins.Contains("1G1"),"remove group keep items");
            Check(rm.RemoveGroup("未分类",false)==0&&rm.Groups.Contains("未分类")&&g1.Group=="未分类","keep non-empty uncategorized");
            Check(rm.RemoveGroup("G2",true)==1&&!rm.Items.Contains(g2)&&!rm.Recent.Contains("g2")&&!rm.Groups.Contains("G2")&&!rm.Pins.Contains("1G2"),"remove group with items");
            Check(rm.RemoveTag("T2",false)==0&&rm.Items.Contains(g1)&&g1.Tags=="T1"&&!rm.Pins.Contains("2T2"),"remove tag keep items");
            Check(rm.RemoveTag("t1",true)==1&&!rm.Items.Contains(g1)&&!rm.Recent.Contains("g1")&&!rm.Pins.Contains("2T1"),"remove tag with items");
            Check(rm.RemoveGroup("未分类",true)==0&&!rm.Groups.Contains("未分类"),"remove empty uncategorized");
            TestSendKeys();
            var settings=Library.Default();settings.AutoEnter=true;settings.QuickH=220;settings.Save(path,false);
            var readSettings=Library.Read(path);
            Check(readSettings.AutoEnter&&readSettings.QuickH==220,"persist auto Enter and QuickH settings");
            settings.QuickH=-50;settings.Save(path,false);
            Check(Library.Read(path).QuickH==0,"clamp negative QuickH on read");
            File.WriteAllText(path,File.ReadAllText(path).Replace("\"AutoEnter\":true","\"PasteOnly\":false"));
            Check(!Library.Read(path).AutoEnter,"legacy defaults to insert only");
            // Regression: hand-written JSON codec supports escapes, surrogate pairs, BOM, negative ints, unknown fields, and rejects bad JSON.
            {
                var jt=Library.Default();
                jt.X=-100000;jt.Y=-42;
                jt.Items.Add(new Entry{
                    Id="json-edge",Title="引号\"反斜杠\\斜杠/",Group="Default",
                    Body="第一行\r\n制表\t退格\b换页\f控制\x01表情😀",Tags="UI",Keywords=null,Mine=true
                });
                jt.Save(path,false);
                var round=Library.Read(path);
                var re=round.Items.Single(x=>x.Id=="json-edge");
                Check(round.X==-100000&&round.Y==-42&&re.Title=="引号\"反斜杠\\斜杠/"&&re.Body=="第一行\r\n制表\t退格\b换页\f控制\x01表情😀"&&re.Keywords==null,"json roundtrip escapes");
                string rawJson=File.ReadAllText(path,Encoding.UTF8);
                string withExtras="\uFEFF"+rawJson.Insert(1,"\"ExtraObj\":{\"a\":[1,-2.5e3,true,false,null,\"\\u000d\\u000a\\uD83D\\uDE00\"]},\"ExtraArr\":[{}],");
                File.WriteAllText(path,withExtras,new UTF8Encoding(true));
                var parsedExtras=Library.Read(path);
                Check(parsedExtras.Items.Count==jt.Items.Count&&parsedExtras.X==-100000,"json BOM and unknown fields");
                foreach(string bad in new[]{"{}","null","[]","{\"Version\":2}","{\"Version\":2,\"Items\":[],\"Groups\":[],\"Recent\":[]}trailing","{\"Version\":2,\"Items\":[{\"Id\":\"x\"}","{\"Version\":2,\"Items\":[],\"Groups\":[],\"Recent\":[],\"X\":abc}"}){
                    File.WriteAllText(path,bad,Encoding.UTF8);
                    bool threw=false;
                    try{Library.Read(path);}catch(InvalidDataException){threw=true;}
                    Check(threw,"json reject invalid: "+bad);
                }
            }
            TestEditing(dir);
            TestRows(dir);
            TestSearchAndDataProtection();
            TestLanguage(dir,path);
            using(var f=new Window(Library.Default(),true)){
                Snap(f,Path.Combine(dir,"window.png"));
                var click=new MouseEventArgs(MouseButtons.Left,1,5,5,0);
                Check(f.groups.Items.Count==3&&f.strip.Controls.Count==5,"defaults");
                Check(f.preview.ReadOnly&&!f.edit.Enabled&&!f.copy.Enabled&&f.list.Items.Count==0,"idle quick");
                ((Button)f.strip.Controls[3]).PerformClick();Check(f.SelectedTag=="优化"&&f.quick.Count<n,"filter");
                int before=f.quick.Count;
                ((Button)f.strip.Controls[4]).PerformClick();
                Check(f.secondFilters.Count==2&&f.quick.Count>before,"union");
                Check(Enumerable.Range(0,f.quick.Count).All(i=>f.quick[i].Tags.Contains("优化")||f.quick[i].Tags.Contains("UI")),"multi tags");
                Snap(f,Path.Combine(dir,"multi.png"));
                ((Button)f.strip.Controls[4]).PerformClick();
                ((Button)f.strip.Controls[3]).PerformClick();
                Check(f.quick.Count==n,"clear multi");
                f.quick.SelectItem(1,click);Check(!f.save.Enabled&&f.edit.Enabled&&!f.preview.ReadOnly,"single");f.quick.SelectItem(2,click);
                Check(f.save.Enabled&&f.copy.AccessibleName=="复制"&&f.copy.Enabled&&f.send.Enabled&&!f.edit.Enabled,"multiple");
                var manyChoices=Enumerable.Range(1,12).Select(i=>"2标签"+i).ToArray();
                using(var pin=new PinDialog(manyChoices,f.db.Pins)){
                    Snap(pin,Path.Combine(dir,"pins.png"));
                    var ls=pin.Controls.OfType<CheckedListBox>().Single();
                    for(int i=0;i<ls.Items.Count;i++)ls.SetItemChecked(i,true);
                    Check(ls.Items.Count>10&&ls.CheckedItems.Count==10,"pin limit");
                }
                // Regression: PruneDeletedEntries returns false when nothing deleted and clears stale transient refs.
                Check(!f.PruneDeletedEntries(),"prune no-op");
                var doomed=f.picked[0];f.menuEntry=doomed;f.rowPickerEntry=doomed;f.db.Items.Remove(doomed);
                Check(f.PruneDeletedEntries()&&f.picked.Count==1&&!f.picked.Contains(doomed)&&f.menuEntry==null&&f.rowPickerEntry==null,"prune deleted picked and refs");
                f.db.Items.Insert(1,doomed);f.picked.Insert(0,doomed);f.SelectionChanged(true);
                Check(f.picked.Count==2,"quick add");
                Snap(f,Path.Combine(dir,"picked.png"));f.quick.SelectItem(2,click);f.quick.SelectItem(1,click);
                Check(f.picked.Count==0&&f.preview.Text==""&&f.Current==null&&!f.starButton.Enabled&&!f.edit.Enabled,"quick remove");
                f.quick.SelectItem(0,click);f.Tab(1);f.tags.SelectedItem="组合";Check(f.list.Items.Count==sets,"combo tag");
                f.groups.SelectedItem=Library.DefaultGroup;f.list.SelectedIndex=0;f.Toggle(f.Current);Check(f.picked.Count==2,"cross group");
                Check(f.preview.Text==String.Join("\r\n",f.picked.Select(x=>x.Body)),"join");
                Snap(f,Path.Combine(dir,"combo.png"));
                f.search.Text="不存在的关键词";Check(f.list.Items.Count==0&&f.picked.Count==2,"empty");
                f.ResetFilters();Check(f.list.Items.Count==n,"reset");
                // Regression: SyncBox case-insensitive tag and literal "所有" group.
                f.secondFilters.Add("debug");f.SyncBox(f.tags,f.secondFilters,true);
                Check(f.tags.SelectedIndex>0&&f.SelectedTag=="Debug","sync ignore case");
                f.db.AddGroup("所有");f.Reload(false,null);
                f.firstFilters.Add("所有");f.SyncBox(f.groups,f.firstFilters,false);
                Check(f.groups.SelectedIndex>0&&f.Group=="所有","sync literal all");
                f.db.Groups.Remove("所有");f.ResetFilters();
                // Regression: Up/Down in search on Quick tab navigates Quick chips without selecting hidden list item.
                f.Tab(0);f.ActiveControl=f.search;
                Message km=new Message();
                Check(f.ProcessCmdKey(ref km,Keys.Down)&&f.list.SelectedIndex==-1&&f.quick.FocusedIndex==0,"quick search down focuses first chip");
                Check(f.ProcessCmdKey(ref km,Keys.Down)&&f.list.SelectedIndex==-1&&f.quick.FocusedIndex==1,"quick search down advances chip");
                // Regression: Esc clears non-empty search before collapsing; Enter copies focused/first Quick match (without touching clipboard in --test).
                f.search.Text="调试";
                Check(f.quick.Count>1&&f.quick.FocusedIndex==-1,"quick search matches and resets focus");
                f.ClearSelection();
                f.ActiveControl=f.search;
                Check(f.ProcessCmdKey(ref km,Keys.Escape)&&f.search.Text=="","esc clears search first");
                string copiedText=null;
                f.TestCopyHook=s=>copiedText=s;
                try{
                    f.search.Text="全量检查";f.ActiveControl=f.search;
                    Check(f.ProcessCmdKey(ref km,Keys.Enter)&&f.status.Text=="已复制"&&copiedText==f.quick[0].Body,"quick search enter copies first match");
                    f.search.Text="调试";f.ActiveControl=f.search;
                    f.ProcessCmdKey(ref km,Keys.Down);f.ProcessCmdKey(ref km,Keys.Down);
                    Check(f.quick.FocusedIndex==1,"quick search down picks second match");
                    copiedText=null;
                    Check(f.ProcessCmdKey(ref km,Keys.Enter)&&copiedText==f.quick[1].Body,"quick search enter copies focused match");
                }finally{f.TestCopyHook=null;}
                f.search.Clear();
                // QuickPanel keyboard navigation via ProcessCmdKey (Right/Left/Down/Up/Space/Enter).
                f.ActiveControl=f.quick;
                Check(f.ProcessCmdKey(ref km,Keys.Right)&&f.quick.FocusedIndex==0,"quick panel focus start");
                Check(f.ProcessCmdKey(ref km,Keys.Right)&&f.quick.FocusedIndex==1,"quick panel right");
                Check(f.ProcessCmdKey(ref km,Keys.Left)&&f.quick.FocusedIndex==0,"quick panel left");
                Check(f.ProcessCmdKey(ref km,Keys.Down)&&f.quick.FocusedIndex>0,"quick panel down moves to next row");
                int row2=f.quick.FocusedIndex;
                Check(f.ProcessCmdKey(ref km,Keys.Up)&&f.quick.FocusedIndex<row2,"quick panel up moves to previous row");
                f.ClearSelection();
                f.ActiveControl=f.quick;
                Check(f.ProcessCmdKey(ref km,Keys.Right)&&f.ProcessCmdKey(ref km,Keys.Right)&&f.quick.FocusedIndex==1,"quick panel focus second");
                Check(f.ProcessCmdKey(ref km,Keys.Space)&&f.picked.Count==1&&f.picked[0]==f.quick[1],"quick panel space toggles focused chip");
                f.TestCopyHook=s=>copiedText=s;
                try{
                    copiedText=null;
                    Check(f.ProcessCmdKey(ref km,Keys.Enter)&&copiedText==f.quick[1].Body,"quick panel enter copies selection");
                }finally{f.TestCopyHook=null;}
                f.ClearSelection();
                // Regression: Ctrl+A selects all in multiline preview TextBox.
                f.quick.SelectItem(0,click);
                f.ActiveControl=f.preview;f.preview.Select(0,0);
                Check(f.ProcessCmdKey(ref km,Keys.Control|Keys.A)&&f.preview.SelectionLength==f.preview.TextLength&&f.preview.TextLength>0,"multiline preview Ctrl+A");
                // Regression: queued mouse-down on optionsButton after menu close is drained cleanly without triggering click.
                int optClicks=0;
                EventHandler onOpt=(os,oe)=>optClicks++;
                f.optionsButton.Click+=onOpt;
                try{
                    PostMessage(f.optionsButton.Handle,0x201,(IntPtr)1,(IntPtr)((10<<16)|10));
                    PostMessage(f.optionsButton.Handle,0x202,IntPtr.Zero,(IntPtr)((10<<16)|10));
                    f.SuppressToggleReopen(f.optionsButton);
                    Application.DoEvents();
                    Check(optClicks==0,"drain optionsButton reopen click");
                }finally{f.optionsButton.Click-=onOpt;}
                // Regression: Quick tab preview splitter resizes preview cleanly, clamps on resize, preserves across tabs, and resets on double-click.
                f.Size=new Size(U(390),U(509));
                f.Tab(0);
                f.ClearSelection();
                f.quick.SelectItem(12,click);
                int defaultPreviewH=f.preview.Height,defaultQuickH=f.quick.Height;
                Check(f.quickSplit.Visible&&f.quick.Bottom==f.quickSplit.Top&&f.quickSplit.Bottom==f.desc.Top,"default quick splitter geometry");
                f.db.QuickH=220;f.LayoutQuickBody();
                Check(f.preview.Height>defaultPreviewH+U(80)&&f.quick.Height<defaultQuickH&&f.quick.Bottom==f.quickSplit.Top&&f.quickSplit.Bottom==f.desc.Top,"tall quick preview layout");
                int splitLayouts=f.quick.LayoutCount;
                f.db.QuickH=120;f.LayoutQuickBody();
                int afterNoScrollLayouts=f.quick.LayoutCount;
                f.db.QuickH=130;f.LayoutQuickBody();
                Check(f.quick.LayoutCount==afterNoScrollLayouts,"quick vertical resize without scrollbar toggle skips relayout (was "+splitLayouts+" -> "+afterNoScrollLayouts+" -> "+f.quick.LayoutCount+")");
                f.db.QuickH=220;f.LayoutQuickBody();
                Snap(f,Path.Combine(dir,"quick-tall.png"));
                f.Size=new Size(U(370),U(410));
                Check(f.quick.Height>=U(44)&&f.preview.Bottom==f.edit.Top-U(8)&&f.db.QuickH==220,"clamp quick splitter on small window without losing QuickH");
                f.Tab(1);Check(!f.quickSplit.Visible,"hide splitter on list tab");
                f.Size=new Size(U(390),U(509));
                f.Tab(0);Check(f.quickSplit.Visible&&f.preview.Height>defaultPreviewH+U(80),"restore custom QuickH on return to quick tab");
                f.OnSplitDoubleClick(f.quickSplit,new MouseEventArgs(MouseButtons.Left,2,5,3,0));
                Check(f.db.QuickH==0&&f.preview.Height==defaultPreviewH,"double-click splitter resets QuickH");
                f.ClearSelection();
                using(var ed=new Editor(a,d.Groups,f.AllTags))Snap(ed,Path.Combine(dir,"edit.png"));
                using(var g=new GroupsDialog(db))Snap(g,Path.Combine(dir,"groups.png"));
                using(var ed=new Editor(new Entry{Group="新组",Title="新条目",Tags="示例，中文 中文",Body="测试正文"},d.Groups,f.AllTags)){
                    Snap(ed,Path.Combine(dir,"new.png"));
                    var bodyBox=ed.Controls.OfType<TextBox>().Single(t=>t.Multiline);
                    ed.ActiveControl=bodyBox;bodyBox.Select(0,0);
                    Check(ed.TestCmdKey(Keys.Control|Keys.A)&&bodyBox.SelectionLength==bodyBox.TextLength,"editor multiline Ctrl+A");
                    Check(ed.TestCmdKey(Keys.Control|Keys.S)&&ed.DialogResult==DialogResult.OK,"editor Ctrl+S saves");
                    Check(ed.Value.Mine&&ed.Value.Tags=="示例 中文"&&ed.Value.Group=="新组","new item");
                }
            }
            string keyState;
            bool hotkeyWarning;
            using(var live=new Window(Library.Default())){
                live.Opacity=0;
                Check(live.rail==null,"lazy rail before collapse");
                live.Show();Application.DoEvents();
                Check(live.rail==null,"lazy rail after show");
                live.EnsureRail();live.rail.Opacity=0;live.rail.ByHover=false;
                hotkeyWarning=!live.registered;
                keyState=live.registered?"registered":"unavailable";
                live.db.Hot=1;live.SetHot();hotkeyWarning|=!live.registered;keyState+="  Ctrl+Alt+P="+live.registered;
                live.db.Hot=2;live.SetHot();hotkeyWarning|=!live.registered;keyState+="  Ctrl+Alt+Space="+live.registered;
                live.db.Hot=0;live.SetHot();keyState+="  Ctrl+Alt+Q="+live.registered;
                if(!live.registered){
                    hotkeyWarning=true;
                    bool result=RegisterHotKey(live.Handle,33,3,81);
                    int error=System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                    keyState+="  simple="+result+" err="+error;
                    if(result)UnregisterHotKey(live.Handle,33);
                }
                live.db.Hover=true;live.db.Pin=true;live.Watch();
                keyState+=" mouse="+live.listening;
                Check(!live.rail.ContextMenu.MenuItems.Cast<MenuItem>().Any(x=>x.Text=="收起"),"rail menu omits collapse");
                Check(live.tray.ContextMenu.MenuItems.Cast<MenuItem>().Any(x=>x.Text=="收起"),"tray menu keeps collapse");
                live.Location=new Point(200,150);
                var client=new Rectangle(0,0,1600,980);
                Check(live.ButtonPosition(client)==new Point(live.Left+live.RailOffset.X,live.Top+live.RailOffset.Y),"floating anchor");
                live.Left=0;Check(live.ButtonPosition(client).X==0,"left edge");
                live.Left=client.Width-live.Width;Check(live.ButtonPosition(client).X==client.Width-live.rail.Width,"right edge");
                live.OutsidePress(true);Check(live.Visible,"inside");
                live.OutsidePress(false);Application.DoEvents();
                Check(!live.Visible&&live.idleTrim.Enabled,"outside arms idle trim");
                live.TrimMemory();
                Check(!live.idleTrim.Enabled,"trim disarms timer");
                Check(live.rail.Width==2*live.mini.Width&&live.rail.Height==2*live.mini.Height,"double rail size "+live.rail.Size);
                using(var b=new Bitmap(live.rail.Width,live.rail.Height)){live.rail.DrawToBitmap(b,live.rail.ClientRectangle);b.Save(Path.Combine(dir,"rail.png"));}
                live.HoverPanel();Application.DoEvents();
                Check(live.Visible&&!live.rail.Visible&&live.passiveOpen&&!live.idleTrim.Enabled,"hover cancels idle trim");
                Check(!IsPress(0)&&!IsPress(2)&&!IsPress(0x400)&&IsPress(1)&&IsPress(4),"button flags");
                live.OutsidePress(true);Check(live.Visible,"hover inside");
                live.OutsidePress(false);Application.DoEvents();
                Check(!live.Visible&&live.rail.Visible,"outside after hover");
                live.Remember();live.dirty=false;live.Remember();Check(!live.dirty,"remember no-op");
                live.OpenPanel();Application.DoEvents();
                Check(live.Visible&&!live.rail.Visible,"wake");
                live.Close();Check(!live.Visible&&!live.IsDisposed&&live.idleTrim.Enabled,"tray arms idle trim");
                live.TrimMemory();
                live.OpenPanel();Check(live.Visible&&!live.idleTrim.Enabled,"restore");
                live.Quit();Check(live.IsDisposed,"exit");
            }
            File.WriteAllText(log,"PASS  bits="+(IntPtr.Size*8)+"  phrases="+(n-sets)+"  combos="+sets+"  groups="+(d.Groups.Count-1)+"  dpi="+ScaleFactor+"  Ctrl+Alt+Q="+keyState+(hotkeyWarning?"\r\nWARN: One or more global shortcuts could not be registered. Verify on an interactive desktop.":""));
            return 0;
        }catch(Exception ex){File.WriteAllText(log,ex.ToString());return 2;}
    }

    sealed class CustomPasteBox:Control {
        public string Buffer { get; set; }
        public int PasteCount { get; set; }
        public int EnterCount { get; set; }
        public Action OnPaste;
        public CustomPasteBox(){
            Buffer="";
            SetStyle(ControlStyles.Selectable|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
            TabStop=true;BackColor=Color.White;
        }
        protected override bool IsInputKey(Keys keyData){
            if((keyData&Keys.KeyCode)==Keys.Enter)return true;
            return base.IsInputKey(keyData);
        }
        protected override void OnKeyDown(KeyEventArgs e){
            if(e.Control&&!e.Shift&&!e.Alt&&e.KeyCode==Keys.V){
                string text=Clipboard.ContainsText(TextDataFormat.UnicodeText)?Clipboard.GetText(TextDataFormat.UnicodeText):"";
                Buffer+=text;
                PasteCount++;
                e.Handled=true;e.SuppressKeyPress=true;
                Invalidate();
                if(OnPaste!=null)OnPaste();
                return;
            }
            if(!e.Control&&!e.Shift&&!e.Alt&&e.KeyCode==Keys.Enter){
                EnterCount++;
                e.Handled=true;e.SuppressKeyPress=true;
                Invalidate();
                return;
            }
            base.OnKeyDown(e);
        }
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(Focused?Color.Ivory:Color.White);
            e.Graphics.DrawRectangle(Pens.Gray,0,0,Width-1,Height-1);
            TextRenderer.DrawText(e.Graphics,Buffer,Font,ClientRectangle,Color.Black,TextFormatFlags.WordBreak);
        }
    }
    static string B64(string s){return Convert.ToBase64String(Encoding.UTF8.GetBytes(s??""));}
    static string UnB64(string s){return Encoding.UTF8.GetString(Convert.FromBase64String(s));}
    static bool WaitUntil(Func<bool> cond,int timeoutMs){
        var sw=Stopwatch.StartNew();
        while(sw.ElapsedMilliseconds<timeoutMs){
            Application.DoEvents();
            if(cond())return true;
            Thread.Sleep(10);
        }
        Application.DoEvents();
        return cond();
    }
    static async Task<bool> WaitUntilAsync(Func<bool> cond,int timeoutMs){
        var sw=Stopwatch.StartNew();
        while(sw.ElapsedMilliseconds<timeoutMs){
            if(cond())return true;
            await Task.Delay(15);
        }
        return cond();
    }
    static int RunReceiver(){
        var formA=new Form{Text="Leitschm-Receiver-A",StartPosition=FormStartPosition.Manual,Location=new Point(40,40),Size=new Size(340,260),ShowInTaskbar=true};
        var nativeBox=new TextBox{Multiline=true,AcceptsReturn=true,Bounds=new Rectangle(8,8,300,56)};
        var readOnlyBox=new TextBox{Multiline=true,ReadOnly=true,Text="只读原文",Bounds=new Rectangle(8,70,300,48)};
        var customBox=new CustomPasteBox{Bounds=new Rectangle(8,124,300,80)};
        formA.Controls.AddRange(new Control[]{nativeBox,readOnlyBox,customBox});
        int nativeEnterA=0,readonlyPasteA=0,readonlyEnterA=0;
        nativeBox.KeyDown+=(s,e)=>{if(!e.Control&&!e.Shift&&!e.Alt&&e.KeyCode==Keys.Enter)nativeEnterA++;};
        readOnlyBox.KeyDown+=(s,e)=>{
            if(e.Control&&e.KeyCode==Keys.V)readonlyPasteA++;
            if(!e.Control&&!e.Shift&&!e.Alt&&e.KeyCode==Keys.Enter)readonlyEnterA++;
        };

        var formB=new Form{Text="Leitschm-Receiver-B",StartPosition=FormStartPosition.Manual,Location=new Point(400,40),Size=new Size(340,220),ShowInTaskbar=true};
        var customBoxB=new CustomPasteBox{Bounds=new Rectangle(8,8,300,150)};
        formB.Controls.Add(customBoxB);

        Form popup=null;TextBox popupBox=null;
        bool switchOnPaste=false,switchOnActivate=false;
        var switchTimer=new System.Windows.Forms.Timer{Interval=35};
        switchTimer.Tick+=(s,e)=>{
            switchTimer.Stop();
            SetForegroundWindow(formB.Handle);formB.Activate();customBoxB.Focus();
        };
        customBox.OnPaste=()=>{
            if(switchOnPaste){switchOnPaste=false;switchTimer.Interval=40;switchTimer.Start();}
        };
        formA.Activated+=(s,e)=>{
            if(switchOnActivate){switchOnActivate=false;switchTimer.Interval=25;switchTimer.Start();}
        };

        formA.Shown+=(s,e)=>{
            formB.Show();
            formA.Activate();customBox.Focus();
            Console.Out.WriteLine("READY "+GetCurrentProcessId()+" "+formA.Handle.ToInt64()+" "+formB.Handle.ToInt64());
            Console.Out.Flush();
            var reader=new Thread(()=>{
                string line;
                while((line=Console.In.ReadLine())!=null){
                    string cmd=line.Trim();
                    if(cmd=="QUIT")break;
                    string reply="ERR";
                    try{
                        formA.Invoke((Action)(()=>{
                            var parts=cmd.Split(' ');
                            if(parts[0]=="ALLOW"&&parts.Length==2){
                                AllowSetForegroundWindow(UInt32.Parse(parts[1]));
                                reply="OK";
                            }else if(parts[0]=="CLEAR"){
                                switchTimer.Stop();switchOnPaste=false;switchOnActivate=false;
                                nativeBox.Clear();nativeEnterA=0;
                                readOnlyBox.Text="只读原文";readonlyPasteA=0;readonlyEnterA=0;
                                customBox.Buffer="";customBox.PasteCount=0;customBox.EnterCount=0;
                                customBoxB.Buffer="";customBoxB.PasteCount=0;customBoxB.EnterCount=0;
                                if(popupBox!=null)popupBox.Clear();
                                reply="OK";
                            }else if(parts[0]=="OPEN_POPUP"){
                                if(popup==null){
                                    popup=new Form{Text="Leitschm-Popup",StartPosition=FormStartPosition.Manual,Location=new Point(80,100),Size=new Size(260,120),ShowInTaskbar=false};
                                    popupBox=new TextBox{Multiline=true,Bounds=new Rectangle(8,8,220,60)};
                                    popup.Controls.Add(popupBox);
                                    popup.Show(formA);
                                }
                                SetForegroundWindow(popup.Handle);popup.Activate();popupBox.Focus();
                                reply="OK "+popup.Handle.ToInt64();
                            }else if(parts[0]=="CLOSE_POPUP"){
                                if(popup!=null){popup.Close();popup.Dispose();popup=null;popupBox=null;}
                                reply="OK";
                            }else if(parts[0]=="FOCUS"&&parts.Length==3){
                                Form targetForm=parts[1]=="B"?formB:parts[1]=="P"?popup:formA;
                                Control targetCtrl=parts[1]=="B"?(Control)customBoxB:parts[1]=="P"?(Control)popupBox:
                                    parts[2]=="native"?(Control)nativeBox:parts[2]=="readonly"?(Control)readOnlyBox:(Control)customBox;
                                SetForegroundWindow(targetForm.Handle);targetForm.Activate();targetCtrl.Focus();
                                WaitUntil(()=>GetForegroundWindow()==targetForm.Handle,400);
                                reply="OK "+GetForegroundWindow().ToInt64();
                            }else if(parts[0]=="SWITCH_B_ON_PASTE"){
                                switchOnPaste=true;reply="OK";
                            }else if(parts[0]=="SWITCH_B_ON_ACTIVATE"){
                                switchOnActivate=true;reply="OK";
                            }else if(parts[0]=="STATE"){
                                reply="STATE "+String.Join("|",new[]{
                                    B64(nativeBox.Text),nativeEnterA.ToString(),
                                    B64(readOnlyBox.Text),readonlyPasteA.ToString(),readonlyEnterA.ToString(),
                                    B64(customBox.Buffer),customBox.PasteCount.ToString(),customBox.EnterCount.ToString(),
                                    B64(customBoxB.Buffer),customBoxB.PasteCount.ToString(),customBoxB.EnterCount.ToString(),
                                    B64(popupBox!=null?popupBox.Text:"")
                                });
                            }
                        }));
                    }catch(Exception ex){reply="ERR "+ex.Message;}
                    Console.Out.WriteLine(reply);
                    Console.Out.Flush();
                }
                try{
                    if(!formA.IsDisposed)formA.BeginInvoke((Action)(()=>{
                        switchTimer.Stop();switchTimer.Dispose();
                        if(popup!=null){popup.Close();popup.Dispose();}
                        if(!formB.IsDisposed)formB.Close();
                        formA.Close();
                    }));
                }catch(Exception){}
            }){IsBackground=true};
            reader.Start();
        };
        Application.Run(formA);
        return 0;
    }
    sealed class ReceiverState {
        public string NativeA,ReadOnlyA,CustomA,CustomB,PopupA;
        public int NativeEnterA,ReadOnlyPasteA,ReadOnlyEnterA,PasteA,EnterA,PasteB,EnterB;
        public static ReceiverState Parse(string line){
            Check(line!=null&&line.StartsWith("STATE "),"bad receiver state: "+line);
            var p=line.Substring(6).Split('|');
            Check(p.Length==12,"receiver state field count");
            return new ReceiverState{
                NativeA=UnB64(p[0]),NativeEnterA=Int32.Parse(p[1]),
                ReadOnlyA=UnB64(p[2]),ReadOnlyPasteA=Int32.Parse(p[3]),ReadOnlyEnterA=Int32.Parse(p[4]),
                CustomA=UnB64(p[5]),PasteA=Int32.Parse(p[6]),EnterA=Int32.Parse(p[7]),
                CustomB=UnB64(p[8]),PasteB=Int32.Parse(p[9]),EnterB=Int32.Parse(p[10]),
                PopupA=UnB64(p[11])
            };
        }
    }
    static int TestSendE2E(string dir){
        Directory.CreateDirectory(dir);
        T.En=false;SyncFont();
        string log=Path.Combine(dir,"send-result.txt");
        ClipboardSnapshot userClip=CaptureClipboard();
        if(userClip==null||userClip.Empty){
            if(userClip!=null)userClip.Dispose();
            File.WriteAllText(log,"Cannot back up clipboard. Send tests skipped.");
            return 2;
        }
        Process proc=null;
        try{
            var psi=new ProcessStartInfo(Application.ExecutablePath,"--receiver"){
                UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,CreateNoWindow=false
            };
            proc=Process.Start(psi);
            string readyLine=proc.StandardOutput.ReadLine();
            Check(readyLine!=null&&readyLine.StartsWith("READY "),"receiver start: "+readyLine);
            var readyParts=readyLine.Split(' ');
            uint recvPid=UInt32.Parse(readyParts[1]);
            IntPtr hwndA=new IntPtr(Int64.Parse(readyParts[2]));
            IntPtr hwndB=new IntPtr(Int64.Parse(readyParts[3]));

            Func<string,string> rpc=cmd=>{
                proc.StandardInput.WriteLine(cmd);
                proc.StandardInput.Flush();
                string ans=proc.StandardOutput.ReadLine();
                Check(ans!=null&&!ans.StartsWith("ERR"),"receiver cmd "+cmd+" => "+ans);
                return ans;
            };
            Func<string,string,Task> focusRecv=async (win,ctrl)=>{
                AllowSetForegroundWindow(recvPid);
                string ans=rpc("FOCUS "+win+" "+ctrl);
                IntPtr expected=win=="B"?hwndB:hwndA;
                // A background test runner may need the receiver activated once by the desktop.
                int timeout=ctrl=="native"?15000:1000;
                if(win!="P")Check(await WaitUntilAsync(()=>GetForegroundWindow()==expected,timeout),"focus receiver "+win+" "+ctrl+" fg="+GetForegroundWindow()+" ans="+ans);
                await Task.Delay(40);
            };

            Exception runError=null;
            using(var f=new Window(Library.Default(),true)){
                f.StartPosition=FormStartPosition.Manual;
                f.Location=new Point(40,340);
                f.Size=new Size(U(390),U(430));
                f.TopMost=true;
                f.Shown+=async (sender,ev)=>{
                    try{
                        f.StartTargetTracking();
                        await Task.Delay(30);

                        const string sample="中文测试\r\nHello 😀\r\n第三行";
                        Action<string> loadSample=txt=>{
                            f.ClearSelection();
                            f.quick.SelectItem(0,new MouseEventArgs(MouseButtons.Left,1,5,5,0));
                            f.preview.Text=txt;
                        };
                        Func<Task> clickBackgroundSend=async ()=>{
                            Check(GetForegroundWindow()==hwndA,"test receiver must still own focus");
                            const int activate=(0x201<<16)|1,point=(10<<16)|12;
                            Check(TestMessage(f.send.Handle,0x21,f.Handle.ToInt32(),activate)==(IntPtr)3,"background send MA_NOACTIVATE");
                            TestMessage(f.send.Handle,0x201,1,point);
                            TestMessage(f.send.Handle,0x202,0,point);
                            Check(await WaitUntilAsync(()=>!f.sending,4000),"background send finished");
                        };
                        Func<Task> activateSender=async ()=>{
                            rpc("ALLOW "+GetCurrentProcessId());
                            SetForegroundWindow(f.Handle);f.Activate();
                            Check(await WaitUntilAsync(()=>GetForegroundWindow()==f.Handle,1000),"activate sender");
                        };

                        // 1. Native TextBox direct insert (Chinese, English, emoji, multiline, AutoEnter=false).
                        f.db.AutoEnter=false;
                        loadSample(sample);
                        rpc("CLEAR");await focusRecv("A","native");
                        await clickBackgroundSend();
                        var st=ReceiverState.Parse(rpc("STATE"));
                        Check(st.NativeA==sample&&st.NativeEnterA==0&&f.status.Text=="已写入","1 native insert: text="+st.NativeA+" enter="+st.NativeEnterA+" status="+f.status.Text);

                        // 2. Non-native custom control real Ctrl+V paste (AutoEnter=false).
                        rpc("CLEAR");await focusRecv("A","custom");
                        await clickBackgroundSend();
                        st=ReceiverState.Parse(rpc("STATE"));
                        Check(st.CustomA==sample&&st.PasteA==1&&st.EnterA==0&&f.status.Text=="已粘贴",
                            "2 custom paste: text="+st.CustomA+" paste="+st.PasteA+" enter="+st.EnterA+" status="+f.status.Text+" err="+f.TestLastSendError);

                        // 3. Consecutive second click pastes again cleanly.
                        await clickBackgroundSend();
                        st=ReceiverState.Parse(rpc("STATE"));
                        Check(st.CustomA==sample+sample&&st.PasteA==2&&st.EnterA==0,"3 double send: paste="+st.PasteA);

                        // 4. Search inside Leitschm (takes focus) then click Send restores Window A.
                        rpc("CLEAR");await focusRecv("A","custom");
                        await activateSender();
                        f.search.Focus();
                        f.search.Text=f.db.Items[0].Title.Substring(0,Math.Min(2,f.db.Items[0].Title.Length));
                        await Task.Delay(20);
                        Check(f.quick.Count>0,"4 search matched");
                        loadSample(sample);
                        f.send.PerformClick();
                        Check(await WaitUntilAsync(()=>!f.sending,4000),"4 search send finished");
                        st=ReceiverState.Parse(rpc("STATE"));
                        Check(st.CustomA==sample&&st.PasteA==1&&st.EnterA==0&&GetForegroundWindow()==hwndA,
                            "4 restore target after search: paste="+st.PasteA+" status="+f.status.Text+" err="+f.TestLastSendError);
                        f.search.Clear();await Task.Delay(20);

                        // 5. AutoEnter=true sends exactly one Enter after paste.
                        f.db.AutoEnter=true;
                        rpc("CLEAR");await focusRecv("A","custom");
                        await clickBackgroundSend();
                        st=ReceiverState.Parse(rpc("STATE"));
                        Check(st.CustomA==sample&&st.PasteA==1&&st.EnterA==1&&f.status.Text=="已按回车","5 auto enter: paste="+st.PasteA+" enter="+st.EnterA+" status="+f.status.Text);

                        // 6. Read-only native TextBox blocks paste and Enter even when AutoEnter=true.
                        rpc("CLEAR");await focusRecv("A","readonly");
                        await clickBackgroundSend();
                        st=ReceiverState.Parse(rpc("STATE"));
                        Check(st.ReadOnlyA=="只读原文"&&st.ReadOnlyPasteA==0&&st.ReadOnlyEnterA==0&&f.status.Text=="输入框只读",
                            "6 readonly guard: text="+st.ReadOnlyA+" paste="+st.ReadOnlyPasteA+" enter="+st.ReadOnlyEnterA+" status="+f.status.Text);

                        // 7. Same-PID two windows: switching to Window B during 200ms wait cancels Enter.
                        rpc("CLEAR");await focusRecv("A","custom");
                        rpc("SWITCH_B_ON_PASTE");
                        await clickBackgroundSend();
                        st=ReceiverState.Parse(rpc("STATE"));
                        Check(st.CustomA==sample&&st.PasteA==1&&st.EnterA==0&&st.PasteB==0&&st.EnterB==0&&f.status.Text=="未按回车",
                            "7 same-pid switch before enter: enterA="+st.EnterA+" pasteB="+st.PasteB+" enterB="+st.EnterB+" status="+f.status.Text);

                        // 8. Same-PID two windows: stale target A while Window B is foreground must NOT send to B.
                        rpc("CLEAR");await focusRecv("B","custom");
                        f.target=new InputTarget(hwndA,recvPid);
                        f.send.PerformClick();
                        Check(await WaitUntilAsync(()=>!f.sending,2000),"8 stale same-pid finished");
                        st=ReceiverState.Parse(rpc("STATE"));
                        Check(st.PasteB==0&&st.EnterB==0&&f.status.Text=="先点输入框","8 same-pid stale target rejected: pasteB="+st.PasteB+" status="+f.status.Text);

                        // 9. Same-PID two windows: switching to Window B during RestoreForeground cancels paste.
                        rpc("CLEAR");await focusRecv("A","custom");
                        await activateSender();
                        f.target=new InputTarget(hwndA,recvPid);
                        rpc("SWITCH_B_ON_ACTIVATE");
                        f.send.PerformClick();
                        Check(await WaitUntilAsync(()=>!f.sending,4000),"9 switch during restore finished");
                        st=ReceiverState.Parse(rpc("STATE"));
                        Check(st.PasteA==0&&st.EnterA==0&&st.PasteB==0&&st.EnterB==0,"9 switch to B during restore cancels paste: pasteA="+st.PasteA+" pasteB="+st.PasteB);

                        // 10. Owned popup of Window A still succeeds via GetLastActivePopup.
                        f.db.AutoEnter=false;
                        rpc("CLEAR");
                        AllowSetForegroundWindow(recvPid);
                        string popAns=rpc("OPEN_POPUP");
                        IntPtr hwndP=new IntPtr(Int64.Parse(popAns.Split(' ')[1]));
                        Check(await WaitUntilAsync(()=>GetForegroundWindow()==hwndP,1000),"10 popup foreground");
                        await activateSender();
                        f.target=new InputTarget(hwndA,recvPid);
                        f.send.PerformClick();
                        Check(await WaitUntilAsync(()=>!f.sending,4000),"10 popup send finished");
                        st=ReceiverState.Parse(rpc("STATE"));
                        Check(st.PopupA==sample,"10 owned popup insert: text="+st.PopupA+" status="+f.status.Text+" err="+f.TestLastSendError);
                        rpc("CLOSE_POPUP");

                        // 11. Clipboard restoration: plain text, empty, HTML rich text, and Bitmap image.
                        await WaitUntilAsync(()=>f.pendingRestore==null,1200);
                        // 11a. Plain text
                        Clipboard.SetText("保留原文123",TextDataFormat.UnicodeText);
                        rpc("CLEAR");await focusRecv("A","custom");
                        await clickBackgroundSend();
                        Check(await WaitUntilAsync(()=>f.pendingRestore==null,1500),"11a restore timer");
                        Check(Clipboard.GetText(TextDataFormat.UnicodeText)=="保留原文123","11a plain text restored");

                        // 11b. Empty clipboard
                        ClearClipboard();
                        Check(Clipboard.GetDataObject().GetFormats(false).Length==0,"11b cleared");
                        rpc("CLEAR");await focusRecv("A","custom");
                        await clickBackgroundSend();
                        Check(await WaitUntilAsync(()=>f.pendingRestore==null,1500),"11b restore timer");
                        var afterEmpty=Clipboard.GetDataObject();
                        Check(afterEmpty!=null&&afterEmpty.GetFormats(false).Length==0,"11b empty clipboard restored");

                        // 11c. HTML rich text
                        const string htmlData="Version:0.9\r\nStartHTML:00000097\r\nEndHTML:00000177\r\nStartFragment:00000129\r\nEndFragment:00000145\r\n<html><body><!--StartFragment--><b>富文本</b><!--EndFragment--></body></html>";
                        var richObj=new DataObject();
                        richObj.SetData(DataFormats.UnicodeText,true,"富文本");
                        richObj.SetData(DataFormats.Html,false,htmlData);
                        Clipboard.SetDataObject(richObj,true,5,30);
                        string originalHtml=Clipboard.GetText(TextDataFormat.Html);
                        Check(originalHtml.TrimEnd('\0')==htmlData,"11c HTML fixture length="+originalHtml.Length);
                        rpc("CLEAR");await focusRecv("A","custom");
                        await clickBackgroundSend();
                        Check(await WaitUntilAsync(()=>f.pendingRestore==null,1500),"11c restore timer");
                        var afterRich=Clipboard.GetDataObject();
                        Check(afterRich!=null&&(string)afterRich.GetData(DataFormats.UnicodeText)=="富文本"&&
                              Clipboard.GetText(TextDataFormat.Html)==originalHtml,"11c HTML restore lengths "+originalHtml.Length+"/"+Clipboard.GetText(TextDataFormat.Html).Length);
                        Check(ReceiverState.Parse(rpc("STATE")).PasteA==1,"11c paste expected");

                        // 11d. Bitmap image
                        using(var bmp=new Bitmap(16,16)){
                            bmp.SetPixel(2,2,Color.FromArgb(12,34,56));
                            Clipboard.SetImage(bmp);
                        }
                        rpc("CLEAR");await focusRecv("A","custom");
                        await clickBackgroundSend();
                        Check(await WaitUntilAsync(()=>f.pendingRestore==null,1500),"11d restore timer");
                        Check(Clipboard.ContainsImage(),"11d image restored present");
                        using(var got=Clipboard.GetImage() as Bitmap){
                            Check(got!=null&&got.Width==16&&got.Height==16&&got.GetPixel(2,2).ToArgb()==Color.FromArgb(12,34,56).ToArgb(),
                                "11d image pixel preserved");
                        }

                        // 11e. PNG + Bitmap screenshot avoids duplicating Bitmap while snapshotted and still restores both formats.
                        using(var bmp=new Bitmap(16,16))
                        using(var pngStream=new MemoryStream()){
                            bmp.SetPixel(3,4,Color.FromArgb(78,90,123));
                            bmp.Save(pngStream,System.Drawing.Imaging.ImageFormat.Png);
                            var imgObj=new DataObject();
                            imgObj.SetData(DataFormats.Bitmap,true,bmp);
                            imgObj.SetData(PngClipboardFormat,false,new MemoryStream(pngStream.ToArray()));
                            Clipboard.SetDataObject(imgObj,true,5,30);
                        }
                        using(var snap=CaptureClipboard()){
                            Check(snap!=null&&snap.Png!=null&&snap.Image==null,"11e png snapshot skips duplicate bitmap");
                        }
                        rpc("CLEAR");await focusRecv("A","custom");
                        await clickBackgroundSend();
                        Check(await WaitUntilAsync(()=>f.pendingRestore==null,1500),"11e restore timer");
                        var afterPng=Clipboard.GetDataObject();
                        Check(afterPng!=null&&afterPng.GetDataPresent(PngClipboardFormat,false)&&Clipboard.ContainsImage(),"11e both PNG and Bitmap restored");
                        using(var got=Clipboard.GetImage() as Bitmap){
                            Check(got!=null&&got.Width==16&&got.Height==16&&got.GetPixel(3,4).ToArgb()==Color.FromArgb(78,90,123).ToArgb(),
                                "11e restored bitmap pixel matches PNG");
                        }

                        // 12. Closing/flushing while clipboard restore is pending restores immediately.
                        Clipboard.SetText("退出立即恢复",TextDataFormat.UnicodeText);
                        rpc("CLEAR");await focusRecv("A","custom");
                        await clickBackgroundSend();
                        Check(f.pendingRestore!=null,"12 pending restore armed");
                        f.FlushPendingClipboardRestore();
                        Check(f.pendingRestore==null&&Clipboard.GetText(TextDataFormat.UnicodeText)=="退出立即恢复","12 flush restores clipboard");

                        // 13. An unsupported format must block both paste and auto-Enter.
                        var custom=new DataObject();
                        const string privateFormat="Leitschm.Test.Private";
                        custom.SetData(privateFormat,false,new MemoryStream(new byte[]{1}));
                        Clipboard.SetDataObject(custom,true,3,30);
                        uint seq=GetClipboardSequenceNumber();
                        f.db.AutoEnter=true;
                        rpc("CLEAR");await focusRecv("A","custom");
                        await clickBackgroundSend();
                        st=ReceiverState.Parse(rpc("STATE"));
                        Check(st.PasteA==0&&st.EnterA==0&&f.status.Text=="无法备份剪贴板"&&
                              GetClipboardSequenceNumber()==seq&&Clipboard.GetDataObject().GetDataPresent(privateFormat,false),
                              "13 unsupported clipboard unchanged");
                    }catch(Exception ex){
                        runError=ex;
                    }finally{
                        f.Close();
                    }
                };
                Application.Run(f);
            }
            if(runError!=null)throw runError;
            proc.StandardInput.WriteLine("QUIT");
            proc.StandardInput.Flush();
            proc.WaitForExit(3000);
            File.WriteAllText(log,"PASS  send-e2e  bits="+(IntPtr.Size*8)+"  scenarios=13");
            return 0;
        }catch(Exception ex){
            File.WriteAllText(log,ex.ToString());
            return 2;
        }finally{
            try{
                if(proc!=null&&!proc.HasExited){proc.Kill();proc.WaitForExit(1000);}
                if(proc!=null)proc.Dispose();
            }catch(Exception){}
            if(userClip!=null){
                try{
                    if(userClip.WasEmpty)ClearClipboard();
                    else if(!userClip.Empty)Clipboard.SetDataObject(BuildTransientClipboardData(null,userClip),true,3,30);
                }catch(Exception){}
                userClip.Dispose();
            }
        }
    }
}
}
#endif
