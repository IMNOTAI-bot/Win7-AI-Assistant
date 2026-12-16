using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

static class Json {
    static JavaScriptSerializer Codec() {return new JavaScriptSerializer {MaxJsonLength=16000000,RecursionLimit=35};}
    public static string Write(object v){return Codec().Serialize(v);}
    public static T Read<T>(string v){return Codec().Deserialize<T>(v);}
    public static string Get(Map m,string k){object o;return m!=null && m.TryGetValue(k,out o) && o!=null ? o.ToString():"";}
    public static string Cut(string v,int n){if(v.Length<=n)return v;return v.Substring(0,Char.IsHighSurrogate(v[n-1])?n-1:n)+"…";}
}
class Config {
    public string Endpoint {get;set;} public string Model {get;set;} public string Secret {get;set;}
    public bool Stream {get;set;} public bool Search {get;set;} public bool Browser {get;set;} public bool Desktop {get;set;}
    public Config(){Endpoint="";Model="deepseek-flash";Secret="";Stream=true;Search=true;Browser=true;}
    public static string Normalize(string raw){
        Uri u;
        if(!Uri.TryCreate(raw.Trim(),UriKind.Absolute,out u)||u.UserInfo!=""||u.Query!=""||u.Fragment!=""||
           (u.Scheme!="https" && !(u.Scheme=="http" && u.IsLoopback))) throw new Exception("请输入 HTTPS 接口地址（本机服务可用 HTTP），不要附带密钥或查询参数。");
        string url=u.AbsoluteUri.TrimEnd('/');
        if(url.EndsWith("/chat/completions",StringComparison.OrdinalIgnoreCase))return url;
        return url+(u.AbsolutePath=="/"?"/v1":"")+"/chat/completions";
    }
    public void SetKey(string key){Secret=key==""?"":Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key),null,DataProtectionScope.CurrentUser));}
    public string Key(){return String.IsNullOrEmpty(Secret)?"":Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Secret),null,DataProtectionScope.CurrentUser));}
}
class Msg {
    public string role {get;set;} public string content {get;set;}
    public Msg(){} public Msg(string r,string c){role=r;content=c;}
}
class Session {
    public string Id=Guid.NewGuid().ToString("N"); public string Title="新建对话";
    public List<Msg> Items=new List<Msg>();
    public List<Msg> Context(){
        List<Msg> result=new List<Msg>(); int n=0;
        for(int i=Items.Count-1;i>=0 && result.Count<24;i--){Msg m=Items[i];if(m.role!="user"&&m.role!="assistant")continue;
            if(n+m.content.Length>24000)break;n+=m.content.Length;result.Insert(0,m);}
        if(result.Count>0 && result[0].role=="assistant")result.RemoveAt(0);return result;
    }
}
class Store {
    public string Root; public Store(string dir){Root=dir;Directory.CreateDirectory(Root);}
    public string FileName(string name){return Path.Combine(Root,name);}
    public void Put(string name,string value){
        string path=FileName(name), tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(tmp,value,new UTF8Encoding(false));if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public Config Load(){string path=FileName("settings.json");return File.Exists(path)?Json.Read<Config>(File.ReadAllText(path)):new Config();}
    public void Save(Config c){Put("settings.json",Json.Write(c));}
    public void Save(Session s){Put(s.Id+".chat",Json.Write(s.Title)+"\n"+Json.Write(s.Items));}
    public void Remove(Session s){File.Delete(FileName(s.Id+".chat"));}
    public List<Session> List(){
        List<Session> a=new List<Session>(); FileInfo[] files=new DirectoryInfo(Root).GetFiles("*.chat");
        Array.Sort(files,delegate(FileInfo x,FileInfo y){return y.LastWriteTimeUtc.CompareTo(x.LastWriteTimeUtc);});
        foreach(FileInfo f in files){try{using(StreamReader r=f.OpenText()){a.Add(new Session{Id=Path.GetFileNameWithoutExtension(f.Name),Title=Json.Read<string>(r.ReadLine())??"对话"});}}catch(Exception){continue;}}
        return a;
    }
    public Session Open(Session s){using(StreamReader r=File.OpenText(FileName(s.Id+".chat"))){r.ReadLine();s.Items=Json.Read<List<Msg>>(r.ReadToEnd());return s;}}
}
class Job {
    public volatile bool Stopped; volatile HttpWebRequest request;
    public void Stop(){Stopped=true;HttpWebRequest r=request;if(r!=null)r.Abort();}
    public void Check(){if(Stopped)throw new OperationCanceledException();}
    static string Extract(string raw,bool stream){
        Map obj=Json.Read<Map>(raw);if(obj==null||!obj.ContainsKey("choices"))throw new Exception("接口没有返回聊天内容，请检查模型、额度和接口路径。");
        System.Collections.IList a=obj["choices"] as System.Collections.IList;if(a==null||a.Count==0)return "";
        Map first=(Map)a[0];object data;if(!first.TryGetValue(stream?"delta":"message",out data))return "";
        return Json.Get(data as Map,"content");
    }
    public static string Decode(StreamReader r,bool stream,Action<string> progress){
        if(!stream){string text=Extract(r.ReadToEnd(),false);if(String.IsNullOrEmpty(text))throw new Exception("接口返回了空消息。");return text;}
        StringBuilder b=new StringBuilder();string line;int last=Environment.TickCount;
        while((line=r.ReadLine())!=null){
            if(line.StartsWith("{" ) && b.Length==0)return Extract(line,false);
            if(!line.StartsWith("data:"))continue;string value=line.Substring(5).Trim();if(value=="[DONE]")break;if(value=="")continue;
            b.Append(Extract(value,true));if(b.Length>500000)throw new Exception("回复过长，请缩小问题范围。");
            if(progress!=null && Environment.TickCount-last>75){progress(b.ToString());last=Environment.TickCount;}
        }
        if(b.Length==0)throw new Exception("没有收到回复，请尝试关闭流式显示。");return b.ToString();
    }
    public string Ask(Config c,List<Msg> msgs,bool stream,Action<string> progress){
        Check();string endpoint=Config.Normalize(c.Endpoint);
        if(endpoint.StartsWith("https:")){
            try{ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;}
            catch(NotSupportedException){throw new Exception("当前 .NET 不支持 TLS 1.2，请先更新 Win7 SP1 和 .NET 3.5 的 TLS 补丁，未发送密钥。");}
        }
        HttpWebRequest h=(HttpWebRequest)WebRequest.Create(endpoint);request=h;
        h.Method="POST";h.AllowAutoRedirect=false;h.Timeout=120000;h.ReadWriteTimeout=120000;h.ContentType="application/json; charset=utf-8";
        h.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;h.ServicePoint.Expect100Continue=false;
        string key=c.Key();if(key!="")h.Headers["Authorization"]="Bearer "+key;
        byte[] body=Encoding.UTF8.GetBytes(Json.Write(new {model=c.Model,messages=msgs,stream=stream}));h.ContentLength=body.Length;
        try{
            Check();using(Stream s=h.GetRequestStream()){s.Write(body,0,body.Length);}
            using(HttpWebResponse resp=(HttpWebResponse)h.GetResponse()){
                if((int)resp.StatusCode>=300)throw new Exception("接口发生重定向，请直接填写最终接口地址。");
                using(StreamReader r=new StreamReader(resp.GetResponseStream(),Encoding.UTF8)){
                    return Decode(r,stream && resp.ContentType.IndexOf("application/json",StringComparison.OrdinalIgnoreCase)<0,progress);
                }
            }
        }catch(WebException e){Check();HttpWebResponse resp=e.Response as HttpWebResponse;
            if(resp==null)throw new Exception("无法连接接口（"+e.Status+"），请检查网络、证书和 TLS 1.2 支持。");
            using(resp){int code=(int)resp.StatusCode;throw new Exception("接口返回 HTTP "+code+"："+(code==401||code==403?"请核对密钥与权限。":code==429?"请求过多或余额不足。":"请检查模型名称、接口路径和服务状态。"));}
        }catch(ArgumentException){throw new Exception("无法解析接口响应，请检查是否兼容 Chat Completions。");}
        finally{request=null;}
    }
}
