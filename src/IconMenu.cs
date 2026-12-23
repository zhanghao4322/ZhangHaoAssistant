using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Xml.Linq;
using System.Linq;
using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

partial class Launch
{
    [DllImport("user32.dll")]
    static extern uint GetClipboardSequenceNumber();
    XElement copiedEntry;
    uint copiedSequence;
    XElement SelectedEntry { get { return grid.SelectedItems.Count==1 ? grid.SelectedItems[0].Tag as XElement : null; } }

    DataObject CopyData(XElement x)
    {
        var data = new DataObject();
        string path=x.Value;
        if (!appId(path) && (File.Exists(path)||Directory.Exists(path))) {
            data.SetFileDropList(new StringCollection { path });
        }
        data.SetText(appId(path) ? appsPrefix+path : path,TextDataFormat.UnicodeText);
        return data;
    }

    void CopyEntry(XElement x)
    {
        Clipboard.SetDataObject(CopyData(x),true,5,50);
        copiedSequence=GetClipboardSequenceNumber();
        copiedEntry=new XElement(x);
    }

    bool CanPasteEntry()
    {
        // Never deserialize clipboard content. Only reuse our own snapshot while it is still current.
        return copiedEntry!=null && current!=null && copiedSequence!=0 && GetClipboardSequenceNumber()==copiedSequence
            && (current!=folders||Directory.Exists(copiedEntry.Value));
    }

    void PasteEntry()
    {
        if (!CanPasteEntry()) return;
        if (current==folders){AddDirectory(copiedEntry.Value);return;}
        var item=current.Elements("item").FirstOrDefault(x=>SameEntry(x,copiedEntry));
        if (item==null) {item=new XElement(copiedEntry);current.Add(item);save();}
        query.Clear();refresh();
        foreach(ListViewItem row in grid.Items) if(row.Tag==item) {row.Selected=true;row.EnsureVisible();break;}
    }

    static OpenFileDialog FilePicker(bool multi, bool all)
    {
        return new OpenFileDialog {
            Title=all?"选择文件":"选择应用或快捷方式",
            Filter="应用和快捷方式|*.exe;*.lnk;*.url;*.appref-ms;*.bat;*.cmd;*.msc;*.com|所有文件|*.*",
            FilterIndex=all?2:1, CheckFileExists=true, DereferenceLinks=false,
            Multiselect=multi,RestoreDirectory=true
        };
    }

    void PickEntries(bool all)
    {
        using(var dlg=FilePicker(true,all)) if(dlg.ShowDialog(this)==DialogResult.OK)add(dlg.FileNames);
    }

    void PickFolder()
    {
        using(var dlg=new FolderBrowserDialog{Description="选择已有文件夹"})
            if (dlg.ShowDialog(this)==DialogResult.OK){
                if(current==folders)AddDirectory(dlg.SelectedPath);
                else add(new[]{dlg.SelectedPath});
            }
    }

    string ApplyEdit(XElement entry,string name,string target)
    {
        name=name.Trim();target=target.Trim().Trim('"');
        if (name.Length==0) return "请输入图标名称。";
        if (target.Length==0) return "请选择应用、快捷方式、文件或文件夹。";
        if (target.StartsWith(appsPrefix,StringComparison.OrdinalIgnoreCase))
            target=target.Substring(appsPrefix.Length);
        var updated=new XElement(entry);
        if (!String.Equals(target,entry.Value,StringComparison.Ordinal)) {
            if (appId(target)) {
                if (appName(target)==null) return "未找到该应用，请检查应用 ID。";
            } else {
                target=Environment.ExpandEnvironmentVariables(target);
                if (!Path.IsPathRooted(target) || (!File.Exists(target)&&!Directory.Exists(target)))
                    return "未找到目标，请检查路径。";
                target=Path.GetFullPath(target);
            }
            updated=ImportEntry(target,name);
            if(entry.Parent==folders&&!Directory.Exists(updated.Value))return "请选择真实的文件夹路径。";
        }
        updated.SetAttributeValue("name",name);
        if (entry.Parent.Elements("item").Any(x=>x!=entry&&(SameEntry(x,updated)||
            (entry.Parent==folders&&Directory.Exists(x.Value)&&SameDirectory(x.Value,updated.Value)))))
            return "此分组中已有相同目标。";
        entry.ReplaceAttributes(updated.Attributes());
        entry.Value=updated.Value;
        save();refresh();
        return null;
    }

