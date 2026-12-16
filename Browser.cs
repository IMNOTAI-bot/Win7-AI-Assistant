using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

// .NET 3.5 has no WebSocket client. This connection is only for the loopback endpoint of our own Chromium process.
sealed class DevSocket : IDisposable {
    TcpClient tcp=new TcpClient(); NetworkStream wire; RNGCryptoServiceProvider rng=new RNGCryptoServiceProvider();
    public DevSocket(int port,string path){
        if(!path.StartsWith("/devtools/")||path.Contains("\r")||path.Contains("\n"))throw new Exception(Ui.DebugUrl);
        tcp.ReceiveTimeout=12000;tcp.SendTimeout=5000;tcp.Connect(IPAddress.Loopback,port);wire=tcp.GetStream();
        byte[] nonce=new byte[16];rng.GetBytes(nonce);string key=Convert.ToBase64String(nonce);
        byte[] hand=Encoding.ASCII.GetBytes("GET "+path+" HTTP/1.1\r\nHost: 127.0.0.1:"+port+"\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: "+key+"\r\nSec-WebSocket-Version: 13\r\n\r\n");wire.Write(hand,0,hand.Length);
        string h="";while(!h.EndsWith("\r\n\r\n")&&h.Length<4096)h+=(char)ByteIn();
        using(SHA1 sha=SHA1.Create()){
            string expected=Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key+"258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            if(!h.StartsWith("HTTP/1.1 101 ")||!h.Contains(expected)){Dispose();throw new Exception(Ui.Handshake);}
        }
    }
    int ByteIn(){int b=wire.ReadByte();if(b<0)throw new EndOfStreamException();return b;}
    void Frame(int opcode,byte[] bytes){
        byte[] mask=new byte[4];rng.GetBytes(mask);int n=bytes.Length;if(n>65535)throw new Exception(Ui.Frame);
        using(MemoryStream m=new MemoryStream()){m.WriteByte((byte)(128|opcode));m.WriteByte((byte)(128|(n<126?n:126)));if(n>=126){m.WriteByte((byte)(n>>8));m.WriteByte((byte)n);}m.Write(mask,0,4);
            for(int i=0;i<n;i++)m.WriteByte((byte)(bytes[i]^mask[i%4]));byte[] data=m.ToArray();wire.Write(data,0,data.Length);}
    }
    string Receive(){using(MemoryStream result=new MemoryStream()){
        for(;;){int op=ByteIn(),n=ByteIn();if(n>=128||(op&15)==8)throw new EndOfStreamException();
            if(n>=126){int count=n==126?2:8;n=0;while(count-->0){n=checked(n*256+ByteIn());}}
            if(n+result.Length>2000000)throw new Exception(Ui.ResponseSize);byte[] data=new byte[n];int pos=0;
            while(pos<n){int k=wire.Read(data,pos,n-pos);if(k<=0)throw new EndOfStreamException();pos+=k;}
            if((op&15)==9){Frame(10,data);continue;}if((op&15)==10)continue;
            result.Write(data,0,n);if((op&128)!=0)return Encoding.UTF8.GetString(result.ToArray());
        }
    }}
    public Map Call(string method,object args){Frame(1,Encoding.UTF8.GetBytes(Json.Write(new {id=1,method=method,@params=args})));
        for(int i=0;i<100;i++){Map m=Json.Read<Map>(Receive());if(Json.Get(m,"id")!="1")continue;if(m.ContainsKey("error"))throw new Exception(Ui.Unsupported);return (Map)m["result"];}
        throw new Exception(Ui.Timeout);
    }
    public void Dispose(){tcp.Close();}
}
sealed class Browser {
    readonly string root;readonly bool headless;Process owner;int port;string browserPath,pagePath,lastPage;
    public Browser(string directory,bool test){root=directory;headless=test;}
    public static string Find(){
        foreach(string folder in new string[]{Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetEnvironmentVariable("ProgramW6432"),Environment.GetEnvironmentVariable("ProgramFiles(x86)")}){
            if(String.IsNullOrEmpty(folder))continue;
            foreach(string app in new string[]{@"Google\Chrome\Application\chrome.exe",@"Microsoft\Edge\Application\msedge.exe",@"Supermium\chrome.exe",@"Supermium\Application\chrome.exe"}){
                string f=Path.Combine(folder,app);if(File.Exists(f))return f;
            }
        }throw new Exception(Ui.NotInstalled);
    }
    public static Uri Public(string raw,bool resolve){
        Uri u;IPAddress ip;
        if(raw.Length>4096||!Uri.TryCreate(raw,UriKind.Absolute,out u)||(u.Scheme!="https"&&u.Scheme!="http")||!u.IsDefaultPort||u.UserInfo!=""||u.IsLoopback||!u.Host.Contains(".")||u.Host.EndsWith(".local")||IPAddress.TryParse(u.Host,out ip))throw new Exception(Ui.PublicUrl);
        if(resolve)foreach(IPAddress a in Dns.GetHostAddresses(u.DnsSafeHost)){
            byte[] p=a.GetAddressBytes();if(IPAddress.IsLoopback(a)||(p.Length==4?(p[0]==10||p[0]==0||p[0]==127||p[0]>=224||p[0]==192&&p[1]==168||p[0]==172&&p[1]>=16&&p[1]<=31||p[0]==169&&p[1]==254||p[0]==100&&p[1]>=64&&p[1]<=127):((p[0]&224)!=32)))throw new Exception(Ui.Private);
        }return u;
    }
    public void Start(Job job){
        job.Check();if(owner!=null&&!owner.HasExited && port!=0)return;
        string exe=Find();Directory.CreateDirectory(root);string active=Path.Combine(root,"DevToolsActivePort");
        DateTime before=File.GetLastWriteTimeUtc(active);port=0;pagePath=null;lastPage=null;
        ProcessStartInfo psi=new ProcessStartInfo(exe,"--user-data-dir=\""+root+"\" --remote-debugging-port=0 --remote-debugging-address=127.0.0.1 --no-first-run --no-default-browser-check --disable-extensions --disable-background-mode --disable-sync --disable-features=msEdgeFirstRunExperience --incognito "+(headless?"--headless=new --disable-gpu ":"")+"about:blank");
        psi.UseShellExecute=false;owner=Process.Start(psi);
        for(int i=0;i<150;i++){
            Thread.Sleep(100);
            if(owner.HasExited)break;
            try{if(File.GetLastWriteTimeUtc(active)==before)continue;string[] lines=File.ReadAllLines(active);int n;
                if(lines.Length<2||!Int32.TryParse(lines[0],out n)||!lines[1].StartsWith("/devtools/browser/"))continue;
                browserPath=lines[1];
                using(DevSocket ws=new DevSocket(n,browserPath)){
                    Map m=ws.Call("Target.getTargets",new {});foreach(Map info in (System.Collections.IEnumerable)m["targetInfos"]){
                        if(Json.Get(info,"type")=="page" && Json.Get(info,"url")=="about:blank"){pagePath="/devtools/page/"+Json.Get(info,"targetId");port=n;job.Check();return;}
                    }
                }
            }catch(IOException){}catch(SocketException){}
        }throw new Exception(Ui.NoBrowser);
    }
    Map Call(string method,object args){if(owner==null||owner.HasExited||port==0)throw new Exception(Ui.NoPage);using(DevSocket ws=new DevSocket(port,pagePath))return ws.Call(method,args);}
    string Eval(string expression){Map r=Call("Runtime.evaluate",new {expression=expression,returnByValue=true});if(r.ContainsKey("exceptionDetails"))throw new Exception(Ui.Changed);return Json.Get((Map)r["result"],"value");}
    const string Elements="Array.from(document.querySelectorAll('a[href],button,input,textarea,[role=button]')).filter(e=>e.getClientRects().length&&!e.disabled&&!['password','file','hidden'].includes(e.type)).slice(0,100)";
    const string Label="e=>String(e.innerText||e.getAttribute('aria-label')||e.placeholder||e.title||e.name||e.type||e.tagName).trim().slice(0,80)";
    string Snapshot(bool search){
        string url=Eval("location.href");if(!(headless&&url=="about:blank"))Public(url,true);
        string script="(()=>{if(location.href!=="+Json.Write(url)+")return '';const els="+Elements+",label="+Label+";"+
            "const clean=e=>(e?.innerText?.trim()||e?.textContent||'').replace(/\\s+/g,' ').trim();const hits=Array.from(document.querySelectorAll('li.b_algo')).map(e=>{let a=e.querySelector('h2 a');if(!a||!/^https?:/.test(a.href))return '';return (clean(a)||a.title||a.hostname).slice(0,140)+'\\n'+a.href+'\\n'+clean(e.querySelector('.b_caption p,p,.b_snippet')).slice(0,240)}).filter(Boolean).slice(0,8);"+
            "return document.title+'\\n'+location.href+'\\n'+("+(search?"true":"false")+"&&hits.length?hits.join('\\n\\n').slice(0,6500):(document.body?.innerText||'').slice(0,4000)+'\\n'+els.map((e,i)=>i+': '+e.tagName+' '+label(e)).join('\\n').slice(0,2500))})()";
        string v=Eval(script);if(v=="")throw new Exception(Ui.Navigating);lastPage=url;return v;
    }
    public string Navigate(string url,bool search,Job j){Public(url,true);Start(j);j.Check();Map r=Call("Page.navigate",new {url=url});if(r.ContainsKey("errorText"))throw new Exception(Ui.OpenFailed+Json.Get(r,"errorText"));return Read(search,j);}
    public string Read(bool search,Job j){
        // A redirect page may have a body but no actual results yet.
        string ready=search?"!!document.querySelector('li.b_algo h2 a[href]')":"document.readyState!=='loading' && !!document.body && document.body.innerText.length>0";
        for(int i=0;i<32;i++){j.Check();Thread.Sleep(250);if(i>=2 && Eval(ready)=="True")break;}
        j.Check();string snapshot=Snapshot(search);
        if(search && snapshot.Trim()==lastPage)throw new Exception(Ui.EmptySearch);
        return snapshot;
    }
    public string Act(int i,string text,Func<string,bool> confirm,Job j){
        if(lastPage==null||i<0||i>=100)throw new Exception(Ui.NoElement);
        string get="const e=("+Elements+")["+i+"],label="+Label+";if(!e||location.href!=="+Json.Write(lastPage)+")return '';const info=[e.tagName,label(e),e.type,e.href||'',e.id].join(' ');";
        string info=Eval("(()=>{"+get+"return info})()");if(info=="")throw new Exception(Ui.Changed);
        if(!confirm(lastPage+"\n"+info+"\n"+(text==null?Ui.ClickElement:Ui.FillElement+text)))throw new OperationCanceledException();
        j.Check();string action=text==null?"e.click();":"if(!['INPUT','TEXTAREA'].includes(e.tagName)||!['text','search','email','url','tel','textarea'].includes(e.type)||e.readOnly)return '';e.focus();e.value="+Json.Write(text)+";e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));";
        if(Eval("(()=>{"+get+"if(info!=="+Json.Write(info)+")return '';"+action+"return 'ok'})()")!="ok")throw new Exception(Ui.UnsupportedElement);return Read(false,j);
    }
    public void Close(){try{if(port!=0&&owner!=null&&!owner.HasExited)using(DevSocket ws=new DevSocket(port,browserPath)){ws.Call("Browser.close",new {});}}catch(Exception){}finally{port=0;lastPage=null;if(owner!=null)owner.Dispose();owner=null;}}
}
