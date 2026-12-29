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
namespace LightSteps{
partial class AppWindow{
 int capture=-1;
 StackPanel prefs;
 Button[] captureKeys;
 void Line(string title,UIElement right,string sub=""){
    var g=Cols(-1,0);var names=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=M(0,0,12)};
    Put(names,T(title,14,ink,true));
    if(sub!=""){var txt=T(sub,12,soft);txt.Margin=M(0,5);txt.TextWrapping=TextWrapping.Wrap;Put(names,txt);}
    Put(g,names);Put(g,right,0,1);
    var box=Box(g,"#191C23",10,15,14);box.Margin=M(0,0,10,8);Put(prefs,box);
 }
 void Help(string s){var t=T(s,13,soft);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=23;t.Margin=M(4,6,14,13);Put(prefs,t);}
 void Settings(int tab){
   if(!Off(false))return;
   capture=-1;
   var root=Rows(56,-1);root.Margin=M(25,0,20,18);
   ShowBody(root,4,page!=4);
   Put(root,PageTop("设置",T("",13,dim)));
   var g=Cols(165,22,-1);Put(root,g,1);
   var nav=new StackPanel();
   var names=new[]{"常规","快捷键","音效","配置管理","卡面","显示兼容性","关于"};
   for(int i=0;i<names.Length;i++){
     int j=i;var b=Btn(names[i],()=>Settings(j),i==tab?blue:soft,i==tab?"#212C40":"Transparent",0,43);b.Margin=M(0,0,0,5);Put(nav,b);
   }
   Put(g,nav);
   prefs=new StackPanel();
   Put(g,new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=prefs,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},0,2);
   if(tab==0){
      var choose=Row();
      int n=0;
      foreach(var screen in Screen.AllScreens){
         string device=screen.DeviceName;n++;
         var label="屏幕 "+n+(screen.Primary?" · 主屏":"");
         var b=Btn(label,delegate{opt.Screen=device;BindDevice();sessionDevice=Device;Dirty();Settings(0);},Device==device?blue:ink,Device==device?"#293955":tile);
         b.ToolTip=screen.Bounds.Width+" × "+screen.Bounds.Height;Put(choose,b);
      }
      Line("目标显示器",choose,"仅调节所选屏幕");
      Line("跟随前台窗口",Tick("启用",opt.Pause,v=>{opt.Pause=v;Dirty();}),"使用快捷键开启时关联当前窗口。切出暂停，切回恢复。");
      Line("减少动画",Tick("启用",opt.Reduced,v=>{opt.Reduced=v;Dirty();}),"保留操作区，跳过扫光、放大和翻转动画。");
      Line("恢复全部设置",Btn("恢复默认",ResetAll,"#FFB4AD"),"清空自建配置组、自定义卡面和提示音，恢复软件默认值。");
   }else if(tab==1){
      captureKeys=new Button[5];
      for(int i=0;i<5;i++){
         int k=i;
         captureKeys[i]=Btn(KeyName(opt.Hot[i]),delegate{
           if(capture>=0)captureKeys[capture].Content=KeyName(opt.Hot[capture]);
           capture=k;captureKeys[k].Content="请按组合键";
         },blue,tile,151);
         Line(i==4?"全部还原":Curves.Names[i],captureKeys[i],bound[i]?"":"被占用或不可用");
      }
      Line("默认按键",Btn("重置快捷键",delegate{opt.Hot=new Options().Hot;Bind();Dirty();Settings(1);}),"支持 F1 至 F11，或 Ctrl、Alt、Shift 组合键。Esc 取消。");
   }else if(tab==2){
      Line("全部静音",Tick("静音",opt.Mute,v=>{opt.Mute=v;if(sound!=null)sound.Stop();SoundIcon();Dirty();}),"静音时仍可手动试听");
      for(int i=0;i<2;i++){
         int k=i;var r=Row();var val=T(opt.Volume[k]+"%",13,blue);val.Width=43;
         var slider=Range(0,opt.Volume[k],k==0?38:28,blue,v=>{opt.Volume[k]=v;val.Text=v+"%";Dirty();if(sound!=null&&opt.Sounds[k]=="")Safe(()=>sound.Load(k));});
         slider.Width=116;slider.Margin=M(0,0,10);Put(r,slider);Put(r,val);
         Put(r,Btn("试听",()=>{if(sound!=null)sound.Play(k,true);}));
         Line(i==0?"开启 · 猫叫":"关闭 · 雪橇铃铛",r,opt.Sounds[k]==""?"内置音效":"自定义音效");
         var actions=Row();Put(actions,Btn("替换",()=>AudioFile(k)));Put(actions,Btn("恢复内置",delegate{opt.Sounds[k]="";if(sound!=null)sound.Load(k);Dirty();Settings(2);}));
         Line("音频文件",actions,"WAV 或 MP3，建议使用短音效");
      }
   }else if(tab==3){
      var a=Row();Put(a,Btn("新建",()=>NewGroup(false)));Put(a,Btn("复制",()=>NewGroup(true)));Put(a,Btn("导入",Import));Put(a,Btn("导出",Export));
      Line("当前配置",a,Group.Name);
      for(int i=0;i<opt.Groups.Count;i++){
        int k=i;var r=Row();
        Put(r,Btn(opt.Index==k?"已选":"选用",delegate{opt.Index=k;Dirty();Settings(3);},opt.Index==k?blue:ink));
        Put(r,Btn("复位",delegate{if(Ask("恢复这组的四个滤镜参数？")){opt.Groups[k]=Profile.Create(opt.Groups[k].Name);Dirty();Notify("已复位");}}));
        if(i>0){
           Put(r,Btn("改名",delegate{string name=NameBox(opt.Groups[k].Name,k);if(name!=null){opt.Groups[k].Name=name;Dirty();Settings(3);}}));
           Put(r,Btn("删除",delegate{if(Ask("删除配置组 “"+opt.Groups[k].Name+"”？")){opt.Groups.RemoveAt(k);opt.Index=opt.Index==k?0:opt.Index>k?opt.Index-1:opt.Index;Dirty();Settings(3);}},"#FFB4AD"));
        }
        Line(opt.Groups[i].Name,r,i==0?"内置 · 不可删除":"");
      }
      Help("导出文件只包含当前组名称和四档参数。");
   }else if(tab==4){
      for(int i=0;i<4;i++){
        int k=i;var row=Row();var image=new Image{Source=Pixels.Read(Store.ImageFile(opt,k),170),Width=92,Height=63,Stretch=Stretch.UniformToFill,Margin=M(0,0,16)};
        Put(row,image);Put(row,Btn("替换",delegate{
          string file=PickImage();if(file==null)return;
          var b=Pixels.Read(file,1400);Directory.CreateDirectory(Store.Local(""));Pixels.Png(b,Store.Local("card"+k+".png"));opt.Custom[k]=true;Dirty();Settings(4);
        }));Put(row,Btn("恢复",delegate{opt.Custom[k]=false;File.Delete(Store.Local("card"+k+".png"));Dirty();Settings(4);}));
        Line(Curves.Names[i],row,opt.Custom[i]?"自定义":"内置");
      }
   }else if(tab==5){
     string state;
     try{var o=Output();o.Id();Session.Check(o.Read());state="SDR  ·  曲线读取正常，实际应用时再检查写入";}catch(Exception ex){state=ex.Message;}
     Line("显示状态",Btn("重新检测",()=>Settings(5)),state);
     Line("异常恢复",Btn("检查记录",delegate{if(File.Exists(Store.Local("display.json")))Recovery();else Notify("没有待恢复的曲线");}),"仅当屏幕和当前曲线均与异常退出记录匹配时才可恢复。");
     Help("曲线影响整个目标屏幕。HDR、高级颜色和复制模式下停止应用。切换分辨率或其他校色软件可能改变曲线。遇到限制时请保持关闭。");
   }else{
     Line("光阶",T("4.1.1",19,blue,true),"Windows 桌面显示调节工具");
     Help("所有参数和素材保存在本地。联机使用前请核对游戏规则，厂商未对本工具作出授权保证。");
     Help("界面采用 WPF。内置场景与图标由 OpenAI ImageGen 生成，提示音由 Sound 生成。使用说明和素材来源见随附文档。");
   }
 }
 protected override void OnPreviewKeyDown(KeyEventArgs e){
    if(capture<0){base.OnPreviewKeyDown(e);return;}
    e.Handled=true;var key=e.Key==Key.System?e.SystemKey:e.Key;
    if(key==Key.Escape){Settings(1);return;}
    if(key==Key.LeftCtrl||key==Key.RightCtrl||key==Key.LeftAlt||key==Key.RightAlt||key==Key.LeftShift||key==Key.RightShift)return;
    var mods=Keyboard.Modifiers;
    int vk=KeyInterop.VirtualKeyFromKey(key);
    int code=vk+(((int)mods&7)<<8);
    if(vk==0||vk==123||mods.HasFlag(ModifierKeys.Windows)||mods==0&&(vk<112||vk>122)){
       Notify("请选择 F1 至 F11 或使用组合键");return;
    }
    int n=capture;
    if(opt.Hot[n]==code){Settings(1);return;}
    if(opt.Hot.Contains(code)||!testing&&!RegisterHotKey(hwnd,80,0x4000u|(uint)(code>>8),(uint)vk)){
       Notify("该快捷键已被占用");return;
    }
    if(!testing)UnregisterHotKey(hwnd,80);
    opt.Hot[n]=code;Bind();Dirty();Settings(1);
 }
 void AudioFile(int k){
   var d=new Microsoft.Win32.OpenFileDialog{Filter="提示音|*.wav;*.mp3"};
   if(d.ShowDialog()!=true)return;
   if(new FileInfo(d.FileName).Length>8*1024*1024)throw new Exception("文件上限 8 MB");
   string ext=Path.GetExtension(d.FileName).ToLowerInvariant();
   if(ext!=".wav"&&ext!=".mp3")throw new Exception("请选择 WAV 或 MP3");
   Directory.CreateDirectory(Store.Local(""));if(sound!=null)sound.Close();
   try{File.Copy(d.FileName,Store.Local("audio"+k+ext),true);opt.Sounds[k]=ext;Dirty();}
   finally{if(!testing)Safe(()=>sound=new AudioPair(opt,Notify));}
   Settings(2);
 }
 void ResetAll(){
    if(!Ask("清空所有配置组、按键、自定义素材并恢复默认？"))return;
    if(sound!=null)sound.Close();
    opt=new Options();Save();Save();
    for(int i=0;i<4;i++){
       File.Delete(Store.Local("card"+i+".png"));
       if(i<2)foreach(var ext in new[]{".wav",".mp3"})File.Delete(Store.Local("audio"+i+ext));
    }
    if(!testing)Safe(()=>sound=new AudioPair(opt,Notify));
    BindDevice();SoundIcon();Bind();Settings(0);Notify("已恢复默认设置");
 }
 string NameBox(string initialName,int except=-1){
    var p=new StackPanel{Margin=new Thickness(22)};
    var win=new Window{Title="光阶",Owner=this,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=360,SizeToContent=SizeToContent.Height,Content=p,Background=B("#14171E"),Foreground=B(ink),FontFamily=FontFamily,ShowInTaskbar=false};
    Put(p,T("配置组名称",16,ink,true));
    var field=new TextBox{Text=initialName,MaxLength=28,Background=B(tile),Foreground=B(ink),FontSize=14,CaretBrush=Brushes.White,Padding=new Thickness(8),BorderBrush=B(line),Margin=M(0,15,0,15)};
    Put(p,field);var row=Row();Put(p,row);
    var ok=Btn("确定",delegate{
       var t=field.Text.Trim();
       if(t.Length==0||t.Length>28||t.Any(char.IsControl)||opt.Groups.Where((v,i)=>i!=except).Any(v=>v.Name.Equals(t,StringComparison.OrdinalIgnoreCase))){MessageBox.Show(win,"请输入不重复的名称");return;}
       win.DialogResult=true;
    },blue,tile,90);ok.IsDefault=true;Put(row,ok);
    var cancel=Btn("取消",win.Close);cancel.IsCancel=true;Put(row,cancel);
    win.Loaded+=delegate{field.Focus();field.SelectAll();};
    return win.ShowDialog()==true?field.Text.Trim():null;
 }
 void NewGroup(bool copy){
    if(opt.Groups.Count>=100)throw new Exception("配置组数量已达上限");
    var name=NameBox(copy?Group.Name+" 副本":"新配置 "+opt.Groups.Count);if(name==null)return;
    opt.Groups.Add(copy?Group.Clone(name):Profile.Create(name));opt.Index=opt.Groups.Count-1;
    Off(false);Dirty();if(page==4)Settings(3);else Home(false);
 }
 void Import(){
    var d=new Microsoft.Win32.OpenFileDialog{Filter="光阶配置|*.json"};
    if(d.ShowDialog()!=true)return;
    if(opt.Groups.Count>=100)throw new Exception("配置组数量已达上限");
    var p=Store.Read<Profile>(d.FileName);p.Validate();
    string name=NameBox(p.Name);if(name==null)return;
    p.Name=name;opt.Groups.Add(p);opt.Index=opt.Groups.Count-1;Dirty();Settings(3);
 }
 void Export(){
    var d=new Microsoft.Win32.SaveFileDialog{FileName="LightSteps.json",Filter="光阶配置|*.json"};
    if(d.ShowDialog()==true){if(d.FileName.StartsWith(Store.Local(""),StringComparison.OrdinalIgnoreCase))throw new Exception("请选择 Config 目录之外的位置");Store.Save(d.FileName,Group);Notify("已导出当前配置");}
 }
}
}
