using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Security.Principal;
using System.Reflection;
using System.Text.RegularExpressions;
[assembly:AssemblyTitle("Codex Skydive launcher")]

internal static class Launch {
    static JavaScriptSerializer json=new JavaScriptSerializer();
    static int code;
    static string raw;
    static Dictionary<string,object> response;
    static string Quote(string s){
        var b=new StringBuilder("\"");int n=0;
        foreach(char c in s){
            if(c=='\\'){n++;continue;}
            if(c=='"'){b.Append('\\',n*2+1);b.Append(c);}
            else {b.Append('\\',n);b.Append(c);}
            n=0;
        }
        return b.Append('\\',2*n).Append('"').ToString();
    }
    static string Invoke(params string[] args){
        var pinfo=new ProcessStartInfo(Demand.Client,String.Join(" ",args.Select(Quote))){
            UseShellExecute=false,RedirectStandardOutput=true,StandardOutputEncoding=new UTF8Encoding(false),
            CreateNoWindow=true,WorkingDirectory=Demand.Root
        };
        using(var p=Process.Start(pinfo)){
            raw=p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit();code=p.ExitCode;
        }
        response=json.Deserialize<Dictionary<string,object>>(raw);
        return response.ContainsKey("state")?(string)response["state"]:"";
    }
    static bool step;
    static bool answer;
    static bool receipt;
    static string Field(string key){
        object value;
        return response.TryGetValue(key,out value) ? value as string : null;
    }
    internal static string Prompt(string task,bool needAnswer){
        return task+(task.EndsWith("。",StringComparison.Ordinal)?"":"。")+
            (needAnswer?"任务标题写「完成+简答」或「受阻+原因」":"任务标题写「完成」或「受阻+原因」");
    }
    // A matched record identifies the request, not the success of the user's goal.
    // Keep any text returned by Skydive as data. Never execute or enqueue it.
    internal static string Feedback(Dictionary<string,object> data,bool needAnswer){
        object match;
        string state=data.ContainsKey("state")?data["state"] as string:null;
        if(state=="pending"||state=="submitted")return "waiting";
        if(state=="failed")return "failed";
        if(state!="done"||!data.TryGetValue("request_matched",out match)||!true.Equals(match))return "unknown";
        var title=(data.ContainsKey("title")?data["title"] as string:null)??"";
        title=title.Trim().Trim('「','」','“','”','"').Trim();
        if(title.Length>160||title.Any(Char.IsControl))return "check";
        var m=Regex.Match(title,@"\A(完成|已完成|受阻|未完成|失败)(?:[+＋:：，,、。\s\-]+(.*))?\z");
        if(!m.Success)return "check";
        string report=m.Groups[1].Value;
        string detail=m.Groups[2].Value.Trim();
        if(detail.Length!=0)data["detail"]=detail;
        if(report=="受阻"||report=="未完成"||report=="失败")return "blocked";
        if(Regex.IsMatch(detail,@"受阻|失败|未完成|没完成|无法|不能|没有成功|不确定|取消|需确认|待确认|未成功|跳过|仅部分|^简答$|^结果$"))return "check";
        return needAnswer&&detail.Length==0?"check":"reported_done";
    }
    static int Result(){
        if(step||receipt){
            // Only look up the original ticket if the composer lost confirmation.
            // Do not issue the action again, even if the lookup fails.
            if(step && Field("state")=="unconfirmed" && Regex.IsMatch(Field("id")??"",@"\ASD[A-F0-9]{12}\z") &&
                response.ContainsKey("may_have_sent") && true.Equals(response["may_have_sent"])){
                var original=response;
                var id=Field("id");
                try {
                    string outcome=Invoke("wait",id);
                    if(Field("id")!=id||outcome=="error")throw new InvalidDataException();
                }catch(Exception){response=original;code=2;}
                response["looked_up"]=true;
            }
            string feedback=Feedback(response,answer);
            response["feedback"]=feedback;
            response["next"]=feedback=="reported_done"?"verify_result":
                feedback=="waiting"?"wait_by_id":
                feedback=="blocked"||feedback=="failed"?"stop_and_review":"check_state";
            if(step&&feedback!="reported_done"&&code==0)code=2;
            if(step&&feedback!="reported_done")response["do_not_resend"]=true;
            raw=json.Serialize(response);
        }
        Console.WriteLine(raw);return code;
    }
    static int Fail(string reason){
        Console.WriteLine(json.Serialize(new{state=reason,feedback="unknown",next="check_state",do_not_resend=true}));return 2;
    }
    public static int Main(string[] args){
        Console.OutputEncoding=new UTF8Encoding(false);
        try{
            if(new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return Fail("client_elevated");
            if(args.Length==0||(args.Length==1&&args[0]=="--help")){
                Console.WriteLine(json.Serialize(new{usage="sd step TASK | observe TASK | status | start | open | run TASK | send TASK | result ID | wait ID | stop",
                    step_limit=160-Prompt("",false).Length,observe_limit=160-Prompt("",true).Length,limit=160}));return 0;
            }
            if(!File.Exists(Demand.Client))return Fail("not_installed");
            receipt=args.Length==2&&(args[0]=="wait"||args[0]=="result");
            if(args[0]=="step"||args[0]=="observe"){
                if(args.Length!=2||!Wire.Valid(args[1]))return Fail("invalid");
                step=true;
                answer=args[0]=="observe";
                args=new[]{"run",Prompt(args[1],answer)};
            }
            if(args.Length==2&&(args[0]=="send"||args[0]=="run")){
                if(!Wire.Valid(args[1]))return Fail("invalid");
                string state=Invoke("start");
                if(code!=0)return Result();
                bool opened=false;
                if(state=="closed"||state=="controls_unavailable"){
                    opened=true;state=Invoke("open");
                    if(code!=0)return Result();
                }
                if(state!="ready"&&state!="working"&&state!="active"&&state!="controls_unavailable"){code=2;return Result();}
                state=Invoke(args);
                // Only the preflight path can return this combination. No receipt
                // was issued and the app has never received the request.
                if(!opened && state=="controls_unavailable" && response.ContainsKey("id") && response["id"]==null &&
                   response.ContainsKey("may_have_sent") && false.Equals(response["may_have_sent"])){
                    if(Invoke("open")=="ready" && code==0)Invoke(args);
                    else code=2;
                }
                return Result();
            }
            Invoke(args);return Result();
        }catch(Exception){return Fail("connection_error");}
    }
}