    void EditEntry(XElement entry)
    {
        using(var f=new Sheet(this,"编辑图标",496,300)) {
            var name=new TextBox{Text=(string)entry.Attribute("name"),BorderStyle=BorderStyle.None,
                BackColor=surface,ForeColor=ink,Bounds=new Rectangle(10,7,434,22),AccessibleName="名称"};
            var path=new TextBox{Text=entry.Value,BorderStyle=BorderStyle.None,
                BackColor=surface,ForeColor=ink,Bounds=new Rectangle(10,7,434,22),AccessibleName="目标路径或应用 ID"};
            var namePanel=new Panel{Bounds=new Rectangle(20,94,456,35),BackColor=surface};
            var targetPanel=new Panel{Bounds=new Rectangle(20,164,456,35),BackColor=surface};
            namePanel.Controls.Add(name);targetPanel.Controls.Add(path);
            var info=new Label{Text="修改只影响助手中的图标。",Font=Small,ForeColor=muted,Bounds=new Rectangle(20,208,456,28)};
            var file=ActionButton("选文件",DialogResult.None,20,245,83);
            var folder=ActionButton("选文件夹",DialogResult.None,111,245,96);
            if(entry.Parent==folders){file.Visible=false;folder.Left=20;}
            var cancel=ActionButton("取消",DialogResult.Cancel,294,245,84);
            var ok=ActionButton("保存",DialogResult.None,386,245,90);
            foreach(var button in new[]{file,folder,cancel}){button.BackColor=surface;button.ForeColor=ink;}
            ok.BackColor=mint;ok.ForeColor=bg;
            f.Controls.AddRange(new Control[]{new Label{Text="名称",Bounds=new Rectangle(20,68,300,24)},namePanel,
                new Label{Text="目标路径或应用 ID",Bounds=new Rectangle(20,138,350,24)},targetPanel,info,file,folder,cancel,ok});
            f.AcceptButton=ok;f.CancelButton=cancel;
            file.Click+=delegate{using(var d=FilePicker(false,true))if(d.ShowDialog(f)==DialogResult.OK)path.Text=d.FileName;};
            folder.Click+=delegate{using(var d=new FolderBrowserDialog())if(d.ShowDialog(f)==DialogResult.OK)path.Text=d.SelectedPath;};
            ok.Click+=delegate{
                string error;
                try {error=ApplyEdit(entry,name.Text,path.Text);}
                catch(Exception ex){error=ex.Message;}
                if(error==null){f.DialogResult=DialogResult.OK;return;}
                info.ForeColor=warning;info.Text=error;
            };
            f.Shown+=delegate{name.Focus();name.SelectAll();};
            f.ShowDialog(this);
        }
    }

    void RemoveEntry(XElement entry)
    {
        if(entry==null||entry.Parent==null)return;
        entry.Remove();save();refresh();
    }

    static ToolStripMenuItem MenuCommand(ToolStripItemCollection items,string title,string glyph,Action action)
    {
        var command=new ToolStripMenuItem(title){Tag=glyph};
        if(action!=null)command.Click+=delegate{action();};
        items.Add(command);
        return command;
    }

