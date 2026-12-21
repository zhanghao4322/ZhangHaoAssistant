using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Linq;
using Microsoft.Win32.SafeHandles;
using System.Threading.Tasks;

sealed class TempCleaner{

internal sealed class Entry{public string Path;public int Category;public long Bytes;public DateTime Changed;public DateTime Created;}
readonly string[] roots=new string[0];
public TempCleaner(){
var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
#if CLEAN_TEST
local=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SingleClickFixture");
#endif
if(!string.IsNullOrEmpty(local)&&Path.IsPathRooted(local)){
roots=new[]{Path.Combine(local,"Temp"),Path.Combine(local,"D3DSCache"),Path.Combine(local,@"NVIDIA\DXCache")};}}
static bool IsSafe(FileAttributes a){
return (a&(FileAttributes.ReparsePoint|FileAttributes.ReadOnly|FileAttributes.System|FileAttributes.Offline|FileAttributes.Encrypted))==0;}
static bool Allowed(string ext,int kind){
switch(kind){
case 0:return string.Equals(ext,".tmp",StringComparison.OrdinalIgnoreCase)||string.Equals(ext,".temp",StringComparison.OrdinalIgnoreCase);
case 1:return string.Equals(ext,".cache",StringComparison.OrdinalIgnoreCase);
case 2:return string.Equals(ext,".nvph",StringComparison.OrdinalIgnoreCase);
default:return false;}}
bool UnderRoot(string path,int kind){
if(kind<0||kind>=roots.Length)return false;
string root=roots[kind];
if(!Path.GetFullPath(path).StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase))return false;
var dir=Directory.GetParent(path);
while(dir!=null){
if((dir.Attributes&FileAttributes.ReparsePoint)!=0)return false;
if(string.Equals(dir.FullName,root,StringComparison.OrdinalIgnoreCase))return true;
dir=dir.Parent;}return false;}
static bool Old(DateTime modified,DateTime created){
DateTime cutoff=DateTime.UtcNow.AddDays(-7);
return modified<cutoff&&created<cutoff;}public List<Entry> Scan(Func<bool> cancel){
var output=new List<Entry>();
for(int kind=0;kind<roots.Length;kind++){string root=roots[kind];
if(root==null||!Directory.Exists(root))continue;
var pending=new Stack<string>();pending.Push(root);
while(pending.Count>0&&!cancel()){
try{
var folder=new DirectoryInfo(pending.Pop());
if((folder.Attributes&FileAttributes.ReparsePoint)!=0)continue;
foreach(var info in folder.EnumerateFileSystemInfos()){
if(cancel())break;
try{
if(!IsSafe(info.Attributes))continue;
if(info is DirectoryInfo){pending.Push(info.FullName);continue;}
if(!Allowed(info.Extension,kind))continue;
var file=(FileInfo)info;
if(!Old(file.LastWriteTimeUtc,file.CreationTimeUtc)||!UnderRoot(file.FullName,kind))continue;
output.Add(new Entry{Path=file.FullName,Category=kind,Bytes=file.Length,Changed=file.LastWriteTimeUtc,Created=file.CreationTimeUtc});
}catch(IOException){}catch(UnauthorizedAccessException){}
}}catch(IOException){}catch(UnauthorizedAccessException){}
}}
return output;}
[DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
[DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
static extern uint GetFinalPathNameByHandle(SafeFileHandle file,StringBuilder path,uint length,uint flags);
[DllImport("kernel32.dll")]static extern bool GetFileInformationByHandle(SafeFileHandle file,out Info info);
[DllImport("kernel32.dll")]static extern bool SetFileInformationByHandle(SafeFileHandle file,int type,ref int data,uint size);
[StructLayout(LayoutKind.Sequential)]struct Info{
public FileAttributes attributes;
public uint createdLow,createdHigh,accessLow,accessHigh,modifiedLow,modifiedHigh,volume,high,low,links,indexHigh,indexLow;}
static long Join(uint high,uint low){return ((long)high<<32)|low;}
public bool Remove(Entry e){
try{
if(!UnderRoot(e.Path,e.Category)||!Allowed(Path.GetExtension(e.Path),e.Category)||!Old(e.Changed,e.Created))return false;
// Open only the inspected file, exclusively, without following a final link.
using(var h=CreateFile(e.Path,0x10080,0,IntPtr.Zero,3,0x00200000,IntPtr.Zero)){
if(h.IsInvalid)return false;
Info info;
if(!GetFileInformationByHandle(h,out info)||info.links!=1||!IsSafe(info.attributes)||(info.attributes&FileAttributes.Directory)!=0)return false;
if(Join(info.high,info.low)!=e.Bytes||Join(info.modifiedHigh,info.modifiedLow)!=e.Changed.ToFileTimeUtc()||Join(info.createdHigh,info.createdLow)!=e.Created.ToFileTimeUtc())return false;
var final=new StringBuilder(1024);
uint n=GetFinalPathNameByHandle(h,final,1024,0);
if(n==0||n>=1024||!string.Equals(final.ToString(),@"\\?\"+e.Path,StringComparison.OrdinalIgnoreCase))return false;
int remove=1;
return SetFileInformationByHandle(h,4,ref remove,4);
}}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}catch(ArgumentException){return false;}}
}
partial class Launch{
static string FileSize(long bytes){
if(bytes<1024)return bytes+" B";if(bytes<1048576)return (bytes/1024d).ToString("0.#")+" KB";
if(bytes<1073741824)return (bytes/1048576d).ToString("0.##")+" MB";return (bytes/1073741824d).ToString("0.##")+" GB";}
bool cleaning;
public ToolStripItem cleanupTray;
public async void Cleanup(){
if(cleaning)return;
cleaning=true;cleanButton.Enabled=false;
cleanButton.Text="清理中…";
if(cleanupTray!=null){cleanupTray.Enabled=false;cleanupTray.Text="正在清理…";}
int count=0,skipped=0;long bytes=0;
string result="清理未完成";
try{
await Task.Run(()=>{
var cleaner=new TempCleaner();
foreach(var entry in cleaner.Scan(()=>false)){
if(cleaner.Remove(entry)){count++;bytes+=entry.Bytes;}else skipped++;}
});
result=count>0?"清理 "+FileSize(bytes):skipped>0?"跳过 "+skipped+" 项":"无需清理";
}catch(Exception){result=count>0?"已清 "+count+" 项":"清理未完成";}
if(IsDisposed||Disposing)return;
cleanButton.Text=result;
if(cleanupTray!=null)cleanupTray.Text=count>0?"已清理 "+count+" 项 · "+FileSize(bytes):result;
await Task.Delay(3500);
if(IsDisposed||Disposing)return;
cleanButton.Text="垃圾清理";cleanButton.Enabled=true;cleaning=false;
if(cleanupTray!=null){cleanupTray.Text="垃圾清理";cleanupTray.Enabled=true;}
}
}

