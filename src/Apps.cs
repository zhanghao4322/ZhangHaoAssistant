using System;
using System.IO;
using System.Xml.Linq;
using System.Diagnostics;
partial class Launch{
const string appsPrefix=@"shell:AppsFolder\";
static bool appId(string p){return !String.IsNullOrEmpty(p)&&!Path.IsPathRooted(p)&&p.IndexOfAny(new char[]{'\\','/',':','"'})<0;}
static string appName(string id){
if(!appId(id))return null;
try{dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));dynamic folder=shell.NameSpace("shell:AppsFolder");dynamic item=folder.ParseName(id);if(item!=null)return (string)item.Name;}catch{}return null;}
static string displayName(string p){return appName(p)??(appId(p)?p:Directory.Exists(p)?new DirectoryInfo(p).Name:Path.GetFileNameWithoutExtension(p));}
void migrateApps(){
bool dirty=false;
foreach(var x in root.Descendants("item")){
string p=x.Value;
if(x.Attribute("shortcut")!=null||!appId(p)||(string)x.Attribute("name")!=Path.GetFileNameWithoutExtension(p))continue;
string name=appName(p);if(!string.IsNullOrEmpty(name)&&name!=(string)x.Attribute("name")){x.SetAttributeValue("name",name);dirty=true;}}
if(dirty)save();}
}
