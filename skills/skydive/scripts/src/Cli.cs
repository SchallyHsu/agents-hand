using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Web.Script.Serialization;
using System.Security.Principal;
using System.Threading;
using System.Runtime.InteropServices;
using System.Management;
using System.Reflection;
[assembly:AssemblyTitle("Codex Skydive CLI")]
internal static class Cli {
    static string currentId;
    static bool mayHaveSent;
    static int broker;
    static int Print(object o,int exit=0){
        Console.WriteLine(new JavaScriptSerializer().Serialize(o));return exit;
    }
    static int Error(string state,string detail){
        return Print(new{state=state,id=currentId,message=detail,may_have_sent=mayHaveSent},2);
    }
    static bool FromCodex(){
        // Look only at this invoking process's parents. Dispatch from packaged Codex Desktop.
        try{
            int current=Process.GetCurrentProcess().Id;
            for(int i=0;i<6;i++){
                int parent;
                using(var p=new ManagementObject("Win32_Process.Handle='"+current+"'"))
                    parent=Convert.ToInt32(p["ParentProcessId"]);
                if(parent<=0||parent==current)return false;
                long a=Native.Started(current),b=Native.Started(parent);
                if(a<=0||b<=0||a<b)return false;
                if(String.Equals(Path.GetFileName(Wire.ImagePath(parent)),"codex.exe",StringComparison.OrdinalIgnoreCase)
                   &&Native.IsOfficial(parent))return true;
                current=parent;
            }
        }catch(Exception){}
        return false;
    }
    static bool SessionPresent(){
        return Process.GetProcessesByName("SkydiveSession").Any(x=>
            x.SessionId==Wire.Session && String.Equals(Wire.ImagePath(x.Id),Wire.Exe("SkydiveSession"),StringComparison.OrdinalIgnoreCase));
    }
    static string Call(string command,Func<bool> verify=null,int connect=1100){
        using(var p=new NamedPipeClientStream(".",Wire.Name,PipeDirection.InOut,PipeOptions.Asynchronous,
                                              TokenImpersonationLevel.Identification)){
            try{p.Connect(connect);}catch(TimeoutException){return SessionPresent()?"session_busy":"offline";}
            broker=Wire.Peer(p,false);
            if(verify!=null)mayHaveSent=true;
            Wire.Write(p,command);
            int checks=0;
            while(true) {
                var reply=Wire.Read(p,18000);
                if(reply!="verify"){
                    try{Wire.Write(p,"received");}catch(IOException){}
                    return reply;
                }
                bool ok=verify!=null&&++checks<=2&&verify();
                Wire.Write(p,ok?"confirmed":"abort");
            }
        }
    }
    [ComImport,Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")] class ActivationManager {}
    [ComImport,Guid("2e941141-7f97-4756-ba1d-9decde894a3d"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IActivation {
        [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)]string app,
            [MarshalAs(UnmanagedType.LPWStr)]string args,int flags,out uint pid);
    }
    static void OpenSkydive(){
        if(!Native.HasDesktop())throw new IOException("桌面未解锁。");
        uint pid;
        int code=((IActivation)new ActivationManager()).ActivateApplication(Native.Package+"!Skydive",null,0,out pid);
        if(code<0)Marshal.ThrowExceptionForHR(code);
        for(int i=0;i<45;i++){
            Thread.Sleep(200);
            int current=Native.ClientPid();
            if(current!=0 && Native.UIAccess(current)==true && Native.Windows(current).Count>0)return;
        }
    }
    static string OnDemand(){
        if(!Native.HasDesktop())return "locked";
        if(!Demand.Available())return "not_installed";
        bool unique;
        using(var startup=new Mutex(true,@"Local\"+Wire.Name+"-starting",out unique)){
            if(!unique)return "starting";
            string state=Call("status",null,150);
            if(state!="offline")return state;
            if(Native.ClientPid()==0)OpenSkydive();
            if(Native.ClientPid()==0)return "closed";
            Demand.Start();
            for(int i=0;i<24;i++){
                state=Call("status",null,400);
                if(state!="offline" && state!="session_busy")return state;
            }
            return "start_failed";
        }
    }
    static int Status(string state){
        int app=Native.ClientPid();
        bool store=false;string note=null;
        if(app!=0)try{
            using(var db=new TaskStore(TaskStore.Locate(app,new StoreProbe()))){db.HighWater();store=true;}
        } catch(Exception e){note=e.Message;}
        bool caller=FromCodex();
        return Print(new{state=state,on_demand=Demand.Available(),session=broker>0 || SessionPresent(),session_pid=broker,
            app_running=app!=0,store=store,store_note=note,codex=caller,
            ready=caller&&store&&state=="ready"});
    }
    static int Poll(TaskStore db,Ticket t,string cmd){
        var watch=Stopwatch.StartNew();
        int deadline=cmd=="send"?10000:cmd=="result"?0:90000;
        while(true){
            var row=t.Match(db.Read(t));
            if(row!=null && t.Row==0){
                t.Row=row.id;t.Submission=row.submission_id;t.Save(false);
            }
            string state=t.Decode(row);
            if(state=="done"||state=="failed"||state=="review"){
                string title=row.title??"";
                if(title.Length>512)title=title.Substring(0,512);
                return Print(new{id=t.Id,state=state,task_id=row.id,request_matched=true,
                    title=title,seconds=row.deactivated>row.activated && row.activated>0 ?
                    (double?)Math.Round(row.deactivated-row.activated,3):null},state=="done"?0:2);
            }
            if(row!=null&&cmd=="send")return Print(new{id=t.Id,state="submitted",task_id=t.Row});
            if(watch.ElapsedMilliseconds>=deadline || (row==null && watch.ElapsedMilliseconds>12000)){
                return Print(new{id=t.Id,state=state,task_id=t.Row,do_not_resend=true},2);
            }
            Thread.Sleep(250);
        }
    }
    static string Ready(){
        string state=Call("status",null,450);
        if(state=="offline")state=OnDemand();
        if(state=="closed"){OpenSkydive();state=Call("status");}
        var t=Stopwatch.StartNew();
        while(t.ElapsedMilliseconds<15000 && (state=="active"||state=="working"||state=="controls_unavailable")){
            Thread.Sleep(430);state=Call("status");
        }
        return state;
    }
    static int Send(string action,string task){
        if(!Wire.Valid(task))return Error("invalid","请给出一条无首尾空格、最多 160 个 UTF-16 单元的单行短指令。");
        if(!FromCodex())return Error("caller","只接受本机官方 Codex 桌面进程下的任务。");
        bool unique;
        using(var gate=new Mutex(true,@"Local\"+Wire.Name+"-sending",out unique)){
            if(!unique)return Error("busy","另一项调用正在进行，未排队。");
            string state=Ready();
            if(state!="ready")return Error(state,"没有发送。请先检查状态。");
            int pid=Native.ClientPid();
            long started=Native.Started(pid);
            if(pid==0||started<=0||Native.UIAccess(pid)!=true)return Error("closed","Skydive 不可用。");
            Directory.CreateDirectory(Ticket.Root);
            if((File.GetAttributes(Ticket.Root)&FileAttributes.ReparsePoint)!=0)throw new IOException("回执目录异常。");
            using(var db=new TaskStore(TaskStore.Locate(pid,new StoreProbe()))){
                var ticket=Ticket.Create(task,db);
                ticket.Save(true);currentId=ticket.Id;
                string answer=Call("send\n"+pid+"\n"+started+"\n"+task,delegate{
                    return Native.HasDesktop() && Native.ClientPid()==pid && Native.Started(pid)==started &&
                        Ticket.Hash(TaskStore.Locate(pid,new StoreProbe()))==db.Profile && db.HighWater()==ticket.Before;
                });
                if(answer!="posted"){
                    mayHaveSent=(answer=="unconfirmed"||answer=="context_changed");
                    return Error(answer,mayHaveSent?"提交情况未明，只按编号复查，勿重发。":"输入框状态发生变化，没有发送。");
                }
                return Poll(db,ticket,action);
            }
        }
    }
    static int Run(string[] args){
        if(args.Length==0||args[0]=="--help")return Print(new{usage="sd status | start | open | run TASK | send TASK | result ID | wait ID | stop",limit=160});
        if(Wire.Admin)return Error("client_elevated","请在普通权限下运行客户端。");
        string cmd=args[0];
        if(args.Length==1){
            if(cmd=="status")return Status(Call("status"));
            if(cmd=="start"){
                if(!FromCodex())return Error("caller","请从 Codex 桌面应用运行。");
                string state=Call("status",null,400);
                return Status(state=="offline"?OnDemand():state);
            }
            if(cmd=="stop"){
                string state=Call("stop",null,10000);
                if(state=="stopped"){
                    for(int i=0;i<25&&SessionPresent();i++)Thread.Sleep(100);
                    if(SessionPresent())state="stopping";
                }
                return Print(new{state=state,session_pid=broker,active_task_cancelled=false},state=="stopped"||state=="offline"?0:2);
            }
            if(cmd=="open"){
                if(!FromCodex())return Error("caller","请从 Codex 桌面应用运行。");
                OpenSkydive();return Status(Call("status"));
            }
        }
        if(args.Length==2){
            if(cmd=="run"||cmd=="send")return Send(cmd,args[1]);
            if(cmd=="wait"||cmd=="result"){
                var t=Ticket.Load(args[1]);currentId=t.Id;
                using(var db=new TaskStore(TaskStore.Locate(Native.ClientPid(),new StoreProbe())))return Poll(db,t,cmd);
            }
        }
        return Error("invalid","无效命令，请查看 --help。");
    }
    [MTAThread] public static int Main(string[] args){
        Console.OutputEncoding=new UTF8Encoding(false);
        try{return Run(args);}
        catch(System.ComponentModel.Win32Exception ex){
            if(ex.NativeErrorCode==1223)return Error("declined","已取消授权。");
            return Error("error",ex.Message);
        }catch(Exception ex){return Error(mayHaveSent?"unconfirmed":"error",ex.Message);}
    }
}
