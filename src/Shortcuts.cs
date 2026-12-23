using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Xml.Linq;

partial class Launch
{
    // The caption belongs to the dropped shortcut. Its target and launch options
    // must keep working even when that shortcut is later moved or removed.
    static XElement ImportEntry(string path, string caption=null)
    {
        bool link=path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase) && File.Exists(path);
        string name=caption ?? (link ? Path.GetFileNameWithoutExtension(path) : displayName(path));
        var item=new XElement("item",new XAttribute("name",name),path);
        if(!link)return item;
        try {
            var shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            var shortcut=IconTarget.ShellCall(shell,"CreateShortcut",path);
            string dest=ExpandLinkPath(ShortcutField(shortcut,"TargetPath"));
            string args=ShortcutField(shortcut,"Arguments");
            string cwd=ExpandLinkPath(ShortcutField(shortcut,"WorkingDirectory"));
            string style=ShortcutField(shortcut,"WindowStyle");
            string icon=ShortcutField(shortcut,"IconLocation");

            // Store apps may be represented by a shell namespace item instead of a file.
            string app=null;
            if(String.Equals(dest,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),StringComparison.OrdinalIgnoreCase))
                app=ShortcutAppId(args.Trim().Trim('"'));
            if(!File.Exists(dest)&&!Directory.Exists(dest)){
                app=ShortcutAppId(dest) ?? IconTarget.ShortcutApp(path);
                if(app==null)return item; // Keep advertised, broken and other special links usable as links.
            }
            if(app!=null){
                item.Value=app;
            }else{
                if(!Path.IsPathRooted(dest)||dest.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))return item;
                item.Value=Path.GetFullPath(dest);
                if(!String.IsNullOrWhiteSpace(args))item.SetAttributeValue("args",args);
                if(!String.IsNullOrWhiteSpace(cwd)&&Path.IsPathRooted(cwd))item.SetAttributeValue("cwd",cwd);
                if(style=="3"||style=="7")item.SetAttributeValue("show",style);
            }
            item.SetAttributeValue("shortcut",true);
            int comma=icon.LastIndexOf(','),index;
            if(comma>0&&Int32.TryParse(icon.Substring(comma+1),out index)){
                string file=ExpandLinkPath(icon.Substring(0,comma));
                if(Path.IsPathRooted(file)&&!file.StartsWith(@"\\")&&File.Exists(file)){
                    item.SetAttributeValue("iconFile",file);
                    item.SetAttributeValue("iconIndex",index);
                }
            }
            return item;
        }catch(Exception){
            // Importing must not discard a shortcut that Windows can still open.
            return new XElement("item",new XAttribute("name",name),path);
        }
    }

    static string ExpandLinkPath(string value)
    {
        return Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
    }

    static string ShortcutField(object link,string name)
    {
        return Convert.ToString(link.GetType().InvokeMember(name,BindingFlags.GetProperty,null,link,null)) ?? "";
    }

    static string ShortcutAppId(string path)
    {
        const string folder=@"::{4234D49B-0245-4DF3-B780-3893943456E1}\";
        string id=path.StartsWith(appsPrefix,StringComparison.OrdinalIgnoreCase)?path.Substring(appsPrefix.Length):
                  path.StartsWith(folder,StringComparison.OrdinalIgnoreCase)?path.Substring(folder.Length):null;
        return appId(id)&&appName(id)!=null?id:null;
    }

    static bool SameEntry(XElement a,XElement b)
    {
        if(!String.Equals(a.Value,b.Value,StringComparison.OrdinalIgnoreCase))return false;
        if(a.Attribute("shortcut")==null&&b.Attribute("shortcut")==null)return true;
        return String.Equals((string)a.Attribute("name"),(string)b.Attribute("name"),StringComparison.OrdinalIgnoreCase)
            && String.Equals((string)a.Attribute("args"),(string)b.Attribute("args"),StringComparison.Ordinal)
            && String.Equals((string)a.Attribute("cwd"),(string)b.Attribute("cwd"),StringComparison.OrdinalIgnoreCase);
    }

    Image EntryImage(XElement item)
    {
        var file=(string)item.Attribute("iconFile");
        if(!String.IsNullOrEmpty(file)&&File.Exists(file)){
            IntPtr handle;uint id;int index;
            Int32.TryParse((string)item.Attribute("iconIndex"),out index);
            if(PrivateExtractIcons(file,index,32,32,out handle,out id,1,0)==1&&handle!=IntPtr.Zero){
                try{return Icon.FromHandle(handle).ToBitmap();}
                catch(ArgumentException){ /* A stale or invalid custom icon can use the target icon. */ }
                finally{DestroyIcon(handle);}
            }
        }
        return shellImage(appId(item.Value)?appsPrefix+item.Value:item.Value);
    }
}
