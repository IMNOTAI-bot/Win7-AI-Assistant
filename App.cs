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
[assembly:AssemblyTitle(Ui.Product)]
[assembly:AssemblyVersion("0.2.0.0")]
class Assistant {
    [STAThread] public static void Main(){
        Ui.SetLanguage();
        bool fresh;using(Mutex mutex=new Mutex(true,"Local\\Win7AssistantWpf_User_"+Environment.UserName,out fresh)){
            if(!fresh){MessageBox.Show(Ui.Running);return;}
            try{Application app=new Application();Assistant a=new Assistant(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Win7AssistantWpf"));app.Run(a.W);}
            catch(Exception e){MessageBox.Show(Ui.Failed+e.GetBaseException().Message,Ui.Title);}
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
        try{C=Data.Load()??new Config();string f=Data.FileName("plugins.json");if(File.Exists(f))foreach(Addon a in Json.Read<List<Addon>>(File.ReadAllText(f)))T.Addons.Add(Addon.Parse(Json.Write(a),true));}
        catch(Exception){if(C==null)C=new Config();Notice(Ui.Damaged);}
        input=X("Input");messages=El<StackPanel>("Messages");feed=El<ScrollViewer>("Feed");
        B("NewChat").Click+=delegate{Open(new Session());};B("Delete").Click+=delegate{if(Ask(Ui.Delete))Try(delegate{Data.Remove(Current);Open(new Session());});};
        B("Settings").Click+=BSettings;B("ModelBtn").Click+=BSettings;B("Save").Click+=delegate{SaveConfig();};B("Cancel").Click+=delegate{Dismiss();};
        B("Plugins").Click+=BTools;B("QuickTools").Click+=BTools;B("CloseTools").Click+=delegate{SaveTools();};B("Import").Click+=delegate{Import();};B("EndBrowser").Click+=delegate{T.Web.Close();};
        B("ToggleNav").Click+=delegate{ColumnDefinition d=El<ColumnDefinition>("NavCol");d.Width=new GridLength(d.Width.Value==0?232:0);};
        B("Mode").Click+=delegate{agent=!agent;Update();};B("Send").Click+=delegate{Send();};
        B("Draft").Click+=delegate{Prompt(Ui.SearchStarter);};B("Summarize").Click+=delegate{Prompt(C.Endpoint==""?Ui.WebStarter:Ui.Summarize);};
        B("Plan").Click+=delegate{if(!C.Desktop){BTools(null,null);El<CheckBox>("UseDesktop").Focus();}else Prompt(C.Endpoint==""?Ui.OpenStarter:Ui.Plan);};
        X("Search").TextChanged+=delegate{History();};input.TextChanged+=delegate{Show("Hint",input.Text.Length==0);};X("Url").TextChanged+=delegate{Show("UrlHint",X("Url").Text.Length==0);};
        El<PasswordBox>("Key").PasswordChanged+=delegate{Show("KeyHint",El<PasswordBox>("Key").Password.Length==0);};
        input.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;if(Running==null)Send();}};
        W.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape){if(El<Grid>("ToolsOverlay").IsVisible)SaveTools();else if(El<Grid>("Overlay").IsVisible)Dismiss();else if(Running!=null)Stop();e.Handled=true;}
            if(e.Key==Key.N&&Keyboard.Modifiers==ModifierKeys.Control&&Running==null&&El<Grid>("Shell").IsEnabled)Open(new Session());};
        W.Closing+=delegate{closing=true;if(Running!=null)Running.Stop();T.Web.Close();};W.Loaded+=delegate{input.Focus();};Update();History();
    }
    void Prompt(string s){agent=true;Update();input.Text=s;input.CaretIndex=s.Length;input.Focus();}
    void Update(){
        T.C=C;L("ModelText").Text=C.Endpoint==""?Ui.Choose:C.Model;L("State").Text=C.Endpoint==""?Ui.Unset:Ui.Ready;
        L("Intro").Text=C.Endpoint==""?Ui.Welcome:agent?Ui.AgentIntro:Ui.ChatIntro;
        B("Mode").Content=agent?Ui.Agent:Ui.Chat;L("Hint").Text=agent?Ui.TaskHint:Ui.MessageHint;
        Show("Welcome",Current.Items.Count==0&&Running==null);Show("Delete",Current.Items.Count!=0);
    }
    void BSettings(object sender,RoutedEventArgs e){
        El<Grid>("Shell").IsEnabled=false;Show("Overlay",true);X("Url").Text=C.Endpoint;X("Model").Text=C.Model;El<PasswordBox>("Key").Clear();L("KeyHint").Text=String.IsNullOrEmpty(C.Secret)?Ui.EnterKey:Ui.SavedKey;
        El<CheckBox>("Stream").IsChecked=C.Stream;L("ConfigError").Text="";X("Url").Focus();
    }
    void Dismiss(){Show("Overlay",false);Show("ToolsOverlay",false);El<PasswordBox>("Key").Clear();El<Grid>("Shell").IsEnabled=true;input.Focus();}
    void SaveConfig(){try{Config next=Json.Read<Config>(Json.Write(C));next.Endpoint=Config.Normalize(X("Url").Text);next.Model=X("Model").Text.Trim();next.Stream=El<CheckBox>("Stream").IsChecked==true;
        if(next.Model=="")throw new Exception(Ui.NeedModel);string key=El<PasswordBox>("Key").Password.Trim();
        if(key!=""||next.Endpoint!=C.Endpoint)next.SetKey(key);
        if(String.IsNullOrEmpty(next.Secret)&&!new Uri(next.Endpoint).IsLoopback)throw new Exception(Ui.NeedKey);
        Data.Save(next);C=next;Update();Dismiss();Notice("");
    }catch(Exception e){L("ConfigError").Text=e.Message;}}
    void BTools(object sender,RoutedEventArgs e){
        El<Grid>("Shell").IsEnabled=false;Show("ToolsOverlay",true);El<CheckBox>("UseWeb").IsChecked=C.Browser;El<CheckBox>("UseSearch").IsChecked=C.Search;El<CheckBox>("UseDesktop").IsChecked=C.Desktop;Addons();B("CloseTools").Focus();
    }
    void SaveTools(){Try(delegate{Config next=Json.Read<Config>(Json.Write(C));next.Browser=El<CheckBox>("UseWeb").IsChecked==true;next.Search=El<CheckBox>("UseSearch").IsChecked==true;next.Desktop=El<CheckBox>("UseDesktop").IsChecked==true;Data.Save(next);C=next;Update();Dismiss();});}
    void Addons(){StackPanel list=El<StackPanel>("AddonList");list.Children.Clear();foreach(Addon item in T.Addons){Addon a=item;DockPanel row=new DockPanel();Button del=new Button{Content=Ui.Remove};DockPanel.SetDock(del,Dock.Right);row.Children.Add(del);
        del.Click+=delegate{Try(delegate{List<Addon> copy=new List<Addon>(T.Addons);copy.Remove(a);Data.Put("plugins.json",Json.Write(copy));T.Addons.Remove(a);Addons();});};
        row.Children.Add(new TextBlock{Text="/"+a.name+"   "+(Tools.Builtin(a.name)==null?new Uri(a.Build("x")).Host:Ui.Reserved),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=a.url});list.Children.Add(row);}}
    void Import(){OpenFileDialog dlg=new OpenFileDialog{Filter=Ui.Filter};if(dlg.ShowDialog(W)!=true)return;Try(delegate{
        if(new FileInfo(dlg.FileName).Length>8192)throw new Exception(Ui.TooBig);Addon a=Addon.Parse(File.ReadAllText(dlg.FileName));foreach(Addon other in T.Addons)if(a.name==other.name)throw new Exception(Ui.Duplicate);
        if(!Ask(Ui.Install+a.name+Ui.Destination+a.url))return;
        List<Addon> copy=new List<Addon>(T.Addons);copy.Add(a);Data.Put("plugins.json",Json.Write(copy));T.Addons.Add(a);Addons();});}
    void History(){
        StackPanel panel=El<StackPanel>("History");panel.Children.Clear();string search=X("Search").Text.Trim();Show("SearchHint",search=="");
        foreach(Session item in Data.List()){
            Session s=item;if(s.Title.IndexOf(search,StringComparison.CurrentCultureIgnoreCase)<0)continue;
            Button b=new Button{HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(9,8,9,8),Margin=new Thickness(0,1,0,1),ToolTip=s.Title,Content=new TextBlock{Text=s.Title,FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis}};
            if(Current.Id==s.Id){b.Background=ColorOf("#E4EBFF");b.Foreground=ColorOf("#284ECE");}b.Click+=delegate{Try(delegate{Open(Data.Open(s));});};panel.Children.Add(b);
        }Show("Empty",panel.Children.Count==0);L("Empty").Text=search==""?Ui.Empty:Ui.NoMatches;
    }
    void Open(Session s){Current=s;X("Search").Clear();input.Clear();Notice("");History();Render();Update();input.Focus();}
    void Render(){messages.Children.Clear();retry=null;int start=Math.Max(0,Current.Items.Count-70);if(start>0){Button more=new Button{Content=Ui.Earlier};more.Click+=delegate{messages.Children.Clear();foreach(Msg m in Current.Items)Bubble(m);};messages.Children.Add(more);}for(int i=start;i<Current.Items.Count;i++)Bubble(Current.Items[i]);feed.ScrollToEnd();}
    void Bubble(Msg m){
        if(m.role=="trace"){messages.Children.Add(new TextBlock{Text="›  "+m.content,TextWrapping=TextWrapping.Wrap,Foreground=ColorOf("#617394"),FontSize=13,Margin=new Thickness(4,4,0,3)});return;}
        bool user=m.role=="user"||m.role=="command";
        if(!user)messages.Children.Add(new TextBlock{Text=m.role=="local"?Ui.Local:Ui.Brand,FontWeight=FontWeights.Bold,Foreground=ColorOf("#3458D9"),Margin=new Thickness(3,12,0,7)});
        TextBox text=new TextBox{Text=m.content,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,FontSize=15,BorderThickness=new Thickness(0),Background=Brushes.Transparent,Padding=new Thickness(0),IsUndoEnabled=false};
        Border wrap=new Border{Child=text,CornerRadius=new CornerRadius(12),Padding=user?new Thickness(13,9,13,9):new Thickness(1,0,0,0),Background=user?ColorOf("#EDF2FF"):Brushes.Transparent,Margin=new Thickness(user?60:0,5,0,4),HorizontalAlignment=user?HorizontalAlignment.Right:HorizontalAlignment.Stretch};messages.Children.Add(wrap);
        StackPanel bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=user?HorizontalAlignment.Right:HorizontalAlignment.Left,Margin=new Thickness(0,0,0,6)};
        Button copy=Small(Ui.Copy);copy.Click+=delegate{Try(delegate{Clipboard.SetText(m.content);copy.Content=Ui.Copied;});};bar.Children.Add(copy);
        if(user){Button edit=Small(Ui.Edit);edit.Click+=delegate{input.Text=m.content;input.CaretIndex=input.Text.Length;input.Focus();};bar.Children.Add(edit);}
        else if(m.role=="assistant"&&Current.Items.Count>0&&m==Current.Items[Current.Items.Count-1]){retry=Small(Ui.Retry);retry.Click+=delegate{Retry();};bar.Children.Add(retry);}
        messages.Children.Add(bar);
    }
    Button Small(string label){return new Button{Content=label,FontSize=12,Foreground=ColorOf("#72809A"),Padding=new Thickness(6,3,6,3)};}
    void Retry(){if(Running!=null)return;int k=Current.Items.FindLastIndex(delegate(Msg m){return m.role=="user";});if(k<0)return;
        if(!Ask(Ui.RetryWarning))return;
        input.Text=Current.Items[k].content;Send();}
    void Notice(string msg){L("Notice").Text=Json.Cut(msg,190);Show("Notice",msg!="");}
    void Try(Action a){try{a();}catch(Exception e){MessageBox.Show(W,Json.Cut(e.Message,400),Ui.Brand,MessageBoxButton.OK,MessageBoxImage.Warning);}}
    bool Ask(string msg){
        if(!Ui.English)return MessageBox.Show(W,msg,Ui.Confirm,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        // Native Yes/No captions follow Windows, not the selected edition.
        Window dialog=new Window{Owner=W,Title=Ui.Confirm,Icon=W.Icon,FontFamily=W.FontFamily,FontSize=14,Width=450,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false};
        StackPanel box=new StackPanel{Margin=new Thickness(20)};dialog.Content=box;
        box.Children.Add(new ScrollViewer{Content=new TextBlock{Text=msg,TextWrapping=TextWrapping.Wrap},MaxHeight=Math.Min(340,SystemParameters.WorkArea.Height/2),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        StackPanel actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};box.Children.Add(actions);
        Button yes=new Button{Content="Yes",Width=84,Height=32},no=new Button{Content="No",IsCancel=true,IsDefault=true,Width=84,Height=32,Margin=new Thickness(8,0,0,0)};
        yes.Click+=delegate{dialog.DialogResult=true;};actions.Children.Add(yes);actions.Children.Add(no);dialog.Loaded+=delegate{no.Focus();};
        return dialog.ShowDialog()==true;
    }
    bool Confirm(string msg){if(closing||msg.Length>1200)return false;return (bool)W.Dispatcher.Invoke(DispatcherPriority.Normal,new Func<bool>(delegate{return !closing&&Running!=null&&!Running.Stopped&&Ask(msg);}));}
    void Post(Action a){if(!closing)W.Dispatcher.BeginInvoke(DispatcherPriority.Normal,a);}
    void Trace(string s){Post(delegate{if(Running==null||Running.Stopped)return;Msg m=new Msg("trace",s);Current.Items.Add(m);messages.Children.Remove(partial);Bubble(m);messages.Children.Add(partial);feed.ScrollToEnd();});}
    void Busy(bool active){foreach(string id in new string[]{"History","Delete","Settings","Plugins","ModelBtn","Mode","QuickTools","NewChat"})El<UIElement>(id).IsEnabled=!active;
        if(retry!=null)retry.IsEnabled=!active;Show("Arrow",!active);L("SendText").Text=active?Ui.Stop:Ui.Send;L("Status").Text=active?Ui.Busy:Ui.Shortcuts;Update();}
    void Stop(){if(Running!=null){Running.Stop();L("Status").Text=Ui.Stopping;}}
    public void Send(){
        if(Running!=null){Stop();return;}string raw=input.Text.Trim();if(raw=="")return;bool direct=raw.StartsWith("/");
        if(!direct&&C.Endpoint==""){BSettings(null,null);return;}
        Job j=new Job();Running=j;Notice("");input.Clear();if(Current.Items.Count==0)Current.Title=Json.Cut(raw.Replace('\n',' ').Replace('\r',' '),42);
        Msg user=new Msg(direct?"command":"user",raw);Current.Items.Add(user);Render();Busy(true);
        partial=new TextBlock{Text=direct?Ui.Calling:Ui.Thinking,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,10,0,12),FontSize=15,Foreground=ColorOf("#4D6084")};messages.Children.Add(partial);feed.ScrollToEnd();
        List<Msg> ctx=Current.Context();bool useAgent=agent&&(C.Search||C.Browser||C.Desktop);
        if(Ui.English&&!direct&&!useAgent)ctx.Insert(0,new Msg("system","Reply in English unless the user requests another language."));
        ThreadPool.QueueUserWorkItem(delegate(object ignored){string answer=null,error=null;
            Ui.SetLanguage();
            try{if(direct)answer=T.Direct(raw,j);else if(useAgent)answer=T.Agent(ctx,j);else answer=j.Ask(C,ctx,C.Stream,delegate(string s){Post(delegate{if(Running==j&&!j.Stopped){partial.Text=s;feed.ScrollToEnd();}});});}
            catch(OperationCanceledException){error=Ui.Cancelled;}catch(Exception e){error=e.Message;}
            Post(delegate{if(Running!=j)return;Running=null;
                if(j.Stopped)error=Ui.Stopped;
                if(error==null)Current.Items.Add(new Msg(direct?"local":"assistant",answer));else {Notice(error);if(input.Text=="")input.Text=raw;Current.Items.Add(new Msg("trace",Ui.Incomplete));}
                try{Data.Save(Current);History();}catch(Exception e){Notice(Ui.SaveError+e.Message);}Render();Busy(false);input.Focus();});
        });
    }
}
