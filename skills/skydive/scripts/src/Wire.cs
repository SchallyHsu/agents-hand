using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

internal static class Wire {
    static readonly UTF8Encoding Utf=new UTF8Encoding(false,true);
    internal static readonly int Session=Process.GetCurrentProcess().SessionId;
    internal static string Name { get {return "CodexSkydive3-"+WindowsIdentity.GetCurrent().User.Value+"-"+Session;} }
    internal static string Exe(string name){return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".exe");}
    internal static bool Admin { get {return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);} }
    internal static bool Valid(string s){
        return !String.IsNullOrWhiteSpace(s)&&s.Length<=160&&s.Trim()==s&&
            !s.Any(c=>Char.IsControl(c)||c=='\u2028'||c=='\u2029'||(c>='\u202A'&&c<='\u202E')||(c>='\u2066'&&c<='\u2069'));
    }
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle h,out int pid);
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle h,out int pid);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int mask,bool inherit,int pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p,int flags,StringBuilder path,ref int len);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(int pid,out int session);
    internal static string ImagePath(int pid){
        int session;
        if(pid<=0||!ProcessIdToSessionId(pid,out session)||session!=Session)return "";
        IntPtr h=OpenProcess(0x1000,false,pid);
        if(h==IntPtr.Zero)return "";
        try {
            int n=2048;
            var path=new StringBuilder(n);
            return QueryFullProcessImageName(h,0,path,ref n)?path.ToString():"";
        }finally{CloseHandle(h);}
    }
    internal static int Peer(PipeStream pipe,bool client){
        int pid;
        if(!(client?GetNamedPipeClientProcessId(pipe.SafePipeHandle,out pid):GetNamedPipeServerProcessId(pipe.SafePipeHandle,out pid)))
            throw new IOException("无法确认本地会话身份。");
        var expected=Exe(client?"sd":"SkydiveSession");
        if(!String.Equals(ImagePath(pid),expected,StringComparison.OrdinalIgnoreCase))
            throw new IOException("会话进程位置不匹配。");
        return pid;
    }
    internal static void Write(PipeStream p,string message){
        var b=Utf.GetBytes(message);
        if(b.Length<1||b.Length>1024)throw new InvalidDataException();
        byte[] buf=new byte[b.Length+2];
        buf[0]=(byte)b.Length;buf[1]=(byte)(b.Length>>8);
        Array.Copy(b,0,buf,2,b.Length);
        var a=p.BeginWrite(buf,0,buf.Length,null,null);
        if(!a.AsyncWaitHandle.WaitOne(4000))throw new TimeoutException("写入会话超时。");
        p.EndWrite(a);
    }
    static byte[] ReadN(PipeStream p,int n,int ms){
        byte[] buf=new byte[n];
        long until=Environment.TickCount & 0xffffffffL;
        for(int i=0;i<n;){
            var a=p.BeginRead(buf,i,n-i,null,null);
            int left=ms-(int)(((Environment.TickCount&0xffffffffL)-until)&0x7fffffffL);
            if(left<=0||!a.AsyncWaitHandle.WaitOne(left))throw new TimeoutException("等待会话超时。");
            int got=p.EndRead(a); if(got<=0)throw new EndOfStreamException();
            i+=got;
        }
        return buf;
    }
    internal static string Read(PipeStream p,int ms){
        byte[] b=ReadN(p,2,ms);
        int n=b[0]+256*b[1];
        if(n<1||n>1024)throw new InvalidDataException();
        return Utf.GetString(ReadN(p,n,ms));
    }
}
