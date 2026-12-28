using System;
using System.IO;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;

// Resolve the closest recognized desktop or CLI host. No environment overrides,
// user-supplied process IDs, workspace allowlists, or trust by file name alone.
internal static class Caller {
    internal const string Codex="codex", Desktop="antigravity-desktop", Cli="antigravity-cli", None="none";
#if WITH_ANTIGRAVITY
    internal static readonly bool AntigravityEnabled=true;
#else
    internal static readonly bool AntigravityEnabled=false;
#endif
    internal static readonly string DesktopPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\antigravity\Antigravity.exe");
    internal static readonly string CliPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"agy\bin\agy.exe");
    static readonly string Sid=WindowsIdentity.GetCurrent().User.Value;
    static bool Equal(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileInfoW {
        public uint size;
        [MarshalAs(UnmanagedType.LPWStr)] public string path;
        public IntPtr handle,subject;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct TrustData {
        public uint size;
        public IntPtr policy,sip;
        public uint ui,revocation,choice;
        public IntPtr file;
        public uint action;
        public IntPtr state,url;
        public uint flags,context;
        public IntPtr settings;
    }
    [DllImport("wintrust.dll",ExactSpelling=true,PreserveSig=true)]
    static extern int WinVerifyTrust(IntPtr hwnd,ref Guid policy,ref TrustData data);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern uint GetFinalPathNameByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle handle,StringBuilder path,uint size,uint flags);
    internal static bool GoogleSigned(string path){
        try{
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                var finalPath=new StringBuilder(2048);
                uint count=GetFinalPathNameByHandle(file.SafeFileHandle,finalPath,(uint)finalPath.Capacity,0);
                if(count==0 || count>=finalPath.Capacity || !Equal(finalPath.ToString(),@"\\?\"+path))return false;
                var item=new FileInfoW{size=(uint)Marshal.SizeOf(typeof(FileInfoW)),path=path,handle=file.SafeFileHandle.DangerousGetHandle()};
                var info=Marshal.AllocHGlobal((int)item.size);
                Marshal.StructureToPtr(item,info,false);
                try{
                    var policy=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
                    var data=new TrustData{size=(uint)Marshal.SizeOf(typeof(TrustData)),ui=2,choice=1,file=info,flags=0x1000};
                    if(WinVerifyTrust(new IntPtr(-1),ref policy,ref data)!=0)return false;
                    using(var certificate=X509Certificate.CreateFromSignedFile(path))
                    using(var signer=new X509Certificate2(certificate)){
                        return signer.GetNameInfo(X509NameType.SimpleName,false)=="Google LLC" &&
                               signer.Subject.IndexOf("O=Google LLC,",StringComparison.Ordinal)>=0;
                    }
                }finally{
                    Marshal.DestroyStructure(info,typeof(FileInfoW));
                    Marshal.FreeHGlobal(info);
                    GC.KeepAlive(file);
                }
            }
        }catch(Exception){return false;}
    }
    static bool SameUser(int pid){
        using(var p=new ManagementObject("Win32_Process.Handle='"+pid+"'"))
        using(var owner=p.InvokeMethod("GetOwnerSid",null,null)){
            return owner!=null && Convert.ToUInt32(owner["ReturnValue"])==0 && String.Equals((string)owner["Sid"],Sid,StringComparison.Ordinal);
        }
    }
    static bool IsCandidate(string path){
        string file=Path.GetFileName(path);
        return Equal(file,"Antigravity.exe") || Equal(file,"agy.exe") || Equal(file,"codex.exe") || Equal(file,"Antigravity IDE.exe");
    }
    internal static string Classify(string path,Func<bool> official,Func<string,bool> signedByGoogle,Func<string,string> product){
        if(Equal(Path.GetFileName(path),"codex.exe") && official())return Codex;
#if WITH_ANTIGRAVITY
        if(Equal(path,DesktopPath) && signedByGoogle(path) && product(path)=="Antigravity")return Desktop;
        if(Equal(path,CliPath) && signedByGoogle(path))return Cli;
#endif
        return None;
    }
    internal static string Identify(int pid){
        try{
            var path=Wire.ImagePath(pid);
            long born=Native.Started(pid);
            if(born<=0 || !IsCandidate(path) || !SameUser(pid))return None;
            string type=Classify(path,()=>Native.IsOfficial(pid),GoogleSigned,p=>FileVersionInfo.GetVersionInfo(p).ProductName);
            return Native.Started(pid)==born && Equal(Wire.ImagePath(pid),path)?type:None;
        }catch(Exception){return None;}
    }
    internal static string Resolve(){
        try{
            int current=Process.GetCurrentProcess().Id;
            for(int i=0;i<10;i++){
                long childTime=Native.Started(current);
                if(childTime<=0)return None;
                int parent;
                using(var p=new ManagementObject("Win32_Process.Handle='"+current+"'"))
                    parent=Convert.ToInt32(p["ParentProcessId"]);
                if(parent<=0||parent==current||childTime!=Native.Started(current))return None;
                long parentTime=Native.Started(parent);
                if(parentTime<=0||parentTime>childTime)return None;
                var path=Wire.ImagePath(parent);
                if(String.IsNullOrEmpty(path))return None;
                if(IsCandidate(path)){
                    string id=Identify(parent);
                    if(id==Codex && i>=6)return None;
                    return Native.Started(parent)==parentTime?id:None;
                }
                current=parent;
            }
        }catch(Exception){}
        return None;
    }
}
