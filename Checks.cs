using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.IO;
using System.Threading;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;
class Checks {
    static string root;static Assistant a;
    static void Ok(bool b,string name){if(!b)throw new Exception("FAIL: "+name);Console.WriteLine("PASS "+name);}
    static void CheckEnglish(DependencyObject node){
        TextBlock label=node as TextBlock;TextBox field=node as TextBox;FrameworkElement element=node as FrameworkElement;
        string value=(label!=null?label.Text:field!=null?field.Text:"")+(element==null?null:element.ToolTip as string);
        if(System.Text.RegularExpressions.Regex.IsMatch(value,@"[\u3400-\u9fff]"))throw new Exception("Untranslated: "+value);
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)CheckEnglish(VisualTreeHelper.GetChild(node,i));
    }
    static void Shot(string name){FrameworkElement e=(FrameworkElement)a.W.Content;Size s=new Size(1160,723);e.Measure(s);e.Arrange(new Rect(s));e.UpdateLayout();if(Ui.English)CheckEnglish(e);RenderTargetBitmap b=new RenderTargetBitmap(1160,723,96,96,PixelFormats.Pbgra32);b.Render(e);PngBitmapEncoder png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));using(Stream f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+Ui.Suffix+".png")))png.Save(f);}
    static void Click(string n){a.El<Button>(n).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    static void Wait(){DateTime limit=DateTime.UtcNow.AddSeconds(12);while(a.Running!=null&&DateTime.UtcNow<limit){DispatcherFrame frame=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{frame.Continue=false;}));Dispatcher.PushFrame(frame);Thread.Sleep(5);}Ok(a.Running==null,"request completed");}
    static string Reply(string s){return Json.Write(new {choices=new[]{new {message=new {content=s}}}});}
    static TcpListener server;static volatile int calls;static string[] requests=new string[6];
    static void Serve(object ignored){try{while(calls<4){using(TcpClient socket=server.AcceptTcpClient())using(NetworkStream net=socket.GetStream()){
        string h="";while(!h.EndsWith("\r\n\r\n")){int k=net.ReadByte();if(k<0)return;h+=(char)k;}
        int n=Int32.Parse(System.Text.RegularExpressions.Regex.Match(h,@"(?i)Content-Length: (\d+)").Groups[1].Value);byte[] d=new byte[n];int p=0;while(p<n){int read=net.Read(d,p,n-p);if(read<=0)return;p+=read;}
        int index=calls++;requests[index]=h+Encoding.UTF8.GetString(d);if(index==3){Thread.Sleep(1800);return;}
        string text=index==0?"data: {\"choices\":[{\"delta\":{\"content\":\"Hello\"}}]}\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"!\"}}]}\n\ndata: [DONE]\n\n":index==1?Reply("{\"tool\":\"windows\"}"):Reply("Window list received.");
        byte[] body=Encoding.UTF8.GetBytes(text);byte[] hdr=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: "+(index==0?"text/event-stream":"application/json")+"\r\nConnection: close\r\nContent-Length: "+body.Length+"\r\n\r\n");net.Write(hdr,0,hdr.Length);net.Write(body,0,body.Length);
    }}}catch(Exception e){Console.WriteLine(e.Message);}}
    static void Chat(){
        server=new TcpListener(IPAddress.Loopback,0);server.Start();ThreadPool.QueueUserWorkItem(Serve);
        Click("Settings");a.El<TextBox>("Url").Text="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port+"/v1";a.El<PasswordBox>("Key").Password="test_only_FAKE";Click("Save");
        Ok(!File.ReadAllText(a.Data.FileName("settings.json")).Contains("test_only_FAKE")&&a.Data.Load().Key()=="test_only_FAKE","DPAPI and API config");
        Click("Settings");a.El<TextBox>("Url").Text="https://example.com/v1";Click("Save");Ok(a.El<TextBlock>("ConfigError").Text.Contains("API Key")&&a.C.Endpoint.StartsWith("http://127.0.0.1:"),"prevent credential reuse across endpoints");Click("Cancel");
        Click("Mode");a.El<TextBox>("Input").Text="Hello";a.Send();Wait();
        Console.WriteLine(a.El<TextBlock>("Notice").Text);
        Ok(a.Current.Items[1].content=="Hello!"&&requests[0].Contains("Bearer test_only_FAKE")&&requests[0].Contains("POST /v1/chat/completions "),"SSE and bearer");
        a.T.Confirm=delegate(string msg){return msg==Ui.WindowsConfirm;};Click("Plugins");a.El<CheckBox>("UseDesktop").IsChecked=true;Click("CloseTools");Click("Mode");a.El<TextBox>("Input").Text="List windows";a.Send();Wait();Console.WriteLine(a.El<TextBlock>("Notice").Text);
        Ok(calls==3&&requests[2].Contains(Ui.English?"Untrusted tool output":"工具返回")&&a.Current.Items[4].content=="Window list received.","agent loop and UI automation via mock endpoint");
        if(Ui.English)Ok(requests[0].Contains("Reply in English")&&requests[1].Contains("Answer in English"),"English chat and agent instructions");
        Ok(a.Data.Open(a.Data.List()[0]).Items.Count==5&&a.Current.Context().Count==4,"history persistence and trace separation");Shot("chat");
        a.El<TextBox>("Input").Text=Ui.Stop;a.Send();for(int n=0;n<50&&calls!=4;n++)Thread.Sleep(20);a.Send();Wait();Ok(calls==4&&a.El<TextBlock>("Notice").Text==Ui.Stopped,"cancel active HTTP");server.Stop();
        bool denied=false;try{a.T.Run(new Map{{"tool","eval"}},new Job());}catch(Exception){denied=true;}Ok(denied,"no arbitrary eval");
        denied=false;try{a.T.Direct("/打开 other.exe",new Job());}catch(Exception){denied=true;}Ok(denied,"no arbitrary executable launch");
        Ok(a.T.Direct("/窗口",new Job()).Length>0&&a.T.Direct("/WINDOWS",new Job()).Length>0,"direct commands in both languages");
        denied=false;try{a.T.Direct("/open other.exe",new Job());}catch(Exception e){denied=e.Message==Ui.LaunchOnly;}Ok(denied,"English launch allowlist");
        denied=false;try{a.T.Direct("/web http://127.0.0.1/",new Job());}catch(Exception e){denied=e.Message==Ui.PublicUrl;}Ok(denied,"English web command and local URL block");
        a.C.Desktop=false;denied=false;try{a.T.Run(new Map{{"tool","windows"}},new Job());}catch(Exception){denied=true;}Ok(denied,"desktop off");
    }
    static void DesktopFixture(){
        string token="WpfFixture"+Guid.NewGuid().ToString("N");
        using(System.Diagnostics.Process p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"fixture "+token){UseShellExecute=false,CreateNoWindow=true})){
            DesktopTools desk=new DesktopTools();Job job=new Job();string win="";
            for(int k=0;k<25;k++){foreach(string line in desk.Windows().Split('\n'))if(line.Contains(token))win=line;if(win!="")break;Thread.Sleep(80);}
            if(win==""){p.Refresh();Console.WriteLine("test proc status="+(p.HasExited?"exit "+p.ExitCode:"running, hwnd="+p.MainWindowHandle+", title match="+(p.MainWindowTitle==token))+"; count="+desk.Windows().Split('\n').Length);}
            Ok(win!="","find test window");int id=int.Parse(win.Split(':')[0]);Func<string,bool> yes=delegate(string x){return true;};
            int action=-1;for(int n=0;n<20;n++){foreach(string line in desk.Inspect(id,yes,job).Split('\n'))if(line.Contains(": Button FixtureAction"))action=int.Parse(line.Split(':')[0]);if(action>=0)break;Thread.Sleep(100);}Ok(action>=0,"inspect fixture controls");
            bool denied=false;try{desk.Act(action,null,delegate(string x){return false;},job);}catch(OperationCanceledException){denied=true;}Ok(denied,"desktop click denied");
            desk.Act(action,null,yes,job);Ok(p.WaitForExit(4000)&&p.ExitCode==0,"desktop InvokePattern");
        }
    }
    static int Fixture(string title){Application app=new Application();Button btn=new Button{Content="FixtureAction"};Window win=new Window{Content=btn,Title=title,ShowActivated=false,Width=180,Height=72};btn.Click+=delegate{app.Shutdown(0);};DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(12)};timer.Tick+=delegate{app.Shutdown(2);};timer.Start();return app.Run(win);}
    static void Web(bool live){Browser b=new Browser(Path.Combine(root,"Browser"),true);Job j=new Job();try{
        b.Start(j);MethodInfo eval=typeof(Browser).GetMethod("Eval",BindingFlags.Instance|BindingFlags.NonPublic);
        eval.Invoke(b,new object[]{"document.body.innerHTML=`<h1>Fixture</h1><input id='q'><button onclick=\"document.querySelector('h1').textContent=document.querySelector('input').value\">Check</button><input type='password' placeholder='SECRET'>`;true"});
        string content=b.Read(false,j);Ok(content.Contains("Fixture")&&!content.Contains("SECRET"),"DOM, no password fields");
        Func<string,bool> yes=delegate(string x){return true;};bool denied=false;try{b.Act(1,null,delegate(string x){return false;},j);}catch(OperationCanceledException){denied=true;}Ok(denied,"click denial");
        b.Act(0,"hello中文",yes,j);Ok(b.Act(1,null,yes,j).Contains("hello中文"),"DOM fill and click");
        if(live){Tools t=new Tools(root){C=new Config(),Web=b};string search=t.Direct("/search Microsoft WPF overview",j);Console.WriteLine(Json.Cut(search,380));Ok(search.Split(new string[]{"https://"},StringSplitOptions.None).Length>3&&search.Length>300&&search.ToLower().Contains("microsoft"),"live search content");}
    }finally{b.Close();}}
    [STAThread] public static int Main(string[] args){try{
        if(args.Length==2&&args[0]=="fixture")return Fixture(args[1]);
        root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        if(args.Length>0&&args[0]=="web"){Web(args.Length>1);return 0;}
        Ok(IntPtr.Size==4 && Environment.Version.Major==2,"x86 + CLR 2");
        Application app=new Application();a=new Assistant(root);Shot("welcome");Click("QuickTools");Shot("plugins");Click("CloseTools");Click("Settings");Shot("settings");Click("Cancel");
        Assembly product=Assembly.LoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Win7Assistant"+Ui.Suffix+".exe"));Type client=product.GetType("Assistant");object instance=Activator.CreateInstance(client,new object[]{Path.Combine(root,"standalone")});Window actual=(Window)client.GetField("W").GetValue(instance);Ok(actual.Title==Ui.Title&&actual.FindName("Send")!=null&&actual.Icon!=null&&actual.FindName("Plugins")!=null,"release EXE loads independent window, icon and tools");actual.Close();
        Click("Draft");Ok(a.El<TextBox>("Input").Text==(Ui.English?"/search ":"/搜索 "),"search shortcut");Click("Summarize");Ok(a.El<TextBox>("Input").Text==Ui.WebStarter,"web shortcut");
        string reserved="{\"name\":\"Search\",\"url\":\"https://example.com/?q={query}\"}";bool conflict=false;try{Addon.Parse(reserved);}catch(Exception){conflict=true;}Ok(conflict&&Addon.Parse(reserved,true).name=="Search","reserve commands and preserve installed data");
        Ok(Config.Normalize("https://example.com/v1/")=="https://example.com/v1/chat/completions","base URL");
        bool denied=false;try{Browser.Public("http://127.0.0.1/",true);}catch(Exception){denied=true;}Ok(denied,"local URL blocked");
        Addon a1=Addon.Parse("{\"name\":\"文档\",\"url\":\"https://example.com/?q={query}\"}");Ok(a1.Build("a&b").EndsWith("a%26b"),"plugin validation and escaping");
        Chat();DesktopFixture();ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;Ok((int)ServicePointManager.SecurityProtocol==3072,"TLS 1.2 selectable on test OS");app.Shutdown();return 0;
    }catch(Exception e){Console.WriteLine(e);return 1;}}
}
