using System;
using System.IO;
using System.Runtime.InteropServices;

[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

// Test routing without launching apps or submitting desktop tasks.
internal static class CallerTests {
    static int count;
    static void Expect(string test, bool ok) {
        if (!ok) throw new Exception("Failed: " + test);
        count++;
    }
    static string Host(string path, bool official=false, bool google=false, string product="Antigravity") {
        return Caller.Classify(path, () => official, _ => google, _ => product);
    }
    static int Main(string[] args) {
        bool dual = args.Length==1 && args[0]=="dual";
        Expect("build configuration", Caller.AntigravityEnabled==dual);
        Expect("packaged Codex", Host("codex.exe",official:true)==Caller.Codex);
        Expect("unpackaged Codex", Host("codex.exe")==Caller.None);
        Expect("unrelated binary", Host("other.exe",official:true,google:true)==Caller.None);
        Expect("signed desktop", Host(Caller.DesktopPath,google:true)==(dual?Caller.Desktop:Caller.None));
        Expect("signed CLI", Host(Caller.CliPath,google:true)==(dual?Caller.Cli:Caller.None));
        Expect("unsigned CLI", Host(Caller.CliPath)==Caller.None);
        Expect("unsigned desktop", Host(Caller.DesktopPath)==Caller.None);
        Expect("unexpected product", Host(Caller.DesktopPath,google:true,product:"Other")==Caller.None);
        Expect("unapproved path", Host(Path.Combine(Path.GetTempPath(),"agy.exe"),google:true)==Caller.None);
        Expect("old IDE", Host("Antigravity IDE.exe",google:true)==Caller.None);
        Expect("no standalone language server", Host("language_server.exe",google:true)==Caller.None);
        Expect("reject unsigned test executable", !Caller.GoogleSigned(typeof(CallerTests).Assembly.Location));
        Console.WriteLine("{0} caller checks passed ({1})", count, dual?"dual":"Codex only");
        return 0;
    }
}
