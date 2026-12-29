using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Markup;
using System.Windows.Shell;
using Screen=System.Windows.Forms.Screen;
using Path=System.IO.Path;
[assembly:System.Reflection.AssemblyVersion("4.1.1.0")]
[assembly:System.Reflection.AssemblyProduct("光阶")]
[assembly:System.Reflection.AssemblyTitle("光阶")]
namespace LightSteps{
partial class AppWindow:Window{
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr hwnd);
 readonly string[] tone={"#F5C76B","#63DCC0","#79BFFF","#ED9360"};
 const string ink="#F1F3FA",soft="#A2A9BA",dim="#737D91",line="#2B2F39",tile="#20232C",blue="#94B9FF";
 static Brush B(string s){var a=(SolidColorBrush)new BrushConverter().ConvertFromString(s);a.Freeze();return a;}
 static Thickness M(double l=0,double t=0,double r=0,double b=0){return new Thickness(l,t,r,b);}
 static TextBlock T(string t,double size=14,string fg=ink,bool bold=false){
    return new TextBlock{Text=t,FontSize=size,Foreground=B(fg),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 static TextBlock Glyph(string s,int n=16,string color=soft){var t=T(s,n,color);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t;}
 static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
 static Border Box(UIElement c,string bg=tile,int radius=9,int x=12,int y=8){
   return new Border{Child=c,Background=B(bg),CornerRadius=new CornerRadius(radius),Padding=new Thickness(x,y,x,y)};
 }
 static Grid Rows(params int[] h){
    var g=new Grid();foreach(int v in h)g.RowDefinitions.Add(new RowDefinition{Height=v==0?GridLength.Auto:v<0?new GridLength(1,GridUnitType.Star):new GridLength(v)});return g;
 }
 static Grid Cols(params int[] w){
    var g=new Grid();foreach(int v in w)g.ColumnDefinitions.Add(new ColumnDefinition{Width=v==0?GridLength.Auto:v<0?new GridLength(1,GridUnitType.Star):new GridLength(v)});return g;
 }
 static void Put(Panel p,UIElement el,int r=0,int c=0){Grid.SetRow(el,r);Grid.SetColumn(el,c);p.Children.Add(el);}
 static TEl At<TEl>(TEl e,HorizontalAlignment h,VerticalAlignment v,Thickness margin)where TEl:FrameworkElement{
    e.HorizontalAlignment=h;e.VerticalAlignment=v;e.Margin=margin;return e;
 }
 static readonly ControlTemplate template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border Name='wrap' Background='{TemplateBinding Background}' CornerRadius='8' Padding='{TemplateBinding Padding}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'>
 <Grid><Border Name='lit' CornerRadius='7' Margin='-8,-5' IsHitTestVisible='False'/><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center' /></Grid></Border>
 <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='lit' Property='Background' Value='#18FFFFFF'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='lit' Property='Background' Value='#28FFFFFF'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='wrap' Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
 Button Btn(object content,Action run,string color=ink,string bg=tile,double w=0,double h=36){
    var b=new Button{Template=template,Content=content,Foreground=B(color),Background=B(bg),BorderBrush=Brushes.Transparent,Height=h,FontSize=13,Padding=new Thickness(11,4,11,4),Margin=M(0,0,6),Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center};
    if(w>0)b.Width=w;
    if(run!=null)b.Click+=delegate{Safe(run);};
    return b;
 }
 new Button Icon(string icon,string tip,Action a){var b=Btn(Glyph(icon,16,ink),a,ink,"Transparent",42);b.ToolTip=tip;return b;}
 static DispatcherTimer Delay(int ms,Action action){
    var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
    t.Tick+=delegate{t.Stop();action();};return t;
 }
 static void Later(DispatcherTimer t){t.Stop();t.Start();}
 static void Animate(Animatable o,DependencyProperty p,double end,int ms,Action finish=null){
    var a=new DoubleAnimation(end,TimeSpan.FromMilliseconds(ms)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
    if(finish!=null)a.Completed+=delegate{finish();};o.BeginAnimation(p,a);
 }
 void Safe(Action act){try{act();}catch(Exception e){Warn(e);}}
 void Warn(Exception e){Notify(e.Message);}
 void Notify(string s){
    if(closed)return;
    notice.Text=s;toast.Visibility=Visibility.Visible;Later(hide);
 }
 bool Ask(string question){return MessageBox.Show(this,question,"光阶",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
 Options opt;
 Profile Group{get{return opt.Groups[opt.Index];}}
 bool testing,closed,opening=true,registered;
 int active=-1,page=-1;
 Session session;
 IntPtr hwnd,linked;
 bool paused;
 readonly bool[] bound=new bool[5];
 readonly ContentControl body=new ContentControl{VerticalContentAlignment=VerticalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch};
 readonly TextBlock notice=T("",13,"#E8F1FF");
 readonly Border toast;
 readonly DispatcherTimer save,hide,watch,display;
 AudioPair sound;
 Button mute;
 Action status;
 Func<IOutput> mock;
 string initial;
 string Device{get{return String.IsNullOrEmpty(opt.Screen)?Screen.PrimaryScreen.DeviceName:opt.Screen;}}
 IOutput Output(){return testing?mock():new MonitorOutput(Device);}
 void BindDevice(){session=new Session(Output(),Device,Store.Persist);}
 void Save(){Store.Save(Store.Local("settings.json"),opt,true);}
 void Dirty(){Later(save);}
 internal AppWindow(Func<IOutput> fake=null){
   mock=fake;testing=fake!=null;
   opt=Store.Load(out initial);
   Title="光阶";Width=Math.Min(1040,SystemParameters.WorkArea.Width);Height=Math.Min(640,SystemParameters.WorkArea.Height);
   MinWidth=Math.Min(735,Width);MinHeight=Math.Min(535,Height);WindowStartupLocation=WindowStartupLocation.CenterScreen;
   Background=B("#101114");Foreground=B(ink);FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=14;
   WindowStyle=WindowStyle.None;UseLayoutRounding=true;SnapsToDevicePixels=true;
   WindowChrome.SetWindowChrome(this,new WindowChrome{ResizeBorderThickness=new Thickness(5),CaptionHeight=0,GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
   TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
   var root=Rows(70,-1);root.Background=Background;Content=root;
   var head=Cols(0,-1,0);head.Background=Brushes.Transparent;head.Margin=M(26,0,12);
   head.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){
      if(e.Handled||e.LeftButton!=MouseButtonState.Pressed)return;
      if(e.ClickCount==2)Maximize();else Safe(DragMove);
   };
   var brand=Row();Put(brand,new Image{Source=Pixels.Read(Store.Asset("icon.png"),96),Width=39,Height=39,Margin=M(0,0,10)});
   Put(brand,T("光阶",23,ink,true));Put(head,brand);
   var tools=Row();
   mute=Icon("","静音",delegate{opt.Mute=!opt.Mute;if(opt.Mute&&sound!=null)sound.Stop();SoundIcon();Dirty();if(page==4)Settings(2);});
   SoundIcon();Put(tools,mute);
   Put(tools,Icon("\uE713","设置",delegate{if(page==4)Home();else Settings(0);}));
   Put(tools,new Border{Width=1,Height=19,Background=B(line),Margin=M(7,0,13)});
   Put(tools,Icon("\uE921","最小化",()=>WindowState=WindowState.Minimized));
   Put(tools,Icon("\uE922","切换最大化",Maximize));
   Put(tools,Icon("\uE8BB","退出并还原",Close));Put(head,tools,0,2);
   Put(root,head);Put(root,body,1);
   toast=At(Box(notice,"#FF25344D",10,18,10),HorizontalAlignment.Center,VerticalAlignment.Top,M(12,0,12));
   toast.BorderBrush=B("#485A7B");toast.BorderThickness=new Thickness(1);toast.Visibility=Visibility.Collapsed;
   toast.IsHitTestVisible=false;Put(root,toast,1);
   hide=Delay(4900,()=>toast.Visibility=Visibility.Collapsed);
   save=Delay(420,()=>Safe(Save));
   watch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};watch.Tick+=delegate{Follow();};
   display=Delay(500,DisplayChange);
   SourceInitialized+=delegate{
     hwnd=new WindowInteropHelper(this).Handle;HwndSource.FromHwnd(hwnd).AddHook(Hook);
     StartBindings();
   };
   Loaded+=delegate{
     BindDevice();
     if(!testing)Safe(()=>sound=new AudioPair(opt,Notify));
     Home(false);opening=false;
     if(initial!="")Notify(initial);
     StartBindings();
   };
   StateChanged+=delegate{
     if(WindowState==WindowState.Minimized){
       if(page==-1){HaltCards();body.Content=null;status=null;}
       ReleaseImages();
       Dispatcher.BeginInvoke(new Action(delegate{if(WindowState==WindowState.Minimized){GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();}}),DispatcherPriority.ApplicationIdle);
     }
     else if(page==-1&&body.Content==null)Safe(()=>Home(false));
     else if(page>=0&&page<4&&sample==null)Safe(()=>ReadSample(samplePath));
   };
   PreviewKeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Escape&&page!=-1){Home();e.Handled=true;}};
   Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){
      if(closed)return;
      if(!Off(false)&&session!=null&&session.Active&&!testing&&!Ask("当前无法确认显示已还原。保留恢复记录并退出？")){e.Cancel=true;return;}
      closed=true;HaltCards();save.Stop();watch.Stop();display.Stop();hide.Stop();ReleaseImages();Unbind();
      if(sound!=null)sound.Close();
      if(!testing&&Directory.Exists(Store.Local("")))try{Save();}catch{MessageBox.Show("无法保存设置，请检查目录写入权限。");}
   };
 }
 void Maximize(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
 void SoundIcon(){mute.Content=Glyph(opt.Mute?"\uE74F":"\uE767",17,opt.Mute?dim:ink);mute.ToolTip=opt.Mute?"取消静音":"静音";}
 void ShowBody(FrameworkElement x,int where,bool motion=true){
   HaltCards();status=null;
   if(page>=0&&page<4){ReleaseImages();viewer=null;realtime=null;previewTimer=null;}
   page=where;
   body.Content=x;
   if(motion&&!opt.Reduced){
      var move=new TranslateTransform(where<0?-44:96,0);x.RenderTransform=move;
      Animate(move,TranslateTransform.XProperty,0,225);
      x.BeginAnimation(OpacityProperty,new DoubleAnimation(.1,1,TimeSpan.FromMilliseconds(155)));
   }
 }
 void RefreshState(){if(status!=null)status();}
 void Recovery(){
    string path=Store.Local("display.json");if(!File.Exists(path))return;
    try{
      var b=Store.Read<Journal>(path);
      var restore=new Session(new MonitorOutput(b.Device),b.Device,Store.Persist);
      if(restore.Recoverable(b)){
        if(Ask("检测到上次未正常退出，当前曲线与记录相符。还原之前的显示颜色？"))restore.Recover(b);
        else Store.Persist(null);
      }else Notify("上次的显示记录与当前输出不符，未更改屏幕");
    }catch{Notify("无法核对上次的显示记录，未更改屏幕");}
 }
 // Loaded can be raised before SourceInitialized when using a custom window chrome.
 // RegisterHotKey(NULL, ...) posts to the thread instead of the WPF window.
 void StartBindings(){
    if(testing||opening||closed||registered||hwnd==IntPtr.Zero)return;
    registered=true;
    Safe(Recovery);
    if(!closed)Bind();
 }
 void Bind(){
    if(!testing&&(hwnd==IntPtr.Zero||closed))return;
    Unbind();string missing="";
    for(int i=0;i<5;i++){
       int hot=opt.Hot[i];
       bound[i]=testing||RegisterHotKey(hwnd,40+i,(uint)(0x4000|(hot>>8)),(uint)(hot&255));
       if(!bound[i])missing+=" "+KeyName(hot);
    }
    if(missing!="")Notify("快捷键被占用，请到设置重新绑定 "+missing);
 }
 void Unbind(){for(int i=0;i<5;i++){if(bound[i]&&!testing)UnregisterHotKey(hwnd,40+i);bound[i]=false;}}
 static string KeyName(int hot){
    return ((hot&512)!=0?"Ctrl+":"")+((hot&256)!=0?"Alt+":"")+((hot&1024)!=0?"Shift+":"")+KeyInterop.KeyFromVirtualKey(hot&255);
 }
 IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
   if(closed||opening)return IntPtr.Zero;
   if(msg==0x312){
      int k=w.ToInt32()-40;
      if(k>=0&&k<=4){handled=true;
         if(capture>=0){if(k==4)Off(false);Notify("此组合已绑定，请选择其他键");return IntPtr.Zero;}
         if(k==4)Off(true);else Toggle(k,true);
      }
   }else if(msg==0x7E)Later(display);
   else if(msg==0x218&&w.ToInt32()==4)Off(false);
   return IntPtr.Zero;
 }
 void DisplayChange(){
    if(session==null)return;
    if(session.Active){
       try{session.Verify();if(sessionDevice!=Device)Off(false);}
       catch(Exception e){Off(false);Warn(e);}
    }
    if(!session.Active&&sessionDevice!=Device){BindDevice();sessionDevice=Device;}
 }
 string sessionDevice;
 void Follow(){
    if(linked==IntPtr.Zero||!IsWindow(linked)){Off(false);return;}
    bool here=GetForegroundWindow()==linked;
    if(here==!paused)return;
    try{
       if(here)session.Apply(active,Group.Values[active]);else session.Restore();
       paused=!here;RefreshState();
    }catch(Exception e){Off(false);Warn(e);}
 }
 void Toggle(int n,bool hot=false){
    if(active==n){Off(true);return;}
    if(!testing&&!bound[4]){Notify("请先在设置中为还原操作绑定可用快捷键");return;}
    if(page>=0&&page<4)CancelPreview();
    try{
      if(!session.Active){BindDevice();sessionDevice=Device;}
      session.Apply(n,Group.Values[n]);
      active=n;paused=false;watch.Stop();linked=IntPtr.Zero;
      if(hot&&opt.Pause&&!testing){
        linked=GetForegroundWindow();if(linked!=hwnd&&linked!=IntPtr.Zero)watch.Start();
      }
      if(sound!=null)Safe(()=>sound.Play(0));
    }catch(Exception e){Off(false);Warn(e);}
    RefreshState();
 }
 bool Off(bool cue){
   bool had=active>=0;
   watch.Stop();linked=IntPtr.Zero;paused=false;
   if(page>=0&&page<4)CancelPreview();
   try{if(session!=null)session.Restore();}
   catch(Exception e){Warn(e);if(session.Active)return false;}
   active=-1;RefreshState();
   if(had&&cue&&sound!=null)Safe(()=>sound.Play(1));
   return true;
 }
 [STAThread]static void Main(){
   bool first;using(var m=new System.Threading.Mutex(true,@"Local\TonePanel_SDR_Session",out first)){
      if(!first){
         try{using(var peer=System.Threading.EventWaitHandle.OpenExisting(@"Local\LightSteps_Show_4"))peer.Set();}
         catch(System.Threading.WaitHandleCannotBeOpenedException){}catch(UnauthorizedAccessException){}
         return;
      }
      var app=new Application();
      AppWindow f=null;
      try{
         f=new AppWindow();
         app.SessionEnding+=delegate{if(!f.closed)f.Off(false);};
         using(var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\LightSteps_Show_4")){
            var wait=System.Threading.ThreadPool.RegisterWaitForSingleObject(signal,delegate(object state,bool timeout){
               if(app.Dispatcher.HasShutdownStarted)return;
               app.Dispatcher.BeginInvoke(new Action(delegate{
                  if(f.closed)return;
                  if(f.WindowState==WindowState.Minimized)f.WindowState=WindowState.Normal;
                  f.Activate();
               }));
            },null,System.Threading.Timeout.Infinite,false);
            try{app.Run(f);}finally{wait.Unregister(null);}
         }
      }
      catch(Exception e){if(f!=null)try{f.Off(false);}catch{}MessageBox.Show("光阶无法继续运行。请检查资源文件和写入权限。\n"+e.Message);}
   }
 }
}
}
