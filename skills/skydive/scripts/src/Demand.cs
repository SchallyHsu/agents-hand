using System;
using System.IO;
using System.Security.Principal;
using System.Runtime.InteropServices;

internal static class Demand {
    internal const string TaskName="Codex Skydive On Demand";
    internal const string Key="Codex.Skydive.OnDemand.v1";
    internal static string Sid { get { return WindowsIdentity.GetCurrent().User.Value; } }
    internal static string Root { get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"CodexSkydive");} }
    internal static string Server { get {return Path.Combine(Root,"SkydiveSession.exe");} }
    internal static string Client { get {return Path.Combine(Root,"sd.exe");} }
    internal static bool InPlace { get {
        return String.Equals(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'),Root,StringComparison.OrdinalIgnoreCase);
    } }
    internal static dynamic Connect(){
        dynamic s=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true));
        s.Connect();return s;
    }
    internal static bool Recognized(dynamic task) {
        dynamic d=task.Definition;
        if((string)d.RegistrationInfo.Source!=Key || (int)d.Triggers.Count!=0 ||
            (int)d.Actions.Count!=1 || (int)d.Principal.LogonType!=3 || (int)d.Principal.RunLevel!=1)return false;
        dynamic a=d.Actions.Item(1);
        string identity=(string)d.Principal.UserId;
        if(!String.Equals(identity,Sid,StringComparison.OrdinalIgnoreCase) &&
           !String.Equals(identity,WindowsIdentity.GetCurrent().Name,StringComparison.OrdinalIgnoreCase)){
            var u=(SecurityIdentifier)new NTAccount(identity).Translate(typeof(SecurityIdentifier));
            if(u.Value!=Sid)return false;
        }
        return (int)a.Type==0 && String.Equals((string)a.Path,Server,StringComparison.OrdinalIgnoreCase)
            && String.IsNullOrEmpty((string)a.Arguments) &&
            String.Equals((string)a.WorkingDirectory,Root,StringComparison.OrdinalIgnoreCase);
    }
    internal static dynamic Get(){
        dynamic folder=Connect().GetFolder("\\");
        return folder.GetTask(TaskName);
    }
    internal static bool Available(){
        if(!InPlace||!File.Exists(Server))return false;
        try {dynamic t=Get();return (bool)t.Enabled && Recognized(t);}catch{return false;}
    }
    internal static void Start(){
        if(!InPlace)throw new InvalidOperationException("请使用受保护的已安装客户端。");
        dynamic job=Get();
        if(!(bool)job.Enabled || !Recognized(job))throw new InvalidOperationException("按需任务不可用或配置已变更。");
        job.Run(null);
    }
}
