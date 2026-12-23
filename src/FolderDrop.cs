using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Linq;

partial class Launch
{
    sealed class MoveSummary
    {
        public int Moved,AlreadyThere,Conflicts,Failed,Directories;
        public string Message {
            get {
                var parts=new System.Collections.Generic.List<string>();
                if(Moved>0)parts.Add("已移动 "+Moved+" 个文件");
                if(Conflicts>0)parts.Add("同名跳过 "+Conflicts+" 个");
                if(Failed>0)parts.Add("移动失败 "+Failed+" 个");
                if(Directories>0)parts.Add("文件夹请拖到空白处");
                return String.Join("，",parts);
            }
        }
    }

    static MoveSummary MoveDroppedFiles(string[] files,string target)
    {
        var result=new MoveSummary();
        foreach(string raw in files.Distinct(StringComparer.OrdinalIgnoreCase)){
            try{
                if(!Path.IsPathRooted(raw)||!Directory.Exists(target)){result.Failed++;continue;}
                string source=Path.GetFullPath(raw);
                if(Directory.Exists(source)){result.Directories++;continue;}
                if(SameDirectory(Path.GetDirectoryName(source),target)){result.AlreadyThere++;continue;}
                if(!File.Exists(source)){result.Failed++;continue;}
                var destination=Path.Combine(target,Path.GetFileName(source));
                if(File.Exists(destination)||Directory.Exists(destination)){result.Conflicts++;continue;}
                // File.Move also rejects an existing destination created after the check.
                // Move the dropped file itself, never dereference a dropped .lnk.
                File.Move(source,destination);
                if(File.Exists(source)||!File.Exists(destination))result.Failed++;
                else result.Moved++;
            }catch(Exception){result.Failed++;}
        }
        return result;
    }

    bool sortingFiles;
    int statusTicket;
    string statusText;
    ListViewItem highlightedDirectory;
    string[] dragParents;
    bool offersDirectory;

    void UpdateTitle()
    {
        if(highlightedDirectory!=null)brand.Text="移动到「"+highlightedDirectory.Text+"」";
        else brand.Text=statusText??Text;
        brand.Invalidate();
    }

    async void ShowMoveResult(string message)
    {
        int ticket=++statusTicket;
        statusText=String.IsNullOrEmpty(message)?null:message;
        UpdateTitle();
        if(statusText==null)return;
        await Task.Delay(3800);
        if(IsDisposed||Disposing||ticket!=statusTicket)return;
        statusText=null;UpdateTitle();
    }

    async void SortFiles(string[] files,string target)
    {
        if(sortingFiles)return;
        sortingFiles=true;
        ++statusTicket;
        statusText="正在移动文件…";UpdateTitle();
        MoveSummary result;
        try{result=await Task.Run(()=>MoveDroppedFiles(files,target));}
        catch(Exception){result=new MoveSummary{Failed=files.Length};}
        finally{sortingFiles=false;}
        if(!IsDisposed&&!Disposing)ShowMoveResult(result.Message);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ListState {public uint mask;public int item,subitem;public uint state,stateMask;}

    [DllImport("user32.dll",EntryPoint="SendMessageW")]
    static extern IntPtr SetRowState(IntPtr hwnd,int message,IntPtr index,ref ListState data);

    void MarkDirectory(ListViewItem row,bool on)
    {
        if(row==null||row.Index<0||grid.IsDisposed)return;
        var flags=new ListState{stateMask=8,state=on?8u:0u}; // LVIS_DROPHILITED
        SetRowState(grid.Handle,0x102B,(IntPtr)row.Index,ref flags);
    }

    void HighlightDirectory(ListViewItem row)
    {
        if(row==highlightedDirectory)return;
        MarkDirectory(highlightedDirectory,false);
        highlightedDirectory=row;MarkDirectory(row,true);UpdateTitle();
    }

    ListViewItem DirectoryHit(DragEventArgs e)
    {
        var p=grid.PointToClient(new Point(e.X,e.Y));
        if(!grid.ClientRectangle.Contains(p))return null;
        var row=grid.HitTest(p).Item;
        var item=row==null?null:row.Tag as XElement;
        return item!=null&&item.Parent==folders&&(row==highlightedDirectory||Directory.Exists(item.Value))?row:null;
    }

    // Inspect the drag once per control, not on each mouse movement.
    void InspectDrag(string[] paths)
    {
        offersDirectory=false;
        var parents=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var path in paths){
            try{
                if(Directory.Exists(path)){offersDirectory=true;continue;}
                if(!Path.IsPathRooted(path))continue;
                if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))offersDirectory=true;
                parents.Add(DirectoryPath(Path.GetDirectoryName(path)));
                if(offersDirectory&&parents.Count>1)break;
            }catch(Exception){continue;}
        }
        dragParents=parents.ToArray();
    }

    bool CanSortInto(string path)
    {
        return !sortingFiles&&dragParents.Any(p=>!SameDirectory(p,path));
    }

    void ClearDrop()
    {
        dragParents=null;
        Target(-1);
        HighlightDirectory(null);
        if(folderHover){folderHover=false;folderTab.Invalidate();}
    }

    void ExternalDrag(Control on,DragEventArgs e,int index,bool drop)
    {
        // Hovering over the pinned tab exposes its destinations during an Explorer drag.
        if(on==folderTab&&!foldersActive)SelectFolders();
        bool folderArea=on==folderTab||(index<0&&current==folders);
        var hit=folderArea&&on==grid?DirectoryHit(e):null;
        if(!drop){
            Target(index);
            if(folderHover!=(on==folderTab)){folderHover=on==folderTab;folderTab.Invalidate();}
            if(folderArea&&dragParents==null)InspectDrag(e.Data.GetData(DataFormats.FileDrop) as string[]??new string[0]);
            if(hit!=null){
                e.Effect=CanSortInto(((XElement)hit.Tag).Value)?e.AllowedEffect&DragDropEffects.Move:DragDropEffects.None;
            }else if(folderArea&&!offersDirectory){
                e.Effect=DragDropEffects.None;
            }else{
                e.Effect=(e.AllowedEffect&DragDropEffects.Link)!=0?DragDropEffects.Link:e.AllowedEffect&DragDropEffects.Copy;
            }
            HighlightDirectory(e.Effect==DragDropEffects.Move?hit:null);
            return;
        }
        // Handle the actual move ourselves. Never ask the source to delete the batch.
        e.Effect=DragDropEffects.None;
        var files=e.Data.GetData(DataFormats.FileDrop) as string[];
        if(folderArea&&dragParents==null&&files!=null)InspectDrag(files);
        bool canMove=hit!=null&&files!=null&&CanSortInto(((XElement)hit.Tag).Value);
        bool canAdd=!folderArea||offersDirectory;
        ClearDrop();
        if(files==null||files.Length==0)return;
        if(hit!=null){
            if(!canMove||(e.AllowedEffect&DragDropEffects.Move)==0)return;
            string dest=((XElement)hit.Tag).Value;
            SortFiles(files,dest);
            return;
        }
        if(!canAdd)return;
        if(index>=0)groups.SelectedIndex=index;
        add(files);
        e.Effect=(e.AllowedEffect&DragDropEffects.Link)!=0?DragDropEffects.Link:e.AllowedEffect&DragDropEffects.Copy;
    }
}
