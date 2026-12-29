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
sealed class SplitView:FrameworkElement{
 public BitmapSource Raw,Result;
 public bool Original,Live;
 double split=.5,zoom=1;Vector pan; Point anchor; bool dragLine;
 public SplitView(){
   ClipToBounds=true;Cursor=Cursors.SizeWE;
   MouseWheel+=delegate(object s,MouseWheelEventArgs e){
     var pos=e.GetPosition(this);double prev=zoom;
     zoom=Math.Min(8,Math.Max(1,zoom*(e.Delta>0?1.25:.8)));
     var v=pos-new Point(ActualWidth/2,ActualHeight/2);
     pan=v-(v-pan)*(zoom/prev);Bound();InvalidateVisual();e.Handled=true;
   };
   MouseDown+=delegate(object s,MouseButtonEventArgs e){
      if(e.ClickCount==2){Reset();return;}
      anchor=e.GetPosition(this);dragLine=!Live&&e.ChangedButton==MouseButton.Left&&(zoom==1||Math.Abs(anchor.X-ActualWidth*split)<26);
      CaptureMouse();if(dragLine)Set(anchor);
   };
   MouseMove+=delegate(object s,MouseEventArgs e){
      var p=e.GetPosition(this);
      Cursor=(!Live&&(zoom==1||Math.Abs(p.X-ActualWidth*split)<26))?Cursors.SizeWE:Cursors.Hand;
      if(!IsMouseCaptured)return;
      if(dragLine)Set(p);else{pan+=p-anchor;Bound();InvalidateVisual();}anchor=p;
   };
   MouseUp+=delegate{ReleaseMouseCapture();};
 }
 void Bound(){var dx=ActualWidth*(zoom-1)/2;var dy=ActualHeight*(zoom-1)/2;pan.X=Math.Max(-dx,Math.Min(dx,pan.X));pan.Y=Math.Max(-dy,Math.Min(dy,pan.Y));}
 void Set(Point p){split=Math.Max(0,Math.Min(1,p.X/Math.Max(1,ActualWidth)));InvalidateVisual();}
 public void Reset(){split=.5;zoom=1;pan=new Vector();InvalidateVisual();}
 protected override void OnRender(DrawingContext d){
    var bounds=new Rect(RenderSize);d.DrawRectangle(Brushes.Transparent,null,bounds);
    if(Raw==null||ActualWidth==0||ActualHeight==0)return;
    double scale=Math.Min(ActualWidth/Raw.PixelWidth,ActualHeight/Raw.PixelHeight)*zoom;
    double w=Raw.PixelWidth*scale,h=Raw.PixelHeight*scale;
    var r=new Rect((ActualWidth-w)/2+pan.X,(ActualHeight-h)/2+pan.Y,w,h);
    d.DrawImage(Raw,r);if(Original||Live||Result==null)return;
    double x=ActualWidth*split,y=ActualHeight*.5;
    d.PushClip(new RectangleGeometry(new Rect(x,0,ActualWidth-x,ActualHeight)));d.DrawImage(Result,r);d.Pop();
    d.DrawLine(new Pen(Brushes.White,1.3),new Point(x,0),new Point(x,ActualHeight));
    d.DrawEllipse(Brushes.White,null,new Point(x,y),13,13);
    var pen=new Pen(Brushes.Black,1.5);
    for(int a=-1;a<=1;a+=2){d.DrawLine(pen,new Point(x+6*a,y),new Point(x+2*a,y-4));d.DrawLine(pen,new Point(x+6*a,y),new Point(x+2*a,y+4));}
 }
}
partial class AppWindow{
 static ControlTemplate sliderStyle=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Slider'>
 <Grid Height='20'><Border Background='#363B48' Height='4' CornerRadius='2'/>
 <Track Name='PART_Track'>
 <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='{TemplateBinding Foreground}' Height='4' CornerRadius='2'/></ControlTemplate></RepeatButton.Template><RepeatButton.Foreground><Binding Path='Foreground' RelativeSource='{RelativeSource TemplatedParent}'/></RepeatButton.Foreground></RepeatButton></Track.DecreaseRepeatButton>
 <Track.Thumb><Thumb Width='13' Height='13'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='#EFF5FF'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
 <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
 </Track></Grid></ControlTemplate>");
 Slider Range(int min,int val,int def,string tint,Action<int> action){
   var s=new Slider{Minimum=min,Maximum=100,Value=val,Foreground=B(tint),Height=25,Template=sliderStyle,Cursor=Cursors.Hand,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,ToolTip="双击恢复默认值",VerticalAlignment=VerticalAlignment.Center};
   s.ValueChanged+=delegate{action((int)Math.Round(s.Value));};
   s.PreviewMouseDoubleClick+=delegate(object se,MouseButtonEventArgs e){e.Handled=true;s.Value=def;};
   return s;
 }
 SplitView viewer;
 BitmapSource sample;
 string samplePath;
 DispatcherTimer previewTimer;
 CheckBox realtime;
 bool cancelLive;
 void ReleaseImages(){
   if(previewTimer!=null)previewTimer.Stop();
   if(viewer!=null){viewer.Raw=viewer.Result=null;viewer.InvalidateVisual();}
   sample=null;
 }
 void CancelPreview(){
   if(realtime!=null&&realtime.IsChecked==true){cancelLive=true;realtime.IsChecked=false;cancelLive=false;}
   if(viewer!=null)viewer.InvalidateVisual();
 }
 void ReadSample(string path){
   var src=Pixels.Read(path,1900);samplePath=path;sample=viewer.Raw=src;viewer.Reset();RefreshSample();
 }
 void RefreshSample(){
    if(page<0||page>3||viewer==null||sample==null)return;
    if(realtime.IsChecked==true){
      try{
        if(!testing&&!bound[4])throw new Exception("请先设置可用的还原快捷键");
        if(!session.Active){BindDevice();sessionDevice=Device;}
        session.Apply(page,Group.Values[page]);active=page;viewer.Live=true;
      }catch(Exception e){Off(false);Warn(e);}
    }else if(active<0)viewer.Result=Pixels.Grade(sample,page,Group.Values[page]);
    viewer.InvalidateVisual();RefreshState();
 }
 Grid PageTop(string title,UIElement actions){
   var head=Cols(0,-1,0);Put(head,Icon("\uE72B","返回",()=>Home()));Put(head,T(title,20,ink,true),0,1);Put(head,actions,0,2);return head;
 }
 static readonly ControlTemplate toggleStyle=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='CheckBox'>
 <StackPanel Orientation='Horizontal'><Border Name='rail' Width='34' Height='19' CornerRadius='10' Background='#424957'>
 <Ellipse Name='pin' Width='13' Height='13' Margin='3' HorizontalAlignment='Left' Fill='White'/></Border><ContentPresenter Margin='8,0,2,0' VerticalAlignment='Center'/></StackPanel>
 <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='rail' Property='Background' Value='#5087D6'/><Setter TargetName='pin' Property='HorizontalAlignment' Value='Right'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
 CheckBox Tick(string text,bool on,Action<bool> change){
    var box=new CheckBox{Template=toggleStyle,Content=text,IsChecked=on,Foreground=B(ink),VerticalContentAlignment=VerticalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,FontSize=13,Cursor=Cursors.Hand,Padding=M(6,0),Margin=M(2,5,0,5)};
    box.Checked+=delegate{Safe(()=>change(true));};box.Unchecked+=delegate{Safe(()=>change(false));};return box;
 }
 static string PickImage(){
   var d=new Microsoft.Win32.OpenFileDialog{Filter="图片|*.jpg;*.jpeg;*.png;*.bmp"};return d.ShowDialog()==true?d.FileName:null;
 }
 string TestScene(int n){var file=Store.Asset("Samples/"+n+".png");return File.Exists(file)?file:Store.Asset("Cards/"+n+".png");}
 void Edit(int n,string selected=null){
   if(!Off(false))return;
   var root=Rows(56,-1);root.Margin=M(25,0,25,22);
   ShowBody(root,n);
   var p=Group.Values[n];var def=Curves.Defaults(n);
   var reset=Btn("恢复初始",delegate{Array.Copy(def,p,10);Dirty();Edit(n,samplePath);Notify("已恢复 "+Curves.Names[n]+" 默认参数");});
   Put(root,PageTop(Curves.Names[n]+"   /   "+Group.Name,reset));
   var content=Cols(-1,18,302);Put(root,content,1);
   var lhs=Rows(-1,54,32,30);Put(content,lhs);
   viewer=new SplitView{AllowDrop=true};
   var title=T("左侧原画    /    右侧效果",12,soft);
   var compare=Rows(32,-1);Put(compare,title);Put(compare,viewer,1);
   Put(lhs,Box(compare,"#090B0F",13,11,6));
   var row=Row();Put(lhs,row,1);
   var samples=new[]{"白天","地堡","浓雾","逆光"};int[] order=Curves.Points("3,1,2,0");
   for(int i=0;i<4;i++){int k=i;Put(row,Btn(samples[i],()=>ReadSample(TestScene(order[k])),ink,tile,53,32));}
   Put(row,Btn("导入",delegate{string path=PickImage();if(path!=null)ReadSample(path);},blue,tile,56,32));
   viewer.DragOver+=delegate(object s,DragEventArgs e){e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
   viewer.Drop+=delegate(object s,DragEventArgs e){var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null&&paths.Length>0)Safe(()=>ReadSample(paths[0]));};
   var controls=Cols(0,-1,0);Put(lhs,controls,2);
   var hold=Btn("按住看原画",null,ink,tile,112,31);
   hold.PreviewMouseLeftButtonDown+=delegate{viewer.Original=true;viewer.InvalidateVisual();};
   hold.LostMouseCapture+=delegate{viewer.Original=false;viewer.InvalidateVisual();};
   hold.PreviewMouseLeftButtonUp+=delegate{viewer.Original=false;viewer.InvalidateVisual();};
   Put(controls,hold);
   realtime=Tick("实时应用至屏幕",false,on=>{
     if(cancelLive)return;
     if(on){
       if(active>=0){
         if(!Off(false))return;
         cancelLive=true;realtime.IsChecked=true;cancelLive=false;
       }
       RefreshSample();
     }
     else{Off(false);RefreshSample();}
   });
   Put(controls,realtime,0,2);
   Put(lhs,T("滚轮缩放   ·   拖动分隔线或图片   ·   双击复位",12,dim),3);
   var sliders=new StackPanel();
   var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=sliders,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   Put(content,Box(scroll,"#191B22",13,16,10),0,2);
   var labels=new[]{"滤镜强度","极暗部提升","暗部提升","中间调","高光保护","对比度","色温","红","绿","蓝"};
   previewTimer=Delay(80,()=>Safe(RefreshSample));
   var rgb=new StackPanel{Visibility=Visibility.Collapsed};
   for(int i=0;i<10;i++){
      int k=i;
      var item=Rows(23,25);item.Margin=M(0,3,8,2);var name=Cols(-1,0);Put(item,name);
      Put(name,T(labels[k],13,k==0?ink:soft,true));var val=T(p[i]+(i==0?"%":""),13,tone[n],true);Put(name,val,0,1);
      var slider=Range(i==0?0:-100,p[i],def[i],tone[n],v=>{
          p[k]=v;val.Text=v+(k==0?"%":"");Dirty();Later(previewTimer);
      });
      Put(item,slider,1);Put(i>=7?rgb:sliders,item);
   }
   Button expand=null;expand=Btn("展开 RGB 通道",delegate{
     bool show=rgb.Visibility!=Visibility.Visible;rgb.Visibility=show?Visibility.Visible:Visibility.Collapsed;expand.Content=show?"收起 RGB 通道":"展开 RGB 通道";
     scroll.UpdateLayout();if(show)scroll.ScrollToBottom();else scroll.ScrollToHome();
   },soft,tile,0,31);
   Put(sliders,expand);Put(sliders,rgb);
   status=delegate{
     bool on=active>=0;
     hold.IsEnabled=!on;
     if(!on&&viewer.Live&&sample!=null)viewer.Result=Pixels.Grade(sample,n,Group.Values[n]);
     viewer.Live=on;
     title.Text=on?"屏幕已应用 "+Curves.Names[active]+"   ·   已暂停分屏，避免重复调色":"左侧原画    /    右侧效果";
     viewer.InvalidateVisual();
   };
   Safe(()=>ReadSample(selected??TestScene(n)));
 }
}
}
