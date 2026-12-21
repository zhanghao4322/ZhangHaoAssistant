using System;
using System.Drawing;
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
foreach(var other in dest.Elements("item"))if(string.Equals(other.Value,x.Value,StringComparison.OrdinalIgnoreCase))return false;
return true;}
void Transfer(XElement x,XElement dest,bool stay=false){
if(!CanMove(x,dest))return;
x.Remove();dest.Add(x);save();
if(stay){refresh();if(groups.SelectedIndex>=0){int i=groups.SelectedIndex;if(i<groups.TopIndex||i>=groups.TopIndex+GroupLimit)groups.TopIndex=Math.Max(0,i-GroupLimit+1);}groups.Invalidate();return;}
if(current!=dest)groups.SelectedItem=dest;else {query.Clear();refresh();}
foreach(ListViewItem it in grid.Items)if(it.Tag==x){it.Selected=true;it.EnsureVisible();break;}}
int Destination(DragEventArgs e,bool scroll){
Point p=groups.PointToClient(new Point(e.X,e.Y));
if(!groups.ClientRectangle.Contains(p))return -1;
if(scroll&&DateTime.UtcNow>=scrollAt){
int step=p.Y<9?-1:p.Y>groups.Height-10?1:0;
if(step!=0){groups.TopIndex=Math.Max(0,Math.Min(groups.Items.Count-1,groups.TopIndex+step));scrollAt=DateTime.UtcNow.AddMilliseconds(320);}}
return groups.IndexFromPoint(p);}
void EnableMoves(){
grid.ItemDrag+=(o,e)=>{
if(e.Button!=MouseButtons.Left)return;
moving=((ListViewItem)e.Item).Tag as XElement;if(moving==null)return;
suppressLaunch=true;dragId=Guid.NewGuid().ToString("N");scrollAt=DateTime.UtcNow.AddMilliseconds(450);
try{grid.DoDragDrop(new DataObject(IconFormat,dragId),DragDropEffects.Move);}
finally{Target(-1);moving=null;dragId=null;BeginInvoke((Action)delegate{suppressLaunch=false;});}};
foreach(Control target in new Control[]{this,grid,groups}){
target.AllowDrop=true;
DragEventHandler over=(o,e)=>{
int index=o==groups?Destination(e,true):-1;
if(moving!=null){
bool can=index>=0&&e.Data.GetDataPresent(IconFormat)&&CanMove(moving,groups.Items[index] as XElement);
Target(can?index:-1);e.Effect=can?DragDropEffects.Move:DragDropEffects.None;return;}
if(!e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effect=DragDropEffects.None;return;}
Target(index);e.Effect=(e.AllowedEffect&DragDropEffects.Link)!=0?DragDropEffects.Link:e.AllowedEffect&DragDropEffects.Copy;};
target.DragEnter+=over;target.DragOver+=over;target.DragLeave+=delegate{Target(-1);};
target.DragDrop+=(o,e)=>{
int index=o==groups?Destination(e,false):-1;Target(-1);
if(moving!=null){
if(index>=0&&e.Data.GetDataPresent(IconFormat)&&string.Equals(e.Data.GetData(IconFormat) as string,dragId,StringComparison.Ordinal))
Transfer(moving,(XElement)groups.Items[index],true);return;}
if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths==null)return;
if(index>=0)groups.SelectedIndex=index;add(paths);};
}}
}


