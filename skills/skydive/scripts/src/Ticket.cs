using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal sealed class Ticket {
    public string Id {get;set;}
    public string Profile {get;set;}
    public string RequestHash {get;set;}
    public double Issued {get;set;}
    public long Before {get;set;}
    public long Row {get;set;}
    public string Submission {get;set;}
    public string DispatchCaller {get;set;}
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexSkydive","receipts-v1");
    internal static string Hash(string text) {
        using(var h=SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(new UTF8Encoding(false,true).GetBytes(text)));
    }
    internal static string FileName(string id) {
        if(!ValidId(id)) throw new InvalidDataException("无效任务编号");
        return Path.Combine(Root,id+".bin");
    }
    internal static bool ValidId(string id) { return id!=null && Regex.IsMatch(id,@"\ASD[A-F0-9]{12}\z"); }
    internal static double Now() {return (DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;}
    internal static Ticket Create(string task,TaskStore store) {
        return new Ticket { Id="SD"+Guid.NewGuid().ToString("N").Substring(0,12).ToUpperInvariant(),
            Before=store.HighWater(), Profile=store.Profile, Issued=Now(), RequestHash=Hash(task) };
    }
    internal void Save(bool first) {
        var path=FileName(Id);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        var json=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(this));
        var data=ProtectedData.Protect(json,null,DataProtectionScope.CurrentUser);
        try {
            using(var fd=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) fd.Write(data,0,data.Length);
            if(first) File.Move(temp,path); else File.Replace(temp,path,null);
        } finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    internal static Ticket Load(string id) {
        string path=FileName(id);
        if(!File.Exists(path)) throw new IOException("没有与该编号对应的本地派发凭据。");
        var fi=new FileInfo(path);
        if((fi.Attributes&FileAttributes.ReparsePoint)!=0 || fi.Length>16384) throw new IOException("无效派发凭据。");
        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
        var t=new JavaScriptSerializer().Deserialize<Ticket>(Encoding.UTF8.GetString(bytes));
        if(t==null || t.Id!=id || t.Before<0 || t.Issued<=0 ||
            String.IsNullOrEmpty(t.RequestHash) || String.IsNullOrEmpty(t.Profile)) throw new IOException("派发凭据不匹配。");
        return t;
    }
    internal TaskRow Match(IEnumerable<TaskRow> rows) {
        var matches=rows.Where(r=>r.id>Before && r.request!=null && Hash(r.request)==RequestHash).ToArray();
        if(matches.Length==0 && rows.Any())throw new InvalidDataException("首条新任务不匹配，无法确认提交，请勿重发。");
        if(matches.Length>1) throw new InvalidDataException("出现多条匹配任务，已拒绝选取。");
        if(matches.Length==0) {
            if(Row>0) throw new InvalidDataException("已绑定的任务缺失或发生变化。");
            return null;
        }
        var current=matches[0];
        Guid g;
        if(current.created<Issued-3 || current.created>Issued+90) throw new InvalidDataException("记录时间不匹配。");
        if(current.source!="typed" || !Guid.TryParseExact(current.submission_id,"D",out g) || g==Guid.Empty)
            throw new InvalidDataException("无效的任务来源或提交编号。");
        if(Row!=0 && (Row!=current.id || Submission!=current.submission_id))
            throw new InvalidDataException("提交编号已变更，拒绝回传。");
        return current;
    }
    internal string Decode(TaskRow row) {
        if(row==null)return "unconfirmed";
        string[] errors={"failed","cancelled","canceled","stopped","error","interrupted"};
        if(errors.Contains(row.state)||errors.Contains(row.reason))return "failed";
        if(row.state!="done")return "pending";
        return String.IsNullOrEmpty(row.reason)||row.reason=="success" ? "done" : "review";
    }
}
