#if CHECK
using System;
using System.IO;
using System.Drawing;
using System.Linq;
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
        System.Threading.Tasks.Task.Run(async ()=>{
            int writes=0,enters=0;
            Func<System.Threading.Tasks.Task<bool>> write=()=>{writes++;return System.Threading.Tasks.Task.FromResult(true);};
            Func<System.Threading.Tasks.Task<bool>> enterTask=()=>{enters++;return System.Threading.Tasks.Task.FromResult(true);};
            Check(await WriteThenEnter(false,write,enterTask)==SendResult.Inserted&&writes==1&&enters==0,"write only");
            Check(await WriteThenEnter(true,write,enterTask)==SendResult.Entered&&writes==2&&enters==1,"one Enter");
            Check(await WriteThenEnter(true,()=>System.Threading.Tasks.Task.FromResult(false),enterTask)==SendResult.Failed&&enters==1,"no Enter on failure");
            Check(await WriteThenEnter(true,write,()=>System.Threading.Tasks.Task.FromResult(false))==SendResult.Stopped,"cancel Enter after focus loss");
        }).GetAwaiter().GetResult();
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
            // Multi-select delete removes picked items, drafts, and Recent ids together.
            var extra1=new Entry{Id="del-1",Title="批量删1",Group="新分组",Body="内容1",Tags="UI",Mine=true};
            var extra2=new Entry{Id="del-2",Title="批量删2",Group="新分组",Body="内容2",Tags="UI",Mine=true};
            db.Items.Add(extra1);db.Items.Add(extra2);db.Touch("del-1");db.Touch("del-2");
            f.Reload(false,null);f.Toggle(extra1);f.preview.Text="草稿1";f.Toggle(extra2);
            f.RemoveEntries(new List<Entry>(f.picked));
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
    static int Test(string dir){
        Directory.CreateDirectory(dir);
        string log=Path.Combine(dir,"result.txt");string path=Path.Combine(dir,"test.json");
        try{
            var d=Library.Default();int n=d.Items.Count;int sets=d.Items.Count(p=>p.Combo);
            Check(n==10&&sets==2&&d.AllTags().Length==4,"seed count and tags");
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
            var settings=Library.Default();settings.AutoEnter=true;settings.Save(path,false);
            Check(Library.Read(path).AutoEnter,"persist auto Enter setting");
            File.WriteAllText(path,File.ReadAllText(path).Replace("\"AutoEnter\":true","\"PasteOnly\":false"));
            Check(!Library.Read(path).AutoEnter,"legacy defaults to insert only");
            TestEditing(dir);
            TestRows(dir);
            using(var f=new Window(Library.Default(),true)){
                Snap(f,Path.Combine(dir,"window.png"));
                var click=new MouseEventArgs(MouseButtons.Left,1,5,5,0);
                Check(f.groups.Items.Count==2&&f.strip.Controls.Count==5,"defaults");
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
                // Regression: PruneDeletedEntries returns false when nothing deleted and true when picked item removed.
                Check(!f.PruneDeletedEntries(),"prune no-op");
                var doomed=f.picked[0];f.db.Items.Remove(doomed);
                Check(f.PruneDeletedEntries()&&f.picked.Count==1&&!f.picked.Contains(doomed),"prune deleted picked");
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
                // Regression: Up/Down in search on Quick tab must not select hidden list item.
                f.Tab(0);f.search.Focus();
                Message km=new Message();
                Check(!f.ProcessCmdKey(ref km,Keys.Down)&&f.list.SelectedIndex==-1,"quick arrow ignored");
                using(var ed=new Editor(a,d.Groups,f.AllTags))Snap(ed,Path.Combine(dir,"edit.png"));
                using(var g=new GroupsDialog(db))Snap(g,Path.Combine(dir,"groups.png"));
                using(var ed=new Editor(new Entry{Group="新组",Title="新条目",Tags="示例，中文 中文",Body="测试正文"},d.Groups,f.AllTags)){
                    Snap(ed,Path.Combine(dir,"new.png"));
                    ed.Controls.OfType<Button>().Single(b=>b.Text=="保存").PerformClick();
                    Check(ed.Value.Mine&&ed.Value.Tags=="示例 中文"&&ed.Value.Group=="新组","new item");
                }
            }
            string keyState;
            using(var live=new Window(Library.Default())){
                live.Opacity=0;live.rail.Opacity=0;live.rail.ByHover=false;
                live.Show();Application.DoEvents();
                keyState=live.registered?"registered":"in use";
                live.db.Hot=1;live.SetHot();keyState+="  Ctrl+Alt+P="+live.registered;
                live.db.Hot=2;live.SetHot();keyState+="  Ctrl+Alt+Space="+live.registered;
                live.db.Hot=0;live.SetHot();keyState+="  Ctrl+Alt+Q="+live.registered;
                if(!live.registered){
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
                Check(!live.Visible,"outside");
                Check(live.rail.Width==2*live.mini.Width&&live.rail.Height==2*live.mini.Height,"double rail size "+live.rail.Size);
                using(var b=new Bitmap(live.rail.Width,live.rail.Height)){live.rail.DrawToBitmap(b,live.rail.ClientRectangle);b.Save(Path.Combine(dir,"rail.png"));}
                live.HoverPanel();Application.DoEvents();
                Check(live.Visible&&!live.rail.Visible&&live.passiveOpen,"hover");
                Check(!IsPress(0)&&!IsPress(2)&&!IsPress(0x400)&&IsPress(1)&&IsPress(4),"button flags");
                live.OutsidePress(true);Check(live.Visible,"hover inside");
                live.OutsidePress(false);Application.DoEvents();
                Check(!live.Visible&&live.rail.Visible,"outside after hover");
                live.Remember();live.dirty=false;live.Remember();Check(!live.dirty,"remember no-op");
                live.OpenPanel();Application.DoEvents();
                Check(live.Visible&&!live.rail.Visible,"wake");
                live.Close();Check(!live.Visible&&!live.IsDisposed,"tray");
                live.OpenPanel();Check(live.Visible,"restore");
                live.Quit();Check(live.IsDisposed,"exit");
            }
            File.WriteAllText(log,"PASS  bits="+(IntPtr.Size*8)+"  phrases="+(n-sets)+"  combos="+sets+"  groups="+(d.Groups.Count-1)+"  dpi="+ScaleFactor+"  Ctrl+Alt+Q="+keyState);
            return 0;
        }catch(Exception ex){File.WriteAllText(log,ex.ToString());return 2;}
    }
}
}
#endif
