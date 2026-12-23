using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Linq;

partial class Launch
{
    const string FolderTitle="文件夹";
    XElement folders;
    Button folderTab;
    bool foldersActive,folderHover;

    void LoadGroups()
    {
        folders=root.Elements("group").FirstOrDefault(g=>(string)g.Attribute("name")==FolderTitle);
        if(folders==null){
            folders=new XElement("group",new XAttribute("name",FolderTitle));
            root.Add(folders);
        }
        if(!root.Elements("group").Any(g=>g!=folders))
            root.AddFirst(new XElement("group",new XAttribute("name","常用")));
        foreach(var g in root.Elements("group"))if(g!=folders)groups.Items.Add(g);
    }

    void LayoutGroups()
    {
        groups.Height=Math.Max(1,Math.Min(GroupLimit,groups.Items.Count))*37;
        if(folderTab!=null)folderTab.SetBounds(groups.Left,groups.Bottom,groups.Width,37);
    }

    void SelectFolders()
    {
        foldersActive=true;
        groups.ClearSelected();
        query.Clear();
        refresh();
        groups.Invalidate();
        folderTab.Invalidate();
    }

    void InitFolderTab()
    {
        // Keep this tab outside the scrollable list, including on compact panels.
        folderTab=button("",8,126,105,SelectFolders);
        folderTab.AccessibleName=FolderTitle;
        folderTab.Paint+=(o,e)=>{
            var r=folderTab.ClientRectangle;
            var g=e.Graphics;
            if(foldersActive||folderHover){
                using(var b=new SolidBrush(folderHover?mint:surface))g.FillRectangle(b,0,2,r.Width,33);
                using(var b=new SolidBrush(mint))g.FillRectangle(b,1,11,3,15);
            }
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g,FolderTitle,foldersActive||folderHover?Weight:Body,
                new Rectangle(17,0,68,r.Height),folderHover?bg:ink,flags);
            TextRenderer.DrawText(g,"\uED25",Symbols,new Rectangle(r.Width-26,0,20,r.Height),
                folderHover?bg:foldersActive?mint:muted,flags);
        };
        var m=ThemeMenu();
        MenuCommand(m.Items,"创建文件夹…","\uE710",()=>CreateFolderDialog(null));
        MenuCommand(m.Items,"选择已有文件夹…","\uED25",PickFolder);
        m.Opening+=delegate{SelectFolders();};
        m.Opened+=delegate{menus=true;};
        m.Closed+=delegate{menus=false;};
        folderTab.ContextMenuStrip=m;
        LayoutGroups();
    }

    static string DirectoryPath(string path)
    {
        string full=Path.GetFullPath(path);
        return full.Length>Path.GetPathRoot(full).Length?full.TrimEnd('\\','/'):full;
    }

    static bool SameDirectory(string a,string b)
    {
        return String.Equals(DirectoryPath(a),DirectoryPath(b),StringComparison.OrdinalIgnoreCase);
    }

    static string NewFolderPath(string parent,string name)
    {
        parent=Environment.ExpandEnvironmentVariables(parent.Trim().Trim('"'));
        name=name.Trim();
        if(!Path.IsPathRooted(parent)||!Directory.Exists(parent))throw new IOException("请选择已存在的保存位置。");
        if(name.Length==0||name.EndsWith(".")||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
            throw new IOException("请填写有效的文件夹名称，不要包含路径或以句点结尾。");
        var target=Path.Combine(DirectoryPath(parent),name);
        if(Directory.Exists(target)||File.Exists(target))throw new IOException("已存在同名项目，请换个名称或选择已有文件夹。");
        return target;
    }

    void AddDirectory(string path)
    {
        if(current!=folders)SelectFolders();
        add(new[]{path});
        foreach(ListViewItem row in grid.Items){
            var item=(XElement)row.Tag;
            if(!Directory.Exists(item.Value)||!SameDirectory(item.Value,path))continue;
            row.Selected=true;row.EnsureVisible();break;
        }
    }

    void CreateFolderDialog(string parentPath)
    {
        using(var f=new Sheet(this,"创建文件夹",496,308)){
            var namePanel=new Panel{Bounds=new Rectangle(20,94,456,35),BackColor=surface};
            var pathPanel=new Panel{Bounds=new Rectangle(20,164,358,35),BackColor=surface};
            var name=new TextBox{BorderStyle=BorderStyle.None,BackColor=surface,ForeColor=ink,
                Bounds=new Rectangle(10,7,434,22),AccessibleName="文件夹名称",MaxLength=255};
            var parent=new TextBox{BorderStyle=BorderStyle.None,BackColor=surface,ForeColor=ink,
                Text=parentPath??Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Bounds=new Rectangle(10,7,338,22),AccessibleName="保存位置"};
            namePanel.Controls.Add(name);pathPanel.Controls.Add(parent);
            var preview=new Label{Bounds=new Rectangle(20,205,456,41),ForeColor=muted,Font=Small,UseMnemonic=false,AutoEllipsis=true};
            var browse=ActionButton("浏览…",DialogResult.None,386,164,90);
            var ok=ActionButton("创建",DialogResult.None,386,254,90);
            var cancel=ActionButton("取消",DialogResult.Cancel,294,254,84);
            foreach(var b in new[]{browse,cancel}){b.BackColor=surface;b.ForeColor=ink;}
            ok.BackColor=mint;ok.ForeColor=bg;
            f.Controls.AddRange(new Control[]{
                new Label{Text="文件夹名称",Bounds=new Rectangle(20,68,300,24)},namePanel,
                new Label{Text="保存位置",Bounds=new Rectangle(20,138,300,24)},pathPanel,
                browse,preview,cancel,ok});
            Action showPath=delegate{
                preview.ForeColor=muted;
                preview.Text=name.Text.Trim().Length==0?"将在磁盘上创建文件夹，并添加到「文件夹」页签。":
                    parent.Text.Trim().Trim('"').TrimEnd('\\','/')+"\\"+name.Text.Trim();
            };
            parent.TextChanged+=delegate{showPath();};name.TextChanged+=delegate{showPath();};showPath();
            browse.Click+=delegate{
                using(var picker=new FolderBrowserDialog{Description="选择新文件夹的保存位置",ShowNewFolderButton=false}){
                    if(Directory.Exists(parent.Text))picker.SelectedPath=parent.Text;
                    if(picker.ShowDialog(f)==DialogResult.OK)parent.Text=picker.SelectedPath;
                }
            };
            string created=null;
            ok.Click+=delegate{
                try{
                    var path=NewFolderPath(parent.Text,name.Text);
                    Directory.CreateDirectory(path);
                    created=path;f.DialogResult=DialogResult.OK;
                }catch(Exception ex){preview.ForeColor=warning;preview.Text=ex.Message;}
            };
            f.AcceptButton=ok;f.CancelButton=cancel;
            f.Shown+=delegate{name.Focus();};
            if(f.ShowDialog(this)==DialogResult.OK&&created!=null)AddDirectory(created);
        }
    }
}
