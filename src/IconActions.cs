using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml.Linq;

// Preserve the original link or AppsFolder identity when launching.
// Resolve its backing file separately for Explorer and Open With.
partial class Launch
{
    sealed class IconTarget
    {
        public string Raw, FilePath, Arguments, PackageFolder;
        public XElement Entry;
        public string ElevateVerb, WindowVerb;
        public bool Virtual { get { return appId(Raw); } }
        public bool IsFolder { get { return Directory.Exists(FilePath); } }
        public bool CanElevate {
            get {
                if (ElevateVerb != null) return true;
                return !Virtual && File.Exists(FilePath) && IsProgram(FilePath);
            }
        }
        public static bool IsProgram(string path)
        {
            switch ((Path.GetExtension(path) ?? "").ToLowerInvariant()) {
                case ".exe": case ".bat": case ".cmd": case ".com": case ".msc":
                    return true;
                default: return false;
            }
        }

        // Avoid the dynamic binder's cold start when the user first opens the menu.
        public static object ShellCall(object obj, string method, params object[] args)
        {
            return obj.GetType().InvokeMember(method,BindingFlags.InvokeMethod,null,obj,args);
        }

        static string Property(object item, string key)
        {
            try { return Convert.ToString(ShellCall(item,"ExtendedProperty",key)) ?? ""; }
            catch (Exception) { return ""; }
        }

        static object ShellItem(string path)
        {
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            var folder = ShellCall(shell,"NameSpace",appId(path) ? "shell:AppsFolder" : Path.GetDirectoryName(path));
            return folder==null ? null : ShellCall(folder,"ParseName",appId(path) ? path : Path.GetFileName(path));
        }

        public static string ShortcutApp(string path)
        {
            var item=ShellItem(path);
            if(item==null)return null;
            string target=ShortcutAppId(Property(item,"System.Link.TargetParsingPath"));
            if(target!=null)return target;
            string id=Property(item,"System.AppUserModel.ID");
            return appId(id)&&appName(id)!=null?id:null;
        }

        static string VerbName(object verb)
        {
            return Convert.ToString(verb.GetType().InvokeMember("Name",BindingFlags.GetProperty,null,verb,null));
        }

        // Pass only text back from the worker. Shell COM objects stay on their own thread.
        public void InvokeVerb(string name)
        {
            var item=ShellItem(Raw);
            if (item!=null) {
                foreach (object verb in (System.Collections.IEnumerable)ShellCall(item,"Verbs")) {
                    if (VerbName(verb)!=name) continue;
                    ShellCall(verb,"DoIt");
                    return;
                }
            }
            throw new InvalidOperationException("此应用当前不支持这项操作。");
        }

        public IconTarget(XElement entry):this(entry.Value)
        {
            Entry=entry;
            Arguments=(string)entry.Attribute("args")??Arguments;
        }

