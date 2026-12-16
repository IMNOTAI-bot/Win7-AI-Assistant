using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using Map=System.Collections.Generic.Dictionary<string,object>;

class Addon {
    public string name {get;set;} public string url {get;set;}
    public static Addon Parse(string raw){return Parse(raw,false);}
    public static Addon Parse(string raw,bool installed){
        if(raw.Length>4096)throw new Exception(Ui.PluginSize);
        Addon a=Json.Read<Addon>(raw);
        if(a==null||a.name==null||!Regex.IsMatch(a.name,@"^[\w-]{1,20}$")||(!installed&&Tools.Builtin(a.name)!=null)||a.url==null||!a.url.StartsWith("https://")||a.url.IndexOf("{query}")<0||a.url.IndexOf('/',8)<0||a.url.IndexOf("{query}")<a.url.IndexOf('/',8))throw new Exception(Ui.PluginFormat);
        Browser.Public(a.Build("test"),false);return a;
    }
    public string Build(string q){return url.Replace("{query}",Uri.EscapeDataString(q));}
}
class DesktopTools {
    delegate bool WindowCallback(IntPtr hwnd,IntPtr data);
    [DllImport("user32.dll")]static extern bool EnumWindows(WindowCallback cb,IntPtr data);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr hwnd,StringBuilder buf,int size);
    [DllImport("user32.dll")]static extern int GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,IntPtr param,string text,uint flags,uint timeout,out IntPtr result);
    readonly List<IntPtr> windows=new List<IntPtr>();readonly List<AutomationElement> controls=new List<AutomationElement>();
    readonly Dictionary<int,Process> launched=new Dictionary<int,Process>();
    static string Describe(AutomationElement e){return e.Current.ControlType.ProgrammaticName.Replace("ControlType.","")+" "+Json.Cut(e.Current.Name??"",100);}
    public string Windows(){
        windows.Clear();controls.Clear();StringBuilder b=new StringBuilder();int self=Process.GetCurrentProcess().Id;
        EnumWindows(delegate(IntPtr h,IntPtr data){int pid;GetWindowThreadProcessId(h,out pid);
            if(pid==self||!IsWindowVisible(h))return true;StringBuilder title=new StringBuilder(161);if(GetWindowText(h,title,title.Capacity)==0)return true;
            b.AppendLine(windows.Count+": "+title);windows.Add(h);return windows.Count<50;
        },IntPtr.Zero);return b.Length==0?Ui.NoWindows:b.ToString();
    }
    static AutomationElement Get(List<AutomationElement> list,int id){if(id<0||id>=list.Count)throw new Exception(Ui.InvalidId);return list[id];}
    public string Inspect(int n,Func<string,bool> confirm,Job job){
        if(n<0||n>=windows.Count||!IsWindowVisible(windows[n]))throw new Exception(Ui.Gone);
        AutomationElement win=AutomationElement.FromHandle(windows[n]);int pid=win.Current.ProcessId;Process p;
        if(pid==Process.GetCurrentProcess().Id)throw new Exception(Ui.Self);
        if((!launched.TryGetValue(pid,out p)||p.HasExited)&&!confirm(Ui.Inspect+Describe(win)))throw new OperationCanceledException();
        job.Check();controls.Clear();StringBuilder b=new StringBuilder();
        Condition types=new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text));
        foreach(AutomationElement e in win.FindAll(TreeScope.Descendants,types)){
            if(e.Current.IsPassword||e.Current.IsOffscreen||!e.Current.IsEnabled||e.Current.ProcessId!=pid)continue;
            b.AppendLine(controls.Count+": "+Describe(e));controls.Add(e);if(controls.Count>=80)break;
        }return Describe(win)+"\n"+b;
    }
    public string Act(int id,string text,Func<string,bool> confirm,Job job){
        AutomationElement e=Get(controls,id);if(e.Current.IsPassword||!e.Current.IsEnabled||e.Current.IsOffscreen)throw new Exception(Ui.Control);
        string proc=Process.GetProcessById(e.Current.ProcessId).ProcessName;object pattern;
        if(text==null){
            if(e.Current.ControlType!=ControlType.Button||!e.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))throw new Exception(Ui.NotClickable);
            if(!confirm(Ui.Click+proc+" · "+Describe(e)))throw new OperationCanceledException();job.Check();((InvokePattern)pattern).Invoke();return Ui.Invoked;
        }
        if(!String.Equals(proc,"notepad",StringComparison.OrdinalIgnoreCase))throw new Exception(Ui.NotepadOnly);
        bool viaPattern=e.TryGetCurrentPattern(ValuePattern.Pattern,out pattern);
        if(viaPattern?((ValuePattern)pattern).Current.IsReadOnly:e.Current.ClassName!="Edit")throw new Exception(Ui.ReadOnly);
        if(!confirm(Ui.Replace+Describe(e)+"\n"+text))throw new OperationCanceledException();job.Check();
        if(viaPattern)((ValuePattern)pattern).SetValue(text);
        else {
            // Classic Notepad's multiline Edit often exposes TextPattern but not ValuePattern.
            IntPtr h=new IntPtr(e.Current.NativeWindowHandle),result;int pid;GetWindowThreadProcessId(h,out pid);
            if(pid!=e.Current.ProcessId||h==IntPtr.Zero||SendMessageTimeout(h,0x000C,IntPtr.Zero,text,2,2500,out result)==IntPtr.Zero||result==IntPtr.Zero)throw new Exception(Ui.Rejected);
        }return Ui.Written;
    }
    public string Launch(string name,Job j){
        if(name!="notepad"&&name!="calc")throw new Exception(Ui.LaunchOnly);
        j.Check();Process p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,name+".exe")){UseShellExecute=false});launched[p.Id]=p;
        try{p.WaitForInputIdle(3500);}catch(InvalidOperationException){}return Ui.LaunchRequest+name+Ui.CheckWindows;
    }
}
class Tools {
    public Config C; public Browser Web;public Func<string,bool> Confirm;public Action<string> Trace;
    public readonly List<Addon> Addons=new List<Addon>();readonly DesktopTools pc=new DesktopTools();
    public Tools(string root){Web=new Browser(Path.Combine(root,"Browser"),false);}
    public static string SearchUrl(string text){return "https://www.bing.com/search?q="+Uri.EscapeDataString(text)+(Ui.English?"&setlang=en&mkt=en-US":"");}
    public static string Builtin(string name){
        switch(name.ToLowerInvariant()){
            case "窗口":case "windows":return "windows";
            case "打开":case "open":return "open";
            case "搜索":case "search":return "search";
            case "网页":case "web":return "web";
            default:return null;
        }
    }
    public string Direct(string raw,Job j){
        string[] parts=raw.Substring(1).Split(new char[]{' ','\n','\t'},2,StringSplitOptions.RemoveEmptyEntries);string q=parts.Length==2?parts[1].Trim():"";
        if(parts.Length>0){string cmd=Builtin(parts[0]);if(cmd=="windows"&&C.Desktop)return pc.Windows();
            if(q==""||q.Length>1500)throw new Exception(Ui.Arguments);
            if(cmd=="open"&&C.Desktop){string app=q.ToLowerInvariant();return pc.Launch(app=="记事本"?"notepad":app=="计算器"||app=="calculator"?"calc":app,j);}
            if(cmd=="search"&&C.Search)return Web.Navigate(SearchUrl(q),true,j);
            if(cmd=="web"&&C.Browser)return Web.Navigate(q,false,j);
            if(cmd==null)foreach(Addon a in Addons)if(parts[0]==a.name && C.Browser)return Web.Navigate(a.Build(q),false,j);
        }throw new Exception(Ui.Unknown);
    }
    string Prompt(){
        string s=Ui.SystemPrompt;
        if(C.Search)s+=Ui.SearchSpec;
        if(C.Browser)s+=Ui.WebSpec;
        if(C.Desktop)s+=Ui.DesktopSpec;
        return s+Ui.Rules;
    }
    public string Run(Map m,Job j){
        string name=Json.Get(m,"tool"),text=Json.Get(m,"text");int i;if(!Int32.TryParse(Json.Get(m,"id"),out i))i=-1;
        if(text.Length>2400)throw new Exception(Ui.InstructionLength);j.Check();
        if(C.Search&&name=="search"&&text.Trim()!=""){Trace(Ui.SearchTrace+Json.Cut(text,75));return Web.Navigate(SearchUrl(text),true,j);}
        if(C.Browser){
            if(name=="open"){string u=Browser.Public(text,false).AbsoluteUri;Trace(Ui.OpenTrace+Json.Cut(u,100));if(!Confirm(Ui.OpenConfirm+u))throw new OperationCanceledException();return Web.Navigate(u,false,j);}
            if(name=="read"){Trace(Ui.ReadTrace);if(!Confirm(Ui.ReadConfirm))throw new OperationCanceledException();return Web.Read(false,j);}
            if(name=="click"||name=="fill"){Trace(name=="click"?Ui.ClickTrace:Ui.FillTrace);return Web.Act(i,name=="click"?null:text,Confirm,j);}
        }
        if(C.Desktop){
            if(name=="launch"){Trace(Ui.LaunchTrace+text);return pc.Launch(text,j);}
            if(name=="windows"){Trace(Ui.WindowsTrace);if(!Confirm(Ui.WindowsConfirm))throw new OperationCanceledException();return pc.Windows();}
            if(name=="inspect"){Trace(Ui.InspectTrace);return pc.Inspect(i,Confirm,j);}
            if(name=="press"||name=="write"){Trace(name=="press"?Ui.PressTrace:Ui.WriteTrace);return pc.Act(i,name=="press"?null:text,Confirm,j);}
        }throw new Exception(Ui.Unavailable+Json.Cut(name,32)+Ui.CheckTools);
    }
    public string Agent(List<Msg> context,Job j){
        context.Insert(0,new Msg("system",Prompt()));
        for(int step=0;step<=8;step++){
            j.Check();string answer=j.Ask(C,context,false,null).Trim();j.Check();string line=answer;
            if(line.StartsWith("```"))line=Regex.Replace(line,"^```(?:json)?\\s*|\\s*```$","").Trim();
            if(!line.StartsWith("{"))return answer;Map m;try{m=Json.Read<Map>(line);}catch(Exception){return answer;}
            if(!m.ContainsKey("tool"))return answer;
            if(step==8)throw new Exception(Ui.StepLimit);
            string result=Run(m,j);j.Check();context.Add(new Msg("assistant",answer));context.Add(new Msg("user",Ui.Result+Json.Cut(result,6500)));
        }throw new Exception(Ui.Finished);
    }
}
