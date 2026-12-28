using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Text;

[assembly:AssemblyTitle("Skydive On Demand Setup")]
#if WITH_ANTIGRAVITY
[assembly:AssemblyProduct("Codex and Antigravity Skydive Setup")]
#else
[assembly:AssemblyProduct("Codex Skydive On Demand Setup")]
#endif
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
internal static class Setup {
    static readonly SecurityIdentifier Admins=new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null);
    static readonly SecurityIdentifier SystemId=new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null);
    static readonly SecurityIdentifier User=WindowsIdentity.GetCurrent().User;
    static readonly string[] Files={"sd.exe","SkydiveSession.exe"};
    static string Target(string f){return Path.Combine(Demand.Root,f);}
    static bool Elevated(){return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);}
    static void GuardPath(string path){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("reparse point");
    }
    static void CheckFolder(){
        GuardPath(Demand.Root);
        var acl=Directory.GetAccessControl(Demand.Root);
        if(!acl.GetOwner(typeof(SecurityIdentifier)).Equals(Admins))throw new InvalidOperationException("unexpected owner");
    }
    static void CreateFolder(){
        if(Directory.Exists(Demand.Root)||File.Exists(Demand.Root))throw new InvalidOperationException("exists");
        var acl=new DirectorySecurity();
        acl.SetAccessRuleProtection(true,false);
        acl.SetOwner(Admins);
        foreach(var sid in new[]{Admins,SystemId,User}){
            acl.AddAccessRule(new FileSystemAccessRule(sid,sid.Equals(User)?FileSystemRights.ReadAndExecute:FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
        }
        Directory.CreateDirectory(Demand.Root,acl);
        CheckFolder();
    }
    static byte[] Payload(string name){
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var m=new MemoryStream()){
            s.CopyTo(m);return m.ToArray();
        }
    }
    static bool Match(string name){
        var path=Target(name);
        GuardPath(path);
        using(var sha=SHA256.Create()){
            return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)))==Convert.ToBase64String(sha.ComputeHash(Payload(name)));
        }
    }
    static void InstallFile(string name){
        string path=Target(name);
        byte[] data=Payload(name);
        using(var s=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))s.Write(data,0,data.Length);
        var acl=File.GetAccessControl(path);
        acl.SetOwner(Admins);
        File.SetAccessControl(path,acl);
        if(!Match(name)||!File.GetAccessControl(path).GetOwner(typeof(SecurityIdentifier)).Equals(Admins))throw new IOException();
    }
    static dynamic Definition(dynamic service){
        dynamic task=service.NewTask(0);
        task.RegistrationInfo.Source=Demand.Key;
        task.RegistrationInfo.Author="Codex Skydive";
        task.RegistrationInfo.Description="仅在当前用户请求时启动 Skydive 输入助手。无自动触发器。空闲 15 分钟退出。";
        task.Principal.UserId=Demand.Sid;
        task.Principal.LogonType=3;
        task.Principal.RunLevel=1;
        dynamic s=task.Settings;
        s.Enabled=true;
        s.Hidden=false;
        s.AllowDemandStart=true;
        s.StartWhenAvailable=false;
        s.DisallowStartIfOnBatteries=false;
        s.StopIfGoingOnBatteries=false;
        s.WakeToRun=false;
        s.MultipleInstances=2;
        s.ExecutionTimeLimit="PT8H";
        dynamic action=task.Actions.Create(0);
        action.Path=Demand.Server;
        action.WorkingDirectory=Demand.Root;
        return task;
    }
    static int Install(dynamic service,dynamic root){
        if(Directory.Exists(Demand.Root)||File.Exists(Demand.Root))return 11;
        dynamic def=Definition(service);
        bool folder=false,registered=false;
        int stage=20;
        try {
            CreateFolder();folder=true;
            stage=21;
            foreach(string file in Files)InstallFile(file);
            stage=22;
            string sd="O:BAG:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;FRFX;;;"+Demand.Sid+")";
            dynamic task=root.RegisterTaskDefinition(Demand.TaskName,def,2,Demand.Sid,null,3,sd);
            registered=true;
            stage=23;
            if(!Demand.Recognized(task))throw new InvalidOperationException("validation");
            return 0;
        }catch(Exception ex){
            if(registered)root.DeleteTask(Demand.TaskName,0);
            if(folder){
                foreach(string file in Files)if(File.Exists(Target(file))&&Match(file))File.Delete(Target(file));
                if(Directory.GetFileSystemEntries(Demand.Root).Length==0)Directory.Delete(Demand.Root);
            }
            return (stage<<16)|(ex.HResult&65535);
        }
    }
    static int Remove(dynamic root){
        if(!Directory.Exists(Demand.Root))return 31;
        CheckFolder();
        foreach(string file in Files)if(!Match(file))return 32;
        dynamic task=root.GetTask(Demand.TaskName);
        if(!Demand.Recognized(task))return 33;
        if((int)task.State==4 || (int)task.State==2)return 34;
        root.DeleteTask(Demand.TaskName,0);
        foreach(string file in Files)File.Delete(Target(file));
        if(Directory.GetFileSystemEntries(Demand.Root).Length==0)Directory.Delete(Demand.Root);
        return 0;
    }
    [STAThread] public static int Main(string[] args) {
        try{
            if(args.Length!=1)return 1;
            dynamic service=Demand.Connect();
            dynamic root=service.GetFolder("\\");
            if(args[0]=="check"){
                dynamic sample=Definition(service);
                var wrapper=new {Definition=sample};
                if(!Demand.Recognized(wrapper))return 9;
                foreach(string file in Files)if(Payload(file).Length<10240)return 10;
                return 0;
            }
            if(!Elevated() || Demand.Sid!=Owner.Sid)return 2;
            GuardPath(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            if(args[0]=="install")return Install(service,root);
            if(args[0]=="remove")return Remove(root);
            return 4;
        }catch(Exception ex){return ex.HResult;}
    }
}
