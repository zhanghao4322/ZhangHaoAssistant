using System;
using System.Management;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
class Reading{
public string key,group,name,source;
public double value;
public Reading(string k,string g,string n,string s,double v){
key=k;group=g;name=n;source=s;value=v>0&&v<151?v:double.NaN;}
}
class History{
public Reading entry;
public double low=double.MaxValue,high=double.MinValue,total;
public long count;
public void Record(Reading r){
entry=r;if(double.IsNaN(r.value))return;
low=Math.Min(low,r.value);high=Math.Max(high,r.value);total+=r.value;count++;}
public string Show(double v){return double.IsNaN(v)?"—":v.ToString("0.#")+" ℃";}
}
static partial class Reader{
static void QueryWmi(string ns,string sql,Action<ManagementObject> action){
try{
using(var q=new ManagementObjectSearcher(ns,sql,new EnumerationOptions{ReturnImmediately=true,Rewindable=false,Timeout=TimeSpan.FromSeconds(3)}))
using(var objects=q.Get())foreach(ManagementObject o in objects)using(o){try{action(o);}catch(Exception){}}
}catch(Exception){}}
const string cim=@"root\cimv2";
static string cpu="处理器";
static Dictionary<int,string> disks=new Dictionary<int,string>();
static List<string> display=new List<string>();
static List<string> providers=new List<string>();
static void Inventory(){
var found=new Dictionary<int,string>();var adapters=new List<string>();
QueryWmi(cim,"SELECT Name FROM Win32_Processor",o=>cpu=Convert.ToString(o["Name"]));
QueryWmi(cim,"SELECT Index,Model FROM Win32_DiskDrive WHERE Index=0",o=>found[Convert.ToInt32(o["Index"])]=Convert.ToString(o["Model"]));
QueryWmi(cim,"SELECT Name FROM Win32_VideoController",o=>adapters.Add(Convert.ToString(o["Name"])));
if(found.Count==0)found[0]="物理磁盘 0";
disks=found;display=adapters;
providers.Clear();
QueryWmi("root","SELECT Name FROM __Namespace",o=>{string n=Convert.ToString(o["Name"]);if(n=="LibreHardwareMonitor"||n=="OpenHardwareMonitor")providers.Add(n);});}
internal static List<Reading> Scan(bool discover){
if(discover)Inventory();
var data=new List<Reading>();
foreach(string source in providers){
QueryWmi("root\\"+source,"SELECT Name,Identifier,Value FROM Sensor WHERE SensorType='Temperature'",o=>{
string id=Convert.ToString(o["Identifier"]),label=Convert.ToString(o["Name"]),k=id.ToLowerInvariant();
string group=k.Contains("cpu")?"处理器":k.Contains("gpu")?"显卡":k.Contains("ram")||k.Contains("memory")?"内存":k.Contains("hdd")||k.Contains("ssd")||k.Contains("nvme")?"硬盘":"主板";
double t=Convert.ToDouble(o["Value"]);if(t>0&&t<151)data.Add(new Reading(source+id,group,label,source,t));});
if(data.Count!=0)break;}
if(!data.Any(x=>x.group=="处理器"))data.Add(new Reading("cpu","处理器",cpu,"未报告芯片温度",double.NaN));
if(!data.Any(x=>x.group=="内存"))data.Add(new Reading("ram","内存","系统内存","未报告内存温度",double.NaN));
try{Video((name,t)=>data.Add(new Reading("video"+data.Count,name.IndexOf("NPU",StringComparison.OrdinalIgnoreCase)>=0?"神经处理器":"显卡",name,"Windows 显示驱动",t)));}catch(Exception){}
foreach(string n in display)if(!data.Any(x=>x.name==n))data.Add(new Reading("display/"+n,n.IndexOf("NPU",StringComparison.OrdinalIgnoreCase)>=0?"神经处理器":"显卡",n,"驱动未报告",double.NaN));
var reliability=new Dictionary<int,double>();bool fallback=false;
foreach(var pair in disks.OrderBy(d=>d.Key)){
var temps=Disk(pair.Key);
if(!temps.Any(t=>!double.IsNaN(t))){
if(!fallback){fallback=true;QueryWmi(@"root\Microsoft\Windows\Storage","SELECT DeviceId,Temperature FROM MSFT_StorageReliabilityCounter",o=>{int id;double t=Convert.ToDouble(o["Temperature"]);if(int.TryParse(Convert.ToString(o["DeviceId"]),out id)&&t>0&&t<151)reliability[id]=t;});}
if(reliability.ContainsKey(pair.Key))temps=new List<double>{reliability[pair.Key]};}
string key="disk/"+pair.Key+"/"+pair.Value;
for(int i=0;i<Math.Max(temps.Count,1);i++){
data.Add(new Reading(key+"/"+i,"硬盘 "+pair.Key,(i==0?"":"传感器 "+i+" · ")+pair.Value,"Windows 存储驱动",temps.Count==0?double.NaN:temps[i]));}}
return data.Where(r=>r.group=="显卡"||r.group=="处理器"||r.group=="内存"||r.group=="硬盘 0").ToList();}
}
partial class PanelMeter{
bool heatBusy,inventoryDone;
int scans;
List<Reading> hardware=new List<Reading>(),nvidia=new List<Reading>();
readonly Dictionary<string,History> log=new Dictionary<string,History>();
void Record(IEnumerable<Reading> list){
foreach(var r in list){History row;if(!log.TryGetValue(r.key,out row))log.Add(r.key,row=new History());row.Record(r);}}
void ScanHeat(bool force){
if(heatBusy)return;heatBusy=true;bool discover=force||!inventoryDone||++scans%12==0;
System.Threading.ThreadPool.QueueUserWorkItem(delegate{
List<Reading> readings;
try{readings=Reader.Scan(discover);}catch(Exception){readings=new List<Reading>();}
try{BeginInvoke((Action)delegate{heatBusy=false;inventoryDone=true;hardware=readings;Record(hardware);Combine();});}catch(InvalidOperationException){} });}
void Combine(){
var all=new List<Reading>(nvidia);
foreach(var v in hardware){
if(v.group=="显卡"||v.group=="神经处理器"){
if(nvidia.Any(n=>n.group==v.group&&n.name==v.name&&!double.IsNaN(n.value)))continue;
if(double.IsNaN(v.value)&&nvidia.Any(n=>n.group==v.group&&n.name==v.name))continue;}
all.Add(v);}
launcher.sensors=all.Select(x=>log[x.key]).ToList();
launcher.updated=DateTime.Now;}
void AddThermalRows(){
var video=hardware.FirstOrDefault(x=>x.group=="显卡"&&!double.IsNaN(x.value));
rows.Add(gpu.Count>0?gpu[0]:item("显卡",-1,video!=null?video.value.ToString("0.#")+" ℃":"—"));
rows.Add(gpu.Count>1?gpu[1]:item("显存",-1,"—"));
var disks=hardware.Where(x=>x.group=="硬盘 0"&&!double.IsNaN(x.value)).ToList();
string value=inventoryDone?"—":"扫描中";
if(disks.Count>0)value=disks[0].value.ToString("0.#")+" ℃";
if(disks.Count>1)value+="    最高 "+disks.Max(t=>t.value).ToString("0.#")+" ℃";
rows.Add(item("硬盘 0 温度",-1,value));}
}
