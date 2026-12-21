using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Collections.Generic;
using System.Management;
using System.Globalization;
using System.Text;
static partial class Reader {
[DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr sec,uint mode,uint flags,IntPtr template);
[DllImport("kernel32.dll",SetLastError=true)]
static extern bool DeviceIoControl(SafeFileHandle disk,uint code,byte[] data,int length,[Out]byte[] output,int capacity,out int bytes,IntPtr sync);
internal static List<double> Disk(int index){
var list=new List<double>();
using(var disk=CreateFile(@"\\.\PhysicalDrive"+index,0,3,IntPtr.Zero,3,0,IntPtr.Zero)){
if(disk.IsInvalid)return list;
byte[] q=new byte[12],r=new byte[4096];int count;q[0]=52;
if(DeviceIoControl(disk,0x002d1400,q,q.Length,r,r.Length,out count,IntPtr.Zero)&&count>=40){
int n=BitConverter.ToUInt16(r,12);
for(int i=0;i<n&&40+16*i<=count;i++){short t=BitConverter.ToInt16(r,26+16*i);list.Add(t>0&&t<151?t:double.NaN);}}}
return list;}
[StructLayout(LayoutKind.Sequential)]struct Query{public uint adapter,type;public IntPtr address;public uint length;}
[DllImport("gdi32.dll")]static extern int D3DKMTEnumAdapters(IntPtr buffer);
[DllImport("gdi32.dll")]static extern int D3DKMTQueryAdapterInfo(ref Query query);
[DllImport("gdi32.dll")]static extern int D3DKMTCloseAdapter(ref uint adapter);
internal static void Video(Action<string,double> record){
IntPtr table=Marshal.AllocHGlobal(4+20*16),data=Marshal.AllocHGlobal(8192);
try{
Marshal.WriteInt32(table,16);
if(D3DKMTEnumAdapters(table)!=0)return;
int count=Math.Min(16,Marshal.ReadInt32(table));
for(int i=0;i<count;i++){
uint handle=(uint)Marshal.ReadInt32(table,4+20*i);
try{
var q=new Query{adapter=handle,type=65,address=data,length=8192};
string name="图形设备 "+(i+1);
Marshal.Copy(new byte[8192],0,data,8192);
if(D3DKMTQueryAdapterInfo(ref q)==0)name=Marshal.PtrToStringUni(data,4096).TrimEnd('\0');
q.type=62;q.length=64;Marshal.Copy(new byte[64],0,data,64);
if(D3DKMTQueryAdapterInfo(ref q)==0){int temp=Marshal.ReadInt32(data,56);if(temp>0&&temp<=1500)record(name,temp/10.0);}
}finally{D3DKMTCloseAdapter(ref handle);}}
}finally{Marshal.FreeHGlobal(table);Marshal.FreeHGlobal(data);}}
}

