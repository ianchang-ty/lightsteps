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
using System.Diagnostics;
namespace LightSteps{
class Fake:IOutput{
 public ushort[] Data=Enumerable.Range(0,768).Select(i=>(ushort)((i%256)*257)).ToArray();
 public string Target="test";
 public bool Refuse;
 public int Writes;
 public string Id(){return Target;}
 public ushort[] Read(){return (ushort[])Data.Clone();}
 public bool Write(ushort[] a){Writes++;if(!Refuse)Data=(ushort[])a.Clone();return true;}
}
class Check{
 [STAThread]static int Main(string[] args){
   try{
    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
    AppWindow.Tests(args);
    app.Shutdown();return 0;
   }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
 }
}
partial class AppWindow{
 static void Assert(bool ok,string text){if(!ok)throw new Exception(text);}
 static void Pump(int ms=140){
    var frame=new DispatcherFrame();
    var timer=Delay(ms,()=>frame.Continue=false);timer.Start();Dispatcher.PushFrame(frame);
 }
 void Snap(string file){
    Pump(275);UpdateLayout();var panel=(FrameworkElement)Content;
    var b=new RenderTargetBitmap((int)panel.ActualWidth,(int)panel.ActualHeight,96,96,PixelFormats.Pbgra32);
    b.Render(panel);Pixels.Png(b,Store.Local(file+".png"));
 }
 static void Contrast(string path,int n){
   var raw=Pixels.Read(path,1900);var fx=Pixels.Grade(raw,n,Curves.Defaults(n));
   foreach(var b in new[]{raw,fx}){
     int w=b.PixelWidth,h=b.PixelHeight;
     byte[] a=new byte[w*h*4];b.CopyPixels(a,w*4,0);
     Func<int,double> lum=k=>.2126*a[k+2]+.7152*a[k+1]+.0722*a[k];
     if(n==1){
        var v=Enumerable.Range(0,w*h).Select(i=>lum(i*4)).OrderBy(y=>y).ToArray();
        Console.WriteLine("bunker {0:F2} {1:F2} {2:F2}",v[v.Length/10],v[v.Length/2],v[v.Length*95/100]);
     }else{
        Func<int,int,int,int,double> r=(x,y,dx,dy)=>{
          double sum=0;
          for(int i=0;i<dx;i++)for(int j=0;j<dy;j++)sum+=lum(4*((y-180+j)*w+x-350+i));
          return sum/dx/dy;
        };
        Console.WriteLine("fog {0:F2} {1:F2} {2:F2} {3:F2}",.5*(r(880,372,9,56)+r(898,372,9,56))-r(892,372,3,56),.5*(r(1416,500,11,40)+r(1448,500,11,40))-r(1435,500,6,40),r(1130,892,110,32),r(673,211,160,66));
     }
   }
 }
 public static void Tests(string[] args){
    var f=new Fake();var orig=f.Read();var rng=new Random(7);
    int cases=0;
    for(int i=0;i<4;i++){
      for(int k=0;k<1000;k++){
        int[] p=Curves.Defaults(i);
        if(k<=100)p[0]=k;
        else for(int t=0;t<10;t++)p[t]=rng.Next(t==0?0:-100,101);
        var v=Curves.Build(orig,i,p);Session.Check(v);
        if(!p[0].Equals(0))Assert(!v.SequenceEqual(orig),"unexpected zero");else Assert(v.SequenceEqual(orig),"identity");
        for(int c=0;c<768;c+=256)Assert(v[c]==0&&v[c+255]==65535,"bounds");
        cases++;
      }
    }
    // 4.1 curve invariants at every supported intensity.
    for(int m=0;m<4;m++)for(int strength=0;strength<=100;strength++){
        var p=Curves.Defaults(m);p[0]=strength;
        var t=Curves.Table(m,p);
        for(int c=0;c<768;c+=256)for(int x=1;x<256;x++){
            double d=t[c+x]-t[c+x-1];
            Assert(d>=.16-1e-9,"slope floor");
            Assert(d<=3.6,"slope ceiling "+m);
        }
        if(m<3)for(int x=0;x<256;x++)Assert(t[x]==t[x+256]&&t[x]==t[x+512],"neutral "+m);
        if(strength==0)for(int x=0;x<768;x++)Assert(Math.Abs(t[x]-x%256)<1e-9,"identity "+m);
    }
    // Fog spreads the mid band (150-200) by at least 15 % over the source.
    {var t=Curves.Table(2,Curves.Defaults(2));Assert(t[200]-t[150]>=57.5-1e-9,"fog mid band");}
    Console.WriteLine("Curve invariants passed at 101 levels");
    Console.WriteLine("curves "+cases);
    if(args.Length==2){Contrast(args[0],2);Contrast(args[1],1);}
    var scratch=Path.Combine(Store.Base,"Tests");
    Directory.CreateDirectory(scratch);Store.Base=scratch;
    if(!Directory.Exists(Store.Asset("")))throw new Exception("Copy Resources to Tests for UI checks");
    Directory.CreateDirectory(Store.Local(""));
    var s=new Session(f,"screen",Store.Persist);
    s.Apply(3,Curves.Defaults(3));s.Apply(1,Curves.Defaults(1));Assert(f.Data.SequenceEqual(Curves.Build(orig,1,Curves.Defaults(1))),"stacked");
    var j=Store.Read<Journal>(Store.Local("display.json"));
    var reborn=new Session(f,"screen",Store.Persist);
    reborn.Recover(j);Assert(orig.SequenceEqual(f.Data),"recovery");
    s=new Session(f,"screen",Store.Persist);s.Apply(0,Curves.Defaults(0));f.Target="other";int writes=f.Writes;
    try{s.Restore();}catch{}
    Assert(f.Writes==writes,"wrong target");f.Target="test";f.Data=orig;
    try{s.Restore();}catch{}
    Assert(!s.Active&&f.Writes==writes,"override");
    f.Refuse=true;try{s.Apply(2,Curves.Defaults(2));}catch{}Assert(!s.Active,"ignored");f.Refuse=false;
    var group=Profile.Create("Group").Clone("Copy");group.Validate();
    Store.Save(Store.Local("group.json"),group);Store.Read<Profile>(Store.Local("group.json")).Validate();
    group.Values[0][0]=101;bool rejected=false;try{group.Validate();}catch{rejected=true;}Assert(rejected,"range check");
    var fresh=new Options();Store.Save(Store.Local("settings.json"),fresh,true);Store.Save(Store.Local("settings.json"),fresh,true);
    File.WriteAllText(Store.Local("settings.json"),"bad");
    string msg;Store.Load(out msg);Assert(msg.Contains("备份"),"backup");
    // A 4.0.x file has no Revision: the built-in group is replaced, user groups stay.
    File.Delete(Store.Local("settings.json.bak"));
    File.WriteAllText(Store.Local("settings.json"),"{\"Custom\":[false,false,false,false],\"Groups\":[{\"Name\":\"默认配置\",\"Values\":[[90,0,0,0,14,0,0,0,0,0],[94,0,0,0,12,0,0,0,0,0],[95,0,0,0,0,0,0,0,0,0],[76,0,0,0,10,0,0,0,0,0]]},{\"Name\":\"Mine\",\"Values\":[[50,1,2,3,4,5,6,7,8,9],[94,0,0,0,12,0,0,0,0,0],[95,0,0,0,0,0,0,0,0,0],[76,0,0,0,10,0,0,0,0,0]]}],\"Hot\":[117,118,119,120,121],\"Index\":1,\"Mute\":false,\"Pause\":false,\"Reduced\":false,\"Screen\":\"\",\"Sounds\":[\"\",\"\"],\"Volume\":[38,28]}");
    var migrated=Store.Load(out msg);
    Assert(msg.Contains("4.1")&&migrated.Revision==Curves.Revision,"migration notice: "+msg+" rev "+migrated.Revision);
    for(int m=0;m<4;m++)Assert(migrated.Groups[0].Values[m].SequenceEqual(Curves.Defaults(m)),"migration defaults");
    Assert(migrated.Groups[1].Values[0].SequenceEqual(new[]{50,1,2,3,4,5,6,7,8,9})&&migrated.Index==1,"migration keeps user group");
    Store.Load(out msg);Assert(msg=="","migration once");
    Store.Save(Store.Local("settings.json"),new Options());
    Console.WriteLine("recovery, refusal, screen mismatch, external override, config passed");
    var real=new MonitorOutput(Screen.PrimaryScreen.DeviceName);
    try{real.Id();Session.Check(real.Read());Console.WriteLine("primary read-only ok");}catch(Exception e){Console.WriteLine("monitor "+e.Message);}
    var ui=new AppWindow(()=>f){ShowInTaskbar=false,Opacity=0,ShowActivated=false};
    ui.Show();Pump();ui.toast.Visibility=Visibility.Collapsed;ui.Bind();
    ui.sound=new AudioPair(ui.opt,ui.Notify);
    ui.opt.Mute=true;
    if(args.Length==1&&args[0]=="idle"){
       ui.Toggle(1);ui.WindowState=WindowState.Minimized;Pump(2200);
       using(var q=Process.GetCurrentProcess()){
          var start=q.TotalProcessorTime;var stop=Stopwatch.StartNew();Pump(6000);q.Refresh();
          Console.WriteLine("idle WS {0:F2} MiB private {1:F2} MiB CPU {2:F3}%",q.WorkingSet64/1048576d,q.PrivateMemorySize64/1048576d,(q.TotalProcessorTime-start).TotalMilliseconds/stop.ElapsedMilliseconds/Environment.ProcessorCount*100);
       }
       ui.Close();return;
    }
    ui.Snap("home");
    var grid=(Grid)ui.body.Content;var cards=(UniformGrid)grid.Children[1];var card=(Grid)cards.Children[1];
    card.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseEnterEvent});
    Pump(805);ui.Snap("flip");
    card.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseLeaveEvent});
    Pump(320);
    bool handled=false;
    ui.Hook(IntPtr.Zero,0x312,(IntPtr)42,IntPtr.Zero,ref handled);
    Assert(handled&&ui.active==2,"hot switch");
    ui.Hook(IntPtr.Zero,0x312,(IntPtr)44,IntPtr.Zero,ref handled);
    Assert(ui.active==-1&&f.Data.SequenceEqual(orig),"hot off");
    ui.Toggle(1);Assert(ui.active==1,"toggle");ui.Snap("active");
    ui.Toggle(1);Assert(orig.SequenceEqual(f.Data),"restore");
    ui.Width=780;ui.Snap("compact");ui.Width=1040;Pump();
    ui.Edit(1);ui.Snap("bunker");
    ui.Edit(0);ui.Edit(3);ui.Edit(2);ui.Snap("edit");ui.realtime.IsChecked=true;Assert(ui.active==2,"real time");
    ui.realtime.IsChecked=false;Assert(ui.active==-1&&f.Data.SequenceEqual(orig),"live restore");
    ui.WindowState=WindowState.Minimized;Pump(400);
    ui.WindowState=WindowState.Normal;Pump(200);Assert(ui.viewer.Raw!=null,"resume editor");
    for(int i=0;i<7;i++){ui.Settings(i);ui.Snap("pref"+i);}
    ui.Home();ui.Toggle(2);ui.WindowState=WindowState.Minimized;Pump(1000);
    var proc=Process.GetCurrentProcess();proc.Refresh();var cpu=proc.TotalProcessorTime;var sw=Stopwatch.StartNew();
    Pump(4000);proc.Refresh();
    Console.WriteLine("hidden window test working set {0:F1} MiB, private {1:F1} MiB, cpu {2:F3}%",proc.WorkingSet64/1048576d,proc.PrivateMemorySize64/1048576d,(proc.TotalProcessorTime-cpu).TotalMilliseconds/sw.ElapsedMilliseconds/Environment.ProcessorCount*100);
    ui.Close();Assert(f.Data.SequenceEqual(orig),"exit");Console.WriteLine("UI passed");
 }
}
}