        public IconTarget(string original)
        {
            Raw = original;
            FilePath = Virtual ? null : original;
            if (!Virtual && !original.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return;
            try {
                var item = ShellItem(Raw);
                if (item == null) return;
                string file = Property(item, "System.Link.TargetParsingPath");
                Arguments = Property(item, "System.Link.Arguments");
                if (File.Exists(file) || Directory.Exists(file)) FilePath = file;
                if (!Virtual) return;

                // MSIX apps may expose a package directory but no ordinary .lnk.
                PackageFolder = Property(item, "System.AppUserModel.PackageInstallPath");
                if (FilePath == null && !String.IsNullOrWhiteSpace(PackageFolder)) {
                    try {
                        var manifest = XDocument.Load(Path.Combine(PackageFolder,"AppxManifest.xml"));
                        var id = Raw.Substring(Raw.LastIndexOf('!') + 1);
                        var app = manifest.Descendants().FirstOrDefault(x =>
                            x.Name.LocalName == "Application" && (string)x.Attribute("Id") == id);
                        string exe = app == null ? null : (string)app.Attribute("Executable");
                        if (!String.IsNullOrEmpty(exe)) {
                            var full = Path.GetFullPath(Path.Combine(PackageFolder,exe));
                            if (full.StartsWith(PackageFolder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)
                                && File.Exists(full)) FilePath = full;
                        }
                    } catch (Exception) { /* keep the virtual location */ }
                }
                foreach (object verb in (System.Collections.IEnumerable)ShellCall(item,"Verbs")) {
                    var name=VerbName(verb);
                    var label=name.Replace("&","").Trim().ToLowerInvariant();
                    if (label=="以管理员身份运行" || label=="run as administrator") ElevateVerb=name;
                    if (label=="打开新窗口" || label=="在新窗口中打开" ||
                        label=="open new window" || label=="open in new window" || label=="new window") WindowVerb=name;
                }
            } catch (Exception) { /* still allow editing or deleting an unavailable entry */ }
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct OpenAsInfo { public string file, type; public uint flags; }

    [DllImport("shell32.dll", ExactSpelling=true, CharSet=CharSet.Unicode)]
    static extern int SHOpenWithDialog(IntPtr owner, ref OpenAsInfo info);
    [DllImport("shell32.dll", ExactSpelling=true, CharSet=CharSet.Unicode)]
    static extern int SHParseDisplayName(string name, IntPtr context, out IntPtr pidl, uint flags, IntPtr attrs);
    [DllImport("shell32.dll", ExactSpelling=true)]
    static extern int SHOpenFolderAndSelectItems(IntPtr pidl, uint count, IntPtr children, uint flags);

    static bool SelectInExplorer(string name)
    {
        IntPtr pidl;
        if (String.IsNullOrEmpty(name) ||
            SHParseDisplayName(name,IntPtr.Zero,out pidl,0,IntPtr.Zero)<0 || pidl==IntPtr.Zero) return false;
        try { return SHOpenFolderAndSelectItems(pidl,0,IntPtr.Zero,0)>=0; }
        finally { Marshal.FreeCoTaskMem(pidl); }
    }

    static ProcessStartInfo ShellLaunch(string path, string verb, string args, XElement entry=null)
    {
        if (appId(path)) {
            if (appName(path)==null) throw new FileNotFoundException("未找到已安装的应用，请编辑或删除此图标。");
            return new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                                        appsPrefix+path) { UseShellExecute=true };
        }
        string cwd=entry==null?null:(string)entry.Attribute("cwd");
        string style=entry==null?null:(string)entry.Attribute("show");
        if(args==null&&entry!=null)args=(string)entry.Attribute("args");
        return new ProcessStartInfo(path) {
            UseShellExecute=true, WorkingDirectory=Directory.Exists(cwd)?cwd:Path.GetDirectoryName(path) ?? "",
            Verb=verb ?? "", Arguments=args ?? "",
            WindowStyle=style=="3"?ProcessWindowStyle.Maximized:style=="7"?ProcessWindowStyle.Minimized:ProcessWindowStyle.Normal
        };
    }

    static ProcessStartInfo WindowLaunch(IconTarget target)
    {
        if (target.IsFolder) {
            return new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                                         "/n,\""+target.FilePath+"\"") { UseShellExecute=true };
        }
        string exe=(Path.GetFileName(target.FilePath) ?? "").ToLowerInvariant();
        // For a registered browser, request a separate window and preserve the link arguments.
        if (String.IsNullOrEmpty(target.PackageFolder)) {
            if (exe=="msedge.exe" || exe=="chrome.exe" || exe=="brave.exe" || exe=="vivaldi.exe") {
                string arg = String.IsNullOrWhiteSpace(target.Arguments) ? "about:blank" : target.Arguments;
                if (arg.StartsWith("--source-shortcut-location=") && !arg.Contains(" ")) arg+=" about:blank";
                return ShellLaunch(target.FilePath,null,"--new-window "+arg,target.Entry);
            }
            if (exe=="firefox.exe" && String.IsNullOrWhiteSpace(target.Arguments))
                return ShellLaunch(target.FilePath,null,"-new-window about:blank",target.Entry);
        }
        return ShellLaunch(target.Raw,null,null,target.Entry);
    }

    void NewWindow(IconTarget target)
    {
        if (target.WindowVerb!=null) target.InvokeVerb(target.WindowVerb);
        else Process.Start(WindowLaunch(target));
        Hide();
    }

    void RunElevated(IconTarget target)
    {
        if (!target.CanElevate) return;
        if (target.ElevateVerb!=null) target.InvokeVerb(target.ElevateVerb);
        else Process.Start(ShellLaunch(target.Raw,"runas",null,target.Entry));
        Hide();
    }

    void Reveal(IconTarget target)
    {
        if (!SelectInExplorer(target.FilePath) &&
            !SelectInExplorer(target.Virtual ? appsPrefix+target.Raw : target.Raw))
            throw new FileNotFoundException("找不到文件位置，请检查图标的目标。");
        Hide();
    }

    void OpenWith(IconTarget target)
    {
        if (!File.Exists(target.FilePath)) return;
        if (!IconTarget.IsProgram(target.FilePath)) {
            var info=new OpenAsInfo{file=target.FilePath,flags=0x24};
            int hr=SHOpenWithDialog(Handle,ref info);
            if (hr==0) { Hide(); return; }
            if (hr==1 || hr==unchecked((int)0x800704C7)) return;
        }
        // Windows does not offer associations for executable files.
        using(var picker=new OpenFileDialog {
            Title="选择用于打开「"+Path.GetFileName(target.FilePath)+"」的应用",
            Filter="应用程序 (*.exe)|*.exe",RestoreDirectory=true,CheckFileExists=true
        }) {
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            Process.Start(new ProcessStartInfo(picker.FileName,"\""+target.FilePath+"\"") {
                UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(picker.FileName)
            });
            Hide();
        }
    }

    void TryAction(Action action)
    {
        try { action(); }
        catch (Win32Exception ex) {
            if (ex.NativeErrorCode!=1223) MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        catch (Exception ex) {
            if (ex.HResult==unchecked((int)0x800704C7)) return;
            MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
    }
}
