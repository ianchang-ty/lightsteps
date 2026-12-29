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
using System.Windows.Media.Media3D;
namespace LightSteps{
partial class AppWindow{
 readonly List<Action> halt=new List<Action>();
 void HaltCards(){foreach(var a in halt)a();halt.Clear();}
 void Home(bool motion=true){
   if(page>=0&&page<4&&!Off(false))return;
   capture=-1;
   var root=Rows(74,-1,86);root.Margin=M(29,2,29,0);
   ShowBody(root,-1,motion);
   var bar=Cols(-1,0);Put(root,bar);
   var title=Row();Put(bar,title);Put(title,T("场景滤镜",21,ink,true));
   var profile=Row();Put(bar,profile,0,1);
   var drop=Row();Put(drop,Glyph("\uE8B7",14,soft));var name=T(Group.Name,13);name.MaxWidth=172;name.Margin=M(10,0,15);Put(drop,name);Put(drop,Glyph("\uE70D",11,soft));
   var choose=Btn(drop,null);choose.Click+=delegate{SelectGroup(choose);};Put(profile,choose);
   var add=Btn(Glyph("\uE710",14,ink),()=>NewGroup(false),ink,tile,38);add.ToolTip="新建配置组";add.Margin=M(2);Put(profile,add);
   var cards=new UniformGrid{Rows=1,Columns=4,Margin=M(-8,4,-8,0)};
   root.SizeChanged+=delegate{cards.Rows=root.ActualWidth<835?2:1;cards.Columns=4/cards.Rows;};Put(root,cards,1);
   var list=new List<Action>();
   for(int i=0;i<4;i++){Action a;Put(cards,Card(i,out a));list.Add(a);}
   var foot=Cols(-1,0);Put(root,foot,2);
   var state=Row();Put(foot,state);
   var dot=Box(null,dim,5,0,0);dot.Width=dot.Height=8;dot.Margin=M(2,0,10);Put(state,dot);
   var label=T("原画",14,ink,true);Put(state,label);
   var info=T("",13,soft);info.Margin=M(12,0,0);Put(state,info);
   var reset=Row();Put(reset,Glyph("\uE72C",14));var tt=T("全部还原",13);tt.Margin=M(9,0,12);Put(reset,tt);
   Put(reset,Box(T(KeyName(opt.Hot[4]),12,soft,true),"#15171D",5,7,2));
   var off=Btn(reset,()=>Off(true),ink,tile,0,40);off.Margin=M(0);Put(foot,off,0,1);
   status=delegate{
     bool on=active>=0;
     dot.Background=B(on&&!paused?tone[active]:dim);
     label.Text=on?Curves.Names[active]+(paused?"  ·  暂停":"  ·  "+Group.Values[active][0]+"%"):"原画";
     info.Text=on?"再次按 "+KeyName(opt.Hot[active])+" 还原":"左键切换   /   右键调节";
     foreach(var a in list)a();
   };RefreshState();
 }
 void SelectGroup(Button owner){
   var menu=new ContextMenu{PlacementTarget=owner,Placement=PlacementMode.Bottom,MinWidth=180,Background=B(tile),Foreground=B(ink)};
   for(int i=0;i<opt.Groups.Count;i++){
      int k=i;var mi=new MenuItem{Header=opt.Groups[i].Name.Replace("_","__"),IsChecked=opt.Index==i,Foreground=B(ink),Background=B(tile),Padding=M(10,7,12,7)};
      mi.Click+=delegate{if(Off(false)){opt.Index=k;Dirty();Home(false);}};menu.Items.Add(mi);
   }
   menu.Items.Add(new Separator());
   var manage=new MenuItem{Header="管理配置",Padding=M(10,7,12,7)};manage.Click+=delegate{Settings(3);};menu.Items.Add(manage);menu.IsOpen=true;
 }
 UIElement Card(int n,out Action refresh){
   var area=new Grid{Margin=new Thickness(8),Cursor=Cursors.Hand,Background=Brushes.Transparent,RenderTransformOrigin=new Point(.5,.5)};
   var zoom=new ScaleTransform(1,1);area.RenderTransform=zoom;
   var face=new Grid{IsHitTestVisible=false};Put(area,face);
   BitmapSource raw;
   try{raw=Pixels.Read(Store.ImageFile(opt,n),400);}catch{raw=Pixels.Read(Store.Asset("Cards/"+n+".png"),400);}
   var filtered=Pixels.Grade(raw,n,Group.Values[n]);
   Func<BitmapSource,Border> cover=b=>new Border{CornerRadius=new CornerRadius(17),Background=new ImageBrush(b){Stretch=Stretch.UniformToFill}};
   var photo=cover(raw);Put(face,photo);
   var graded=cover(filtered);Put(face,graded);
   var clip=new RectangleGeometry();graded.Clip=clip;
   var shadow=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
   shadow.GradientStops.Add(new GradientStop(Color.FromArgb(36,0,0,0),0));
   shadow.GradientStops.Add(new GradientStop(Color.FromArgb(0,0,0,0),.4));
   shadow.GradientStops.Add(new GradientStop(Color.FromArgb(235,5,8,15),1));
   Put(face,new Border{CornerRadius=new CornerRadius(17),Background=shadow});
   var key=Box(T(KeyName(opt.Hot[n]),12,"#FFFFFF",true),"#AE10141D",7,10,5);
   Put(face,At(key,HorizontalAlignment.Left,VerticalAlignment.Top,M(16,16)));
   var check=Box(Glyph("\uE73E",14,"#101114"),tone[n],20,8,8);
   Put(face,At(check,HorizontalAlignment.Right,VerticalAlignment.Top,M(0,15,15)));
   var desc=new StackPanel();
   var dash=Box(null,tone[n],2,0,0);dash.Width=25;dash.Height=3;dash.HorizontalAlignment=HorizontalAlignment.Left;dash.Margin=M(0,0,0,9);Put(desc,dash);
   Put(desc,T(Curves.Names[n],25,"#FFFFFF",true));
   var foot=T(new[]{"人物辨识","暗处提亮","中距轮廓","柔和层次"}[n],13,"#DDE2EB");foot.Margin=M(0,5);Put(desc,foot);
   Put(face,At(desc,HorizontalAlignment.Left,VerticalAlignment.Bottom,M(20,0,0,21)));
   var back=new Grid{Visibility=Visibility.Hidden};Put(area,back);
   var backPicture=cover(filtered);Put(back,backPicture);Put(back,Box(null,"#CB0C1018",17,0,0));
   var menu=new StackPanel{Margin=M(18,0,18),VerticalAlignment=VerticalAlignment.Center};
   var title=T(Curves.Names[n],21,ink,true);title.HorizontalAlignment=HorizontalAlignment.Center;title.Margin=M(0,0,0,16);Put(menu,title);
   var main=Btn("",null,"#101114",tone[n],0,42);main.FontWeight=FontWeights.Bold;main.Margin=M(0,0,0,7);
   main.Click+=delegate(object s,RoutedEventArgs e){e.Handled=true;Toggle(n);};
   Put(menu,main);
   var more=Btn("更多设置",()=>Edit(n),ink,"#502C3443",0,36);more.Margin=M();Put(menu,more);Put(back,menu);
   var edge=new Border{CornerRadius=new CornerRadius(17),BorderThickness=new Thickness(1),IsHitTestVisible=false};Put(area,edge);
   bool over=false,rear=false;
   var anim=new ContentControl{IsHitTestVisible=false,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};Put(area,anim);
   int seq=0;
   Action<bool> flip=to=>{
      int current=++seq;
      anim.Content=null;back.Opacity=face.Opacity=1;
      if(!opt.Reduced&&area.ActualWidth>30&&area.ActualHeight>40&&rear!=to){
         back.Visibility=Visibility.Visible;back.UpdateLayout();
         anim.Content=Turn(face,back,to,delegate{
            if(seq==current){anim.Content=null;face.Opacity=back.Opacity=1;back.Visibility=to?Visibility.Visible:Visibility.Hidden;}
         });
         face.Opacity=back.Opacity=0;
      }else back.Visibility=to?Visibility.Visible:Visibility.Hidden;
      back.IsHitTestVisible=to;rear=to;
   };
   Action<bool> wipe=on=>{
      double x=area.ActualWidth,y=area.ActualHeight;
      Rect end=new Rect(0,0,on?x:0,y);
      if(on&&over&&!opt.Reduced&&x>0&&active!=n)
       clip.BeginAnimation(RectangleGeometry.RectProperty,new RectAnimation(new Rect(0,0,0,y),end,TimeSpan.FromMilliseconds(330)));
      else{clip.BeginAnimation(RectangleGeometry.RectProperty,null);clip.Rect=end;}
   };
   var timer=Delay(450,delegate{if(over&&IsVisible)flip(true);});
   refresh=delegate{
      bool live=active==n&&!paused;backPicture.Background=active<0?graded.Background:photo.Background;
      edge.BorderBrush=B(live?tone[n]:"#25FFFFFF");edge.BorderThickness=new Thickness(live?2:1);
      main.Content=active==n?"关闭滤镜":"开启滤镜";check.Visibility=live?Visibility.Visible:Visibility.Hidden;
      wipe(over&&active<0);
   };
   area.SizeChanged+=delegate{
     bool small=area.ActualHeight<240;
     title.Visibility=small?Visibility.Collapsed:Visibility.Visible;
     foot.Visibility=small?Visibility.Collapsed:Visibility.Visible;
     wipe(over&&active<0);
   };
   Action stop=delegate{timer.Stop();over=false;seq++;anim.Content=null;rear=false;back.Visibility=Visibility.Hidden;face.Opacity=1;zoom.BeginAnimation(ScaleTransform.ScaleXProperty,null);zoom.BeginAnimation(ScaleTransform.ScaleYProperty,null);wipe(false);};
   halt.Add(stop);
   area.MouseEnter+=delegate{
      over=true;wipe(active<0);Panel.SetZIndex(area,3);
      if(!opt.Reduced){Animate(zoom,ScaleTransform.ScaleXProperty,1.035,180);Animate(zoom,ScaleTransform.ScaleYProperty,1.035,180);}
      Later(timer);
   };
   area.MouseLeave+=delegate{
      over=false;timer.Stop();Panel.SetZIndex(area,0);flip(false);wipe(false);
      Animate(zoom,ScaleTransform.ScaleXProperty,1,opt.Reduced?0:160);Animate(zoom,ScaleTransform.ScaleYProperty,1,opt.Reduced?0:160);
   };
   area.MouseLeftButtonUp+=delegate(object s,MouseButtonEventArgs e){if(!e.Handled){e.Handled=true;Toggle(n);}};
   area.PreviewMouseRightButtonDown+=delegate(object s,MouseButtonEventArgs e){e.Handled=true;Safe(()=>Edit(n));};
   return area;
 }
 static Viewport3D Turn(Grid front,Grid back,bool forward,Action done){
   double h=front.ActualHeight/Math.Max(1,front.ActualWidth);
   var viewport=new Viewport3D{Camera=new PerspectiveCamera(new Point3D(0,0,4.4),new Vector3D(0,0,-1),new Vector3D(0,1,0),25.6),ClipToBounds=false};
   var rot=new AxisAngleRotation3D(new Vector3D(0,1,0),0);
   var group=new Model3DGroup{Transform=new RotateTransform3D(rot)};
   foreach(int sign in new[]{1,-1}){
      var grid=sign==1?front:back;
      var bmp=new RenderTargetBitmap(Math.Max(1,(int)grid.ActualWidth),Math.Max(1,(int)grid.ActualHeight),96,96,PixelFormats.Pbgra32);
      bmp.Render(grid);bmp.Freeze();
      var mesh=new MeshGeometry3D{Positions=new Point3DCollection{new Point3D(-sign,h,0),new Point3D(-sign,-h,0),new Point3D(sign,-h,0),new Point3D(sign,h,0)},TextureCoordinates=new PointCollection{new Point(0,0),new Point(0,1),new Point(1,1),new Point(1,0)},TriangleIndices=new Int32Collection{0,1,2,0,2,3}};
      group.Children.Add(new GeometryModel3D(mesh,new EmissiveMaterial(new ImageBrush(bmp))));
   }
   viewport.Children.Add(new ModelVisual3D{Content=group});
   var move=new DoubleAnimation(forward?0:180,forward?180:0,TimeSpan.FromMilliseconds(235)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
   move.Completed+=delegate{done();};rot.BeginAnimation(AxisAngleRotation3D.AngleProperty,move);
   return viewport;
 }
}
}
