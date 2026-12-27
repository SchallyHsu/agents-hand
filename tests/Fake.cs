using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
class Fake {
    static int Main(string[] a){
        Console.OutputEncoding=new UTF8Encoding(false);
        var e=Environment.GetEnvironmentVariable("SD_FIXTURE");
        var id="SD0123456789AB";
        var j=new JavaScriptSerializer();
        File.AppendAllText("calls.log",j.Serialize(a)+"\n");
        if(a[0]=="start"){Console.WriteLine(j.Serialize(new{state="ready"}));return 0;}
        if(e=="lost"&&a[0]=="run"||e=="unknown"){
            Console.WriteLine(j.Serialize(new{state="unconfirmed",id=id,may_have_sent=true}));return 2;
        }
        string title=e=="lost"?"完成":e;
        Console.WriteLine(j.Serialize(new{state=e=="failed"?"failed":"done",title=title,id=id,request_matched=e!="mismatch"}));return 0;
    }
}
