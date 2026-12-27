using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using Microsoft.Win32.SafeHandles;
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
        public int Moved,AlreadyThere,Conflicts,Failed,Blocked;
        public bool Canceled;
        public readonly Dictionary<string,string> Relocated=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public string Message {
            get {
                var parts=new List<string>();
                if(Moved>0)parts.Add("已移动 "+Moved+" 项");
                if(Conflicts>0)parts.Add("同名跳过 "+Conflicts+" 项");
                if(Failed>0)parts.Add("移动失败 "+Failed+" 项");
                if(Blocked>0)parts.Add("已跳过不支持的目录");
                if(Canceled)parts.Add("已取消");
                return String.Join("，",parts);
            }
        }
    }

    static bool Within(string path,string folder)
    {
        return path.Equals(folder,StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(folder.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
    }

    static bool CanPlace(string source,string target)
    {
        var parent=Path.GetDirectoryName(source);
        return !String.IsNullOrEmpty(parent)&&!SameDirectory(parent,target)&&!Within(target,source);
    }

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern uint GetFinalPathNameByHandle(SafeFileHandle h,StringBuilder path,uint length,uint flags);

    // Resolve aliases such as junctions and short names before moving a tree.
    static string RealDirectory(string path)
    {
        using(var h=CreateFile(path,0,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero)){
            if(h.IsInvalid)throw new IOException();
            var buffer=new StringBuilder(32768);
            uint n=GetFinalPathNameByHandle(h,buffer,(uint)buffer.Capacity,0);
            if(n==0||n>=buffer.Capacity)throw new IOException();
            return buffer.ToString().TrimEnd('\\');
        }
    }

    static bool SelectedAncestor(string path,HashSet<string> selected)
    {
        for(string p=Path.GetDirectoryName(path);!String.IsNullOrEmpty(p);p=Path.GetDirectoryName(p))
            if(selected.Contains(p))return true;
        return false;
    }

    static void MoveTree(string source,string destination)
    {
        if(String.Equals(Path.GetPathRoot(source),Path.GetPathRoot(destination),StringComparison.OrdinalIgnoreCase)){
            Directory.Move(source,destination);
        }else{
            // Delegate cross-volume copying, progress and cancellation to the Windows shell.
            Microsoft.VisualBasic.FileIO.FileSystem.MoveDirectory(source,destination,
                Microsoft.VisualBasic.FileIO.UIOption.AllDialogs,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
        }
    }

    static MoveSummary MoveDroppedFiles(string[] files,string target)
    {
        var result=new MoveSummary();
        target=DirectoryPath(target);
        var selected=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var paths=new List<string>();
        foreach(var raw in files){
            try{
                if(!Path.IsPathRooted(raw)){result.Failed++;continue;}
                var path=DirectoryPath(raw);
                if(selected.Add(path))paths.Add(path);
            }catch(Exception){result.Failed++;}
        }
        foreach(string source in paths){
            try{
                // An Explorer search can include both a tree and one of its children.
                if(SelectedAncestor(source,selected))continue;
                if(!Directory.Exists(target)){result.Failed++;continue;}
                var parent=Path.GetDirectoryName(source);
                if(String.IsNullOrEmpty(parent)||Within(target,source)){result.Blocked++;continue;}
                if(SameDirectory(parent,target)){result.AlreadyThere++;continue;}
                bool folder=Directory.Exists(source);
                if(!folder&&!File.Exists(source)){result.Failed++;continue;}
                if(folder){
                    if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0){result.Blocked++;continue;}
                    var physicalTarget=RealDirectory(target);
                    if(Within(physicalTarget,RealDirectory(source))){result.Blocked++;continue;}
                    if(physicalTarget.Equals(RealDirectory(parent),StringComparison.OrdinalIgnoreCase)){
                        result.AlreadyThere++;continue;
                    }
                }
                var destination=Path.Combine(target,Path.GetFileName(source));
                if(File.Exists(destination)||Directory.Exists(destination)){result.Conflicts++;continue;}
                if(folder)MoveTree(source,destination);
                else File.Move(source,destination);
                if(folder?(Directory.Exists(source)||!Directory.Exists(destination)):(File.Exists(source)||!File.Exists(destination))){
                    result.Failed++;continue;
                }
                result.Relocated.Add(source,destination);
                result.Moved++;
            }catch(OperationCanceledException){result.Canceled=true;break;}
            catch(Exception){result.Failed++;}
        }
        return result;
    }

    static string MovedPath(string original,Dictionary<string,string> moves)
    {
        try{
            if(String.IsNullOrEmpty(original)||!Path.IsPathRooted(original))return original;
            string path=DirectoryPath(original);
            for(string part=path;!String.IsNullOrEmpty(part);part=Path.GetDirectoryName(part)){
                string replacement;
                if(moves.TryGetValue(part,out replacement))return replacement+path.Substring(part.Length);
            }
        }catch(ArgumentException){}catch(IOException){}catch(NotSupportedException){}
        return original;
    }

    void UpdateMovedEntries(Dictionary<string,string> moves)
    {
        if(moves.Count==0)return;
        bool changed=false;
        foreach(var entry in root.Descendants("item").Concat(new[]{copiedEntry}).ToArray()){
            if(entry==null)continue;
            var path=MovedPath(entry.Value,moves);
            if(path!=entry.Value){entry.Value=path;changed=true;}
            foreach(string key in new[]{"cwd","iconFile"}){
                var attr=entry.Attribute(key);
                if(attr==null)continue;
                var value=MovedPath(attr.Value,moves);
                if(value!=attr.Value){attr.Value=value;changed=true;}
            }
        }
        if(changed){save();refresh();}
    }


    bool sortingFiles;
    int statusTicket;
    string statusText;
    ListViewItem highlightedDirectory;
    string[] dragPaths;
    bool offersDirectory;

    void UpdateTitle()
    {
        if(flyout!=null&&flyout.Destination!=null)brand.Text="移动到「"+Path.GetFileName(flyout.Destination)+"」";
        else if(highlightedDirectory!=null)brand.Text="移动到「"+highlightedDirectory.Text+"」";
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

    static Task<MoveSummary> RunMove(string[] files,string target)
    {
        // The Windows shell can show progress and cancellation UI on a cross-volume move.
        var done=new TaskCompletionSource<MoveSummary>();
        var worker=new System.Threading.Thread(new System.Threading.ThreadStart(delegate{
            try{done.SetResult(MoveDroppedFiles(files,target));}
            catch(Exception ex){done.SetException(ex);}
        }));
        worker.SetApartmentState(System.Threading.ApartmentState.STA);
        worker.Start();
        return done.Task;
    }

    async void SortFiles(string[] files,string target)
    {
        if(sortingFiles)return;
        sortingFiles=true;
        ++statusTicket;
        statusText="正在移动…";UpdateTitle();
        try{
            var result=await RunMove(files,target);
            if(IsDisposed||Disposing)return;
            UpdateMovedEntries(result.Relocated);
            ShowMoveResult(result.Message);
        }catch(Exception){
            if(!IsDisposed&&!Disposing)ShowMoveResult("请检查源目录和目标目录");
        }
        finally{sortingFiles=false;}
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
        var sources=new List<string>();
        foreach(var path in paths){
            try{
                if(!Path.IsPathRooted(path))continue;
                if(Directory.Exists(path)||path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))offersDirectory=true;
                sources.Add(DirectoryPath(path));
            }catch(Exception){continue;}
        }
        dragPaths=sources.ToArray();
    }

    bool CanSortInto(string path)
    {
        if(sortingFiles)return false;
        string target=DirectoryPath(path);
        return dragPaths.Any(p=>CanPlace(p,target));
    }

    void ClearDrop(bool leaving=false)
    {
        if(leaving)flyout.LeaveSoon();else flyout.CloseList();
        dragPaths=null;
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
            if(folderArea&&dragPaths==null)InspectDrag(e.Data.GetData(DataFormats.FileDrop) as string[]??new string[0]);
            if(hit!=null){
                e.Effect=CanSortInto(((XElement)hit.Tag).Value)?e.AllowedEffect&DragDropEffects.Move:DragDropEffects.None;
            }else if(folderArea&&!offersDirectory){
                e.Effect=DragDropEffects.None;
            }else{
                e.Effect=(e.AllowedEffect&DragDropEffects.Link)!=0?DragDropEffects.Link:e.AllowedEffect&DragDropEffects.Copy;
            }
            bool browse=hit!=null&&!sortingFiles&&(e.AllowedEffect&DragDropEffects.Move)!=0&&
                dragPaths.Any(p=>!Within(DirectoryPath(((XElement)hit.Tag).Value),p));
            flyout.HoverRoot(browse?hit:null,e);
            HighlightDirectory(e.Effect==DragDropEffects.Move?hit:null);
            return;
        }
        // Handle the actual move ourselves. Never ask the source to delete the batch.
        e.Effect=DragDropEffects.None;
        var files=e.Data.GetData(DataFormats.FileDrop) as string[];
        if(folderArea&&dragPaths==null&&files!=null)InspectDrag(files);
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