    void InitIconMenu()
    {
        var menu=ThemeMenu();
        menu.ShowImageMargin=true;
        menu.ShowItemToolTips=true;
        XElement selected=null;
        IconTarget target=null;
        var items=menu.Items;
        var admin=MenuCommand(items,"以管理员身份运行","\uEA18",()=>TryAction(()=>RunElevated(target)));
        var window=MenuCommand(items,"打开新窗口","\uE923",()=>TryAction(()=>NewWindow(target)));
        var reveal=MenuCommand(items,"打开文件位置","\uED25",()=>TryAction(()=>Reveal(target)));
        var other=MenuCommand(items,"通过其他应用打开","\uE8A7",()=>TryAction(()=>OpenWith(target)));
        var line1=new ToolStripSeparator();items.Add(line1);
        var copy=MenuCommand(items,"复制","\uE8C8",()=>TryAction(()=>CopyEntry(selected)));
        copy.ShortcutKeyDisplayString="Ctrl+C";
        var paste=MenuCommand(items,"粘贴图标","\uE77F",()=>TryAction(PasteEntry));
        paste.ShortcutKeyDisplayString="Ctrl+V";
        var line2=new ToolStripSeparator();items.Add(line2);
        var insert=MenuCommand(items,"添加","\uE710",null);
        MenuCommand(insert.DropDownItems,"选择应用或快捷方式…","\uECAA",()=>PickEntries(false));
        MenuCommand(insert.DropDownItems,"添加文件…","\uE8A5",()=>PickEntries(true));
        MenuCommand(insert.DropDownItems,"添加文件夹…","\uED25",PickFolder);
        var pick=MenuCommand(items,"选择应用或快捷方式…","\uE710",()=>PickEntries(false));
        var file=MenuCommand(items,"添加文件…","\uE8A5",()=>PickEntries(true));
        var create=MenuCommand(items,"创建文件夹…","\uE710",()=>CreateFolderDialog(
            selected!=null&&Directory.Exists(selected.Value)?selected.Value:null));
        var folder=MenuCommand(items,"添加文件夹…","\uED25",PickFolder);
        var edit=MenuCommand(items,"编辑","\uE70F",()=>TryAction(()=>EditEntry(selected)));
        var move=MenuCommand(items,"移至分组","\uE8AB",null);
        var remove=MenuCommand(items,"删除","\uE74D",()=>RemoveEntry(selected));
        remove.ToolTipText="只移除助手中的图标，保留原文件。";
        window.ToolTipText="仅支持单窗口的应用可能会切回已有窗口。";

        grid.MouseDown+=(o,e)=>{
            if(e.Button!=MouseButtons.Right)return;
            var hit=grid.HitTest(e.Location).Item;
            grid.SelectedItems.Clear();
            if(hit!=null){hit.Selected=true;hit.Focused=true;}
        };
        int request=0;
        menu.Closed+=delegate{request++;};
        menu.Opening+=async (o,e)=>{
            int ticket=++request;
            selected=SelectedEntry;
            bool has=selected!=null;
            foreach(var command in new ToolStripItem[]{admin,window,reveal,other,line1,copy,insert,edit,move,remove})
                command.Available=has;
            insert.Available=has&&!foldersActive;
            pick.Available=file.Available=!has&&!foldersActive;
            create.Available=foldersActive;
            create.Text=has&&selected.Parent==folders&&Directory.Exists(selected.Value)?"创建子文件夹…":"创建文件夹…";
            folder.Available=!has||foldersActive;
            folder.Text=foldersActive?"选择已有文件夹…":"添加文件夹…";
            remove.ToolTipText=foldersActive?"仅移除入口，磁盘上的目录和文件都保留。":"只移除助手中的图标，保留原文件。";
            paste.Available=CanPasteEntry();
            line2.Available=has||paste.Available;
            e.Cancel=false;
            if(!has)return;
            while(move.DropDownItems.Count>0)move.DropDownItems[0].Dispose();
            foreach(var dest in root.Elements("group"))if(CanMove(selected,dest)){
                var group=dest;
                move.DropDownItems.Add((string)dest.Attribute("name"),null,delegate{Transfer(selected,group,true);});
            }
            move.Enabled=move.DropDownItems.Count>0;

            var snapshot=new XElement(selected);
            string path=snapshot.Value;
            if(appId(path)||path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
                admin.Enabled=window.Enabled=reveal.Enabled=other.Enabled=false;
                var resolved=await Task.Run(()=>new IconTarget(snapshot));
                // Another right-click may have opened a different menu in the meantime.
                if(ticket!=request||menu.IsDisposed)return;
                target=resolved;
            }else target=new IconTarget(snapshot);
            admin.Enabled=target.CanElevate;
            window.Enabled=target.Virtual||File.Exists(target.Raw)||Directory.Exists(target.Raw);
            reveal.Enabled=window.Enabled;
            other.Enabled=File.Exists(target.FilePath);
        };
        grid.ContextMenuStrip=menu;
        KeyDown+=(o,e)=>{
            if(query.Focused||!e.Control||e.Alt||e.Shift)return;
            if(e.KeyCode==Keys.C&&SelectedEntry!=null){
                var entry=SelectedEntry;
                e.SuppressKeyPress=true;TryAction(()=>CopyEntry(entry));
            }else if(e.KeyCode==Keys.V&&CanPasteEntry()){
                e.SuppressKeyPress=true;TryAction(PasteEntry);
            }
        };
    }
}
