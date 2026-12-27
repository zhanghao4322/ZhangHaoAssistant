using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Xml.Linq;
partial class Launch{
const string IconFormat="ZhangHaoAssistant.Icon.v1";
XElement moving;
string dragId;
int dropIndex=-1;
bool suppressLaunch;
DateTime scrollAt;
void Target(int index){if(index==dropIndex)return;dropIndex=index;groups.Invalidate();}
bool CanMove(XElement x,XElement dest){
if(x==null||dest==null||x.Parent==null||dest==x.Parent||dest.Parent!=root)return false;
if(dest==folders&&!System.IO.Directory.Exists(x.Value))return false;
foreach(var other in dest.Elements("item"))if(SameEntry(other,x)||(dest==folders&&System.IO.Directory.Exists(other.Value)&&SameDirectory(other.Value,x.Value)))return false;
return true;}
void Transfer(XElement x,XElement dest,bool stay=false){
if(!CanMove(x,dest))return;
x.Remove();dest.Add(x);save();
if(stay){refresh();if(groups.SelectedIndex>=0){int i=groups.SelectedIndex;if(i<groups.TopIndex||i>=groups.TopIndex+GroupLimit)groups.TopIndex=Math.Max(0,i-GroupLimit+1);}groups.Invalidate();return;}
if(dest==folders)SelectFolders();else if(current!=dest)groups.SelectedItem=dest;else {query.Clear();refresh();}
foreach(ListViewItem it in grid.Items)if(it.Tag==x){it.Selected=true;it.EnsureVisible();break;}}
int Destination(DragEventArgs e,bool scroll){
Point p=groups.PointToClient(new Point(e.X,e.Y));
if(!groups.ClientRectangle.Contains(p))return -1;
if(scroll&&DateTime.UtcNow>=scrollAt){
int step=p.Y<9?-1:p.Y>groups.Height-10?1:0;
if(step!=0){groups.TopIndex=Math.Max(0,Math.Min(groups.Items.Count-1,groups.TopIndex+step));scrollAt=DateTime.UtcNow.AddMilliseconds(320);}}
return groups.IndexFromPoint(p);}
ListViewItem InternalFolderTarget(object control,DragEventArgs e,bool preview=false){
    var row=control==grid&&foldersActive&&moving!=null&&moving.Parent==folders&&!sortingFiles&&
        (e.AllowedEffect&DragDropEffects.Move)!=0&&Directory.Exists(moving.Value)?DirectoryHit(e):null;
    string source=row==null?null:DirectoryPath(moving.Value);
    string target=row==null?null:DirectoryPath(((XElement)row.Tag).Value);
    if(preview)flyout.HoverRoot(row!=null&&!Within(target,source)?row:null,e);
    return row!=null&&CanPlace(source,target)?row:null;
}
void EnableMoves(){
flyout=new FolderFlyout(this);Controls.Add(flyout);
VisibleChanged+=delegate{if(!Visible&&!IsDisposed&&!Disposing)ClearDrop();};
grid.ItemDrag+=(o,e)=>{
if(e.Button!=MouseButtons.Left)return;
moving=((ListViewItem)e.Item).Tag as XElement;if(moving==null)return;
suppressLaunch=true;dragId=Guid.NewGuid().ToString("N");scrollAt=DateTime.UtcNow.AddMilliseconds(450);
try{grid.DoDragDrop(new DataObject(IconFormat,dragId),DragDropEffects.Move);}
finally{ClearDrop();moving=null;dragId=null;BeginInvoke((Action)delegate{suppressLaunch=false;});}};
foreach(Control target in new Control[]{this,grid,groups,folderTab}){
    target.AllowDrop=true;
    DragEventHandler handle=(o,e)=>{
        int index=o==groups?Destination(e,true):-1;
        if(moving!=null){
            var row=InternalFolderTarget(o,e,true);
            HighlightDirectory(row);
            var dest=o==folderTab?folders:index>=0?groups.Items[index] as XElement:null;
            bool can=e.Data.GetDataPresent(IconFormat)&&(row!=null||CanMove(moving,dest));
            Target(can?index:-1);
            if(folderHover!=(can&&o==folderTab)){folderHover=can&&o==folderTab;folderTab.Invalidate();}
            e.Effect=can?DragDropEffects.Move:DragDropEffects.None;
            return;
        }
        if(!e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effect=DragDropEffects.None;return;}
        ExternalDrag((Control)o,e,index,false);
    };
    target.DragEnter+=handle;target.DragOver+=handle;
    target.DragLeave+=delegate{ClearDrop(true);};
    target.DragDrop+=(o,e)=>{
        int index=o==groups?Destination(e,false):-1;
        if(moving!=null){
            var row=InternalFolderTarget(o,e);
            ClearDrop();
            e.Effect=DragDropEffects.None;
            if(!e.Data.GetDataPresent(IconFormat)||!string.Equals(e.Data.GetData(IconFormat) as string,dragId,StringComparison.Ordinal))return;
            if(row!=null){
                SortFiles(new[]{moving.Value},((XElement)row.Tag).Value);
                return;
            }
            var dest=o==folderTab?folders:index>=0?groups.Items[index] as XElement:null;
            if(dest!=null)Transfer(moving,dest,true);
            return;
        }
        if(!e.Data.GetDataPresent(DataFormats.FileDrop)){ClearDrop();return;}
        ExternalDrag((Control)o,e,index,true);
    };
}
}
}
