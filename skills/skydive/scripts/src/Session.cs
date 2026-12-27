using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Reflection;
[assembly:AssemblyTitle("Skydive local session")]
[assembly:AssemblyProduct("Skydive local session for Codex")]
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

// Administrative scope is limited to the official Skydive composer. Never
// execute caller-provided code, open a caller-specified path or access the DB here.
internal static class Session {
    static volatile bool stop;
    static long last=Stopwatch.GetTimestamp();
    static Control ui;
    static string State(Client client) {
        if(!Native.HasDesktop())return "locked";
        var s=client.Read();
        if(s.HasDraft)return "draft";
        if(s.ReadOnly)return "read_only";
        return s.Ready?"ready":s.State;
    }
    static string Status(){
        if(!Native.HasDesktop())return "locked";
        int pid=Native.ClientPid();
        if(pid==0)return "closed";
        if(Native.UIAccess(pid)!=true)return "app_permission";
        return State(new Client(pid));
    }
    static string Dispatch(PipeStream p,string[] pieces,int caller) {
        int pid;long started;
        if(pieces.Length!=4||!Int32.TryParse(pieces[1],out pid)||!Int64.TryParse(pieces[2],out started)||
            !Wire.Valid(pieces[3])||pid<=0||started<=0)return "invalid";
        Action check=delegate{
            if(stop||!Native.HasDesktop()||Native.ClientPid()!=pid||Native.Started(pid)!=started||
                Native.UIAccess(pid)!=true||Wire.Peer(p,true)!=caller)throw new IOException();
        };
        check();
        var client=new Client(pid);
        var state=State(client);
        if(state!="ready")return state;
        try {
            client.Enter(pieces[3],delegate{
                check();
                Wire.Write(p,"verify");
                if(Wire.Read(p,4000)!="confirmed")throw new IOException();
                check();
            });
            return "posted";
        } catch(Exception){return "unconfirmed";}
    }
    static void Handle(NamedPipeServerStream p) {
        int caller=Wire.Peer(p,true);
        using(var file=File.OpenRead(Wire.Exe("sd")))
        using(var sha=SHA256.Create()) {
            if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=PeerBuild.Digest)return;
        }
        string input=Wire.Read(p,3000);
        string answer;
        try {
            if(input=="status")answer=Status();
            else if(input=="stop"){stop=true;answer="stopped";}
            else if(input.StartsWith("send\n",StringComparison.Ordinal))answer=Dispatch(p,input.Split('\n'),caller);
            else answer="invalid";
        } catch(Exception){answer="context_changed";}
        if(answer=="posted")Interlocked.Exchange(ref last,Stopwatch.GetTimestamp());
        Wire.Write(p,answer);
        // Keep the pipe open until the client has received the reply.
        try { Wire.Read(p,1200); } catch(Exception) {}
    }
    static void Serve() {
        try {
            var policy=new PipeSecurity();
            policy.SetAccessRuleProtection(true,false);
            policy.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),
                PipeAccessRights.FullControl,AccessControlType.Deny));
            policy.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
            while(!stop){
                using(var p=new NamedPipeServerStream(Wire.Name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
                                                       PipeOptions.Asynchronous,4096,4096,policy)){
                    p.WaitForConnection();
                    try{Handle(p);}catch(Exception){}
                }
            }
        } catch(Exception) {}
        finally{stop=true;try{ui.BeginInvoke((Action)Application.ExitThread);}catch(Exception){}}
    }
    [STAThread] static int Main(string[] args){
        if(args.Length!=0||!Wire.Admin||Wire.Session==0||!Environment.UserInteractive||!Demand.InPlace)return 3;
        bool unique;
        using(var gate=new Mutex(true,@"Local\"+Wire.Name+"-broker",out unique)){
            if(!unique)return 4;
            Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
            Application.EnableVisualStyles();
            using(ui=new Control())
            using(var menu=new ContextMenuStrip())
            using(var icon=new NotifyIcon())
            using(var idle=new System.Windows.Forms.Timer()){
                var handle=ui.Handle;
                menu.Items.Add("Skydive  ·  空闲 15 分钟退出").Enabled=false;
                menu.Items.Add("停止接收新任务并退出",null,delegate{stop=true;Application.ExitThread();});
                icon.Icon=SystemIcons.Application;
                icon.Text="Skydive  ·  按需助手，右键退出";
                icon.ContextMenuStrip=menu;icon.Visible=true;
                idle.Interval=10000;
                idle.Tick+=delegate{
                    if(Stopwatch.GetTimestamp()-Interlocked.Read(ref last)>=900L*Stopwatch.Frequency){
                        stop=true;Application.ExitThread();
                    }
                };
                idle.Start();
                var worker=new Thread(Serve){IsBackground=true};
                worker.SetApartmentState(ApartmentState.MTA);
                worker.Start();
                Application.Run();
                stop=true;icon.Visible=false;
            }
        }
        return 0;
    }
}
