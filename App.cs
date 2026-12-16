using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;
using Fill=System.Windows.Media.Brush;
[assembly:AssemblyTitle("Win7 电脑助手 · WPF")]
[assembly:AssemblyVersion("0.1.0.0")]
class Assistant {
    [STAThread] public static void Main(){
        bool fresh;using(Mutex mutex=new Mutex(true,"Local\\Win7AssistantWpf_User_"+Environment.UserName,out fresh)){
            if(!fresh){MessageBox.Show("助手已在运行，请从任务栏打开。");return;}
            try{Application app=new Application();Assistant a=new Assistant(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Win7AssistantWpf"));app.Run(a.W);}
            catch(Exception e){MessageBox.Show("助手未能正常运行："+e.GetBaseException().Message,"Win7 电脑助手");}
        }
    }
    public Window W;public Store Data;public Tools T;public Config C;public Session Current=new Session();public Job Running;
    bool agent=true,closing=false;TextBox input;StackPanel messages;ScrollViewer feed;TextBlock partial;Button retry;
    public A El<A>(string name) where A:class{return W.FindName(name) as A;}
    Button B(string n){return El<Button>(n);}TextBlock L(string n){return El<TextBlock>(n);}TextBox X(string n){return El<TextBox>(n);}
    void Show(string name,bool yes){El<UIElement>(name).Visibility=yes?Visibility.Visible:Visibility.Collapsed;}
    static Fill ColorOf(string s){return (Fill)new BrushConverter().ConvertFromString(s);}
    public Assistant(string root){
        Data=new Store(root);T=new Tools(root);T.Confirm=Confirm;T.Trace=Trace;
        Assembly asm=Assembly.GetExecutingAssembly();using(Stream s=asm.GetManifestResourceStream("Main.xaml"))W=(Window)XamlReader.Load(s);
        W.Width=Math.Min(W.Width,SystemParameters.WorkArea.Width);W.Height=Math.Min(W.Height,SystemParameters.WorkArea.Height);
        using(Stream s=asm.GetManifestResourceStream("app.ico")){
            IconBitmapDecoder icon=new IconBitmapDecoder(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            W.Icon=icon.Frames[icon.Frames.Count-1];El<Image>("Brand").Source=W.Icon;El<Image>("Hero").Source=W.Icon;
        }
        try{C=Data.Load()??new Config();string f=Data.FileName("plugins.json");if(File.Exists(f))foreach(Addon a in Json.Read<List<Addon>>(File.ReadAllText(f)))T.Addons.Add(Addon.Parse(Json.Write(a)));}
        catch(Exception){if(C==null)C=new Config();Notice("设置或插件列表损坏，请重新检查。聊天记录未改动。");}
        input=X("Input");messages=El<StackPanel>("Messages");feed=El<ScrollViewer>("Feed");
        B("NewChat").Click+=delegate{Open(new Session());};B("Delete").Click+=delegate{if(Ask("删除本机的这段对话？删除后无法恢复。"))Try(delegate{Data.Remove(Current);Open(new Session());});};
        B("Settings").Click+=BSettings;B("ModelBtn").Click+=BSettings;B("Save").Click+=delegate{SaveConfig();};B("Cancel").Click+=delegate{Dismiss();};
        B("Plugins").Click+=BTools;B("QuickTools").Click+=BTools;B("CloseTools").Click+=delegate{SaveTools();};B("Import").Click+=delegate{Import();};B("EndBrowser").Click+=delegate{T.Web.Close();};
        B("ToggleNav").Click+=delegate{ColumnDefinition d=El<ColumnDefinition>("NavCol");d.Width=new GridLength(d.Width.Value==0?232:0);};
        B("Mode").Click+=delegate{agent=!agent;Update();};B("Send").Click+=delegate{Send();};
        B("Draft").Click+=delegate{Prompt("/搜索 ");};B("Summarize").Click+=delegate{Prompt(C.Endpoint==""?"/网页 https://":"请打开并总结这个网页：https://");};
        B("Plan").Click+=delegate{if(!C.Desktop){BTools(null,null);El<CheckBox>("UseDesktop").Focus();}else Prompt(C.Endpoint==""?"/打开 记事本":"打开记事本，帮我写一份今日待办清单。");};
        X("Search").TextChanged+=delegate{History();};input.TextChanged+=delegate{Show("Hint",input.Text.Length==0);};X("Url").TextChanged+=delegate{Show("UrlHint",X("Url").Text.Length==0);};
        El<PasswordBox>("Key").PasswordChanged+=delegate{Show("KeyHint",El<PasswordBox>("Key").Password.Length==0);};
        input.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;if(Running==null)Send();}};
        W.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape){if(El<Grid>("ToolsOverlay").IsVisible)SaveTools();else if(El<Grid>("Overlay").IsVisible)Dismiss();else if(Running!=null)Stop();e.Handled=true;}
            if(e.Key==Key.N&&Keyboard.Modifiers==ModifierKeys.Control&&Running==null&&El<Grid>("Shell").IsEnabled)Open(new Session());};
        W.Closing+=delegate{closing=true;if(Running!=null)Running.Stop();T.Web.Close();};W.Loaded+=delegate{input.Focus();};Update();History();
    }
    void Prompt(string s){agent=true;Update();input.Text=s;input.CaretIndex=s.Length;input.Focus();}
    void Update(){
        T.C=C;L("ModelText").Text=C.Endpoint==""?"选择模型":C.Model;L("State").Text=C.Endpoint==""?"未配置":"已配置";
        L("Intro").Text=C.Endpoint==""?"先设置第三方 API，或直接试试下方的联网搜索。":agent?"描述任务，我会按需使用已开启的插件。":"对话模式只发送消息，不会操作电脑。";
        B("Mode").Content=agent?"智能体  ⇄":"纯对话  ⇄";L("Hint").Text=agent?"输入任务，或用 /搜索、/网页 直接调用插件…":"输入消息…";
        Show("Welcome",Current.Items.Count==0&&Running==null);Show("Delete",Current.Items.Count!=0);
    }
    void BSettings(object sender,RoutedEventArgs e){
        El<Grid>("Shell").IsEnabled=false;Show("Overlay",true);X("Url").Text=C.Endpoint;X("Model").Text=C.Model;El<PasswordBox>("Key").Clear();L("KeyHint").Text=String.IsNullOrEmpty(C.Secret)?"输入密钥（本地接口可留空）":"已加密保存，留空不修改";
        El<CheckBox>("Stream").IsChecked=C.Stream;L("ConfigError").Text="";X("Url").Focus();
    }
    void Dismiss(){Show("Overlay",false);Show("ToolsOverlay",false);El<PasswordBox>("Key").Clear();El<Grid>("Shell").IsEnabled=true;input.Focus();}
    void SaveConfig(){try{Config next=Json.Read<Config>(Json.Write(C));next.Endpoint=Config.Normalize(X("Url").Text);next.Model=X("Model").Text.Trim();next.Stream=El<CheckBox>("Stream").IsChecked==true;
        if(next.Model=="")throw new Exception("请输入实际的模型名称。");string key=El<PasswordBox>("Key").Password.Trim();
        if(key!=""||next.Endpoint!=C.Endpoint)next.SetKey(key);
        if(String.IsNullOrEmpty(next.Secret)&&!new Uri(next.Endpoint).IsLoopback)throw new Exception("请输入该接口的 API Key。");
        Data.Save(next);C=next;Update();Dismiss();Notice("");
    }catch(Exception e){L("ConfigError").Text=e.Message;}}
    void BTools(object sender,RoutedEventArgs e){
        El<Grid>("Shell").IsEnabled=false;Show("ToolsOverlay",true);El<CheckBox>("UseWeb").IsChecked=C.Browser;El<CheckBox>("UseSearch").IsChecked=C.Search;El<CheckBox>("UseDesktop").IsChecked=C.Desktop;Addons();B("CloseTools").Focus();
    }
    void SaveTools(){Try(delegate{Config next=Json.Read<Config>(Json.Write(C));next.Browser=El<CheckBox>("UseWeb").IsChecked==true;next.Search=El<CheckBox>("UseSearch").IsChecked==true;next.Desktop=El<CheckBox>("UseDesktop").IsChecked==true;Data.Save(next);C=next;Update();Dismiss();});}
    void Addons(){StackPanel list=El<StackPanel>("AddonList");list.Children.Clear();foreach(Addon item in T.Addons){Addon a=item;DockPanel row=new DockPanel();Button del=new Button{Content="移除"};DockPanel.SetDock(del,Dock.Right);row.Children.Add(del);
        del.Click+=delegate{Try(delegate{List<Addon> copy=new List<Addon>(T.Addons);copy.Remove(a);Data.Put("plugins.json",Json.Write(copy));T.Addons.Remove(a);Addons();});};
        row.Children.Add(new TextBlock{Text="/"+a.name+"   "+new Uri(a.Build("x")).Host,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=a.url});list.Children.Add(row);}}
    void Import(){OpenFileDialog dlg=new OpenFileDialog{Filter="JSON 插件|*.json"};if(dlg.ShowDialog(W)!=true)return;Try(delegate{
        if(new FileInfo(dlg.FileName).Length>8192)throw new Exception("插件太大。");Addon a=Addon.Parse(File.ReadAllText(dlg.FileName));foreach(Addon other in T.Addons)if(a.name==other.name)throw new Exception("已存在同名插件。");
        if(!Ask("安装指令 /"+a.name+"？使用此指令时，输入的关键词会发往：\n"+a.url))return;
        List<Addon> copy=new List<Addon>(T.Addons);copy.Add(a);Data.Put("plugins.json",Json.Write(copy));T.Addons.Add(a);Addons();});}
    void History(){
        StackPanel panel=El<StackPanel>("History");panel.Children.Clear();string search=X("Search").Text.Trim();Show("SearchHint",search=="");
        foreach(Session item in Data.List()){
            Session s=item;if(s.Title.IndexOf(search,StringComparison.CurrentCultureIgnoreCase)<0)continue;
            Button b=new Button{HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(9,8,9,8),Margin=new Thickness(0,1,0,1),ToolTip=s.Title,Content=new TextBlock{Text=s.Title,FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis}};
            if(Current.Id==s.Id){b.Background=ColorOf("#E4EBFF");b.Foreground=ColorOf("#284ECE");}b.Click+=delegate{Try(delegate{Open(Data.Open(s));});};panel.Children.Add(b);
        }Show("Empty",panel.Children.Count==0);L("Empty").Text=search==""?"还没有对话":"未找到匹配的对话";
    }
    void Open(Session s){Current=s;X("Search").Clear();input.Clear();Notice("");History();Render();Update();input.Focus();}
    void Render(){messages.Children.Clear();retry=null;int start=Math.Max(0,Current.Items.Count-70);if(start>0){Button more=new Button{Content="显示更早的消息"};more.Click+=delegate{messages.Children.Clear();foreach(Msg m in Current.Items)Bubble(m);};messages.Children.Add(more);}for(int i=start;i<Current.Items.Count;i++)Bubble(Current.Items[i]);feed.ScrollToEnd();}
    void Bubble(Msg m){
        if(m.role=="trace"){messages.Children.Add(new TextBlock{Text="›  "+m.content,TextWrapping=TextWrapping.Wrap,Foreground=ColorOf("#617394"),FontSize=13,Margin=new Thickness(4,4,0,3)});return;}
        bool user=m.role=="user"||m.role=="command";
        if(!user)messages.Children.Add(new TextBlock{Text=m.role=="local"?"插件结果 · 本地显示":"电脑助手",FontWeight=FontWeights.Bold,Foreground=ColorOf("#3458D9"),Margin=new Thickness(3,12,0,7)});
        TextBox text=new TextBox{Text=m.content,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,FontSize=15,BorderThickness=new Thickness(0),Background=Brushes.Transparent,Padding=new Thickness(0),IsUndoEnabled=false};
        Border wrap=new Border{Child=text,CornerRadius=new CornerRadius(12),Padding=user?new Thickness(13,9,13,9):new Thickness(1,0,0,0),Background=user?ColorOf("#EDF2FF"):Brushes.Transparent,Margin=new Thickness(user?60:0,5,0,4),HorizontalAlignment=user?HorizontalAlignment.Right:HorizontalAlignment.Stretch};messages.Children.Add(wrap);
        StackPanel bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=user?HorizontalAlignment.Right:HorizontalAlignment.Left,Margin=new Thickness(0,0,0,6)};
        Button copy=Small("复制");copy.Click+=delegate{Try(delegate{Clipboard.SetText(m.content);copy.Content="已复制";});};bar.Children.Add(copy);
        if(user){Button edit=Small("重新编辑");edit.Click+=delegate{input.Text=m.content;input.CaretIndex=input.Text.Length;input.Focus();};bar.Children.Add(edit);}
        else if(m.role=="assistant"&&Current.Items.Count>0&&m==Current.Items[Current.Items.Count-1]){retry=Small("重新生成");retry.Click+=delegate{Retry();};bar.Children.Add(retry);}
        messages.Children.Add(bar);
    }
    Button Small(string label){return new Button{Content=label,FontSize=12,Foreground=ColorOf("#72809A"),Padding=new Thickness(6,3,6,3)};}
    void Retry(){if(Running!=null)return;int k=Current.Items.FindLastIndex(delegate(Msg m){return m.role=="user";});if(k<0)return;
        if(!Ask("重新发送这条消息？智能体可能重复之前的操作。"))return;
        input.Text=Current.Items[k].content;Send();}
    void Notice(string msg){L("Notice").Text=Json.Cut(msg,190);Show("Notice",msg!="");}
    void Try(Action a){try{a();}catch(Exception e){MessageBox.Show(W,Json.Cut(e.Message,400),"电脑助手",MessageBoxButton.OK,MessageBoxImage.Warning);}}
    bool Ask(string msg){return MessageBox.Show(W,msg,"确认操作 · 电脑助手",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
    bool Confirm(string msg){if(closing||msg.Length>1200)return false;return (bool)W.Dispatcher.Invoke(DispatcherPriority.Normal,new Func<bool>(delegate{return !closing&&Running!=null&&!Running.Stopped&&Ask(msg);}));}
    void Post(Action a){if(!closing)W.Dispatcher.BeginInvoke(DispatcherPriority.Normal,a);}
    void Trace(string s){Post(delegate{if(Running==null||Running.Stopped)return;Msg m=new Msg("trace",s);Current.Items.Add(m);messages.Children.Remove(partial);Bubble(m);messages.Children.Add(partial);feed.ScrollToEnd();});}
    void Busy(bool active){foreach(string id in new string[]{"History","Delete","Settings","Plugins","ModelBtn","Mode","QuickTools","NewChat"})El<UIElement>(id).IsEnabled=!active;
        if(retry!=null)retry.IsEnabled=!active;Show("Arrow",!active);L("SendText").Text=active?"停止":"发送";L("Status").Text=active?"执行中 · Esc 停止":"Enter 发送    ·    Shift + Enter 换行";Update();}
    void Stop(){if(Running!=null){Running.Stop();L("Status").Text="正在停止，不再执行新步骤…";}}
    public void Send(){
        if(Running!=null){Stop();return;}string raw=input.Text.Trim();if(raw=="")return;bool direct=raw.StartsWith("/");
        if(!direct&&C.Endpoint==""){BSettings(null,null);return;}
        Job j=new Job();Running=j;Notice("");input.Clear();if(Current.Items.Count==0)Current.Title=Json.Cut(raw.Replace('\n',' ').Replace('\r',' '),42);
        Msg user=new Msg(direct?"command":"user",raw);Current.Items.Add(user);Render();Busy(true);
        partial=new TextBlock{Text=direct?"正在调用插件…":"正在思考…",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,10,0,12),FontSize=15,Foreground=ColorOf("#4D6084")};messages.Children.Add(partial);feed.ScrollToEnd();
        List<Msg> ctx=Current.Context();bool useAgent=agent&&(C.Search||C.Browser||C.Desktop);
        ThreadPool.QueueUserWorkItem(delegate(object ignored){string answer=null,error=null;
            try{if(direct)answer=T.Direct(raw,j);else if(useAgent)answer=T.Agent(ctx,j);else answer=j.Ask(C,ctx,C.Stream,delegate(string s){Post(delegate{if(Running==j&&!j.Stopped){partial.Text=s;feed.ScrollToEnd();}});});}
            catch(OperationCanceledException){error="已停止或取消本次操作。";}catch(Exception e){error=e.Message;}
            Post(delegate{if(Running!=j)return;Running=null;
                if(j.Stopped)error="已停止，不再执行后续步骤。";
                if(error==null)Current.Items.Add(new Msg(direct?"local":"assistant",answer));else {Notice(error);if(input.Text=="")input.Text=raw;Current.Items.Add(new Msg("trace","本次任务未完成"));}
                try{Data.Save(Current);History();}catch(Exception e){Notice("未能保存历史记录："+e.Message);}Render();Busy(false);input.Focus();});
        });
    }
}
