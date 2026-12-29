using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Runtime.Serialization.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows;
using Path=System.IO.Path;
namespace LightSteps{
public class Profile{
 public string Name;
 public int[][] Values;
 public static Profile Create(string name){
  return new Profile{Name=name,Values=Enumerable.Range(0,4).Select(Curves.Defaults).ToArray()};
 }
 public Profile Clone(string name){return new Profile{Name=name,Values=Values.Select(a=>(int[])a.Clone()).ToArray()};}
 public void Validate(){
   if(string.IsNullOrWhiteSpace(Name)||Name.Length>28||Name.Any(char.IsControl)||Values==null||Values.Length!=4)throw new InvalidDataException("配置格式不正确");
   foreach(var row in Values){
     if(row==null||row.Length!=10)throw new InvalidDataException("参数数量不正确");
     for(int i=0;i<10;i++)if(row[i]<(i==0?0:-100)||row[i]>100)throw new InvalidDataException("参数超出范围");
   }
 }
}
public class Options{
 public List<Profile> Groups=new List<Profile>{Profile.Create("默认配置")};
 public int Index;
 public string Screen="";
 public bool Reduced,Pause,Mute;
 public int[] Volume=Curves.Points("38,28");
 public int[] Hot=Curves.Points("117,118,119,120,121");
 public bool[] Custom=new bool[4];
 public string[] Sounds={"",""};
 // Curve revision of the built-in group. Files written before 4.1 have no such key.
 public int Revision=Curves.Revision;
 public void Validate(){
    if(Groups==null||Groups.Count<1||Groups.Count>100||Index<0||Index>=Groups.Count||Hot==null||Hot.Length!=5||
       Hot.Distinct().Count()!=5||Hot.Any(k=>k<1||k>=2048||k%256==0)||Volume==null||Volume.Length!=2||Volume.Any(v=>v<0||v>100)||
       Sounds==null||Sounds.Length!=2||Sounds.Any(v=>v!=""&&v!=".mp3"&&v!=".wav")||Custom==null||Custom.Length!=4)throw new InvalidDataException();
    foreach(var x in Groups)x.Validate();
    Groups[0].Name="默认配置";
 }
}
static class Store{
 public static string Base=AppDomain.CurrentDomain.BaseDirectory;
 public static string Local(string name){return Path.Combine(Base,"Config",name);}
 public static string Asset(string name){return Path.Combine(Base,"Resources",name);}
 public static T Read<T>(string path){
   using(var stream=File.OpenRead(path)){
    if(stream.Length>1024*1024)throw new InvalidDataException("配置文件过大");
    return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
   }
 }
 public static void Save<T>(string path,T obj,bool backup=false){
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   string tmp=Path.Combine(Path.GetDirectoryName(path),Path.GetRandomFileName());
   try{
     using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
       new DataContractJsonSerializer(typeof(T)).WriteObject(stream,obj);
       stream.Flush();
     }
     if(File.Exists(path))File.Replace(tmp,path,backup?path+".bak":null,true);
     else File.Move(tmp,path);
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public static Options Load(out string msg){
    msg="";
    foreach(var suffix in new[]{"",".bak"}){
      var path=Local("settings.json")+suffix;
      if(!File.Exists(path))continue;
      try{
        var cfg=Read<Options>(path);cfg.Validate();
        if(suffix==".bak"){Save(Local("settings.json"),cfg);msg="已从备份恢复配置";}
        if(cfg.Revision<Curves.Revision||!File.ReadAllText(path).Contains("\"Revision\"")){
          cfg.Groups[0]=Profile.Create("默认配置");cfg.Revision=Curves.Revision;
          Save(Local("settings.json"),cfg,true);
          msg="已按 4.1 曲线更新默认配置，自建配置组未改动";
        }
        return cfg;
      }catch{msg="配置损坏，已载入默认值";}
    }
    return new Options();
 }
 public static void Persist(Journal j){
    var path=Local("display.json");
    if(j==null)File.Delete(path);else Save(path,j);
 }
 public static string ImageFile(Options o,int i){
    string path=Local("card"+i+".png");
    return o.Custom[i]&&File.Exists(path)?path:Asset("Cards/"+i+".png");
 }
}
static class Pixels{
 public static BitmapSource Read(string path,int width){
   using(var s=File.OpenRead(path)){
      if(s.Length>64*1024*1024)throw new Exception("图片上限为 64 MB");
      var frame=BitmapFrame.Create(s,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
      int w=frame.PixelWidth,h=frame.PixelHeight;
      if(w<64||h<64||(long)w*h>36000000)throw new Exception("图片尺寸不合适");
      s.Position=0;
      var b=new BitmapImage();
      b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.StreamSource=s;
      b.DecodePixelWidth=Math.Min(w,Math.Min(width,(int)Math.Max(1,1.0*width*1.55*w/h)));
      b.EndInit();b.Freeze();
      var v=new FormatConvertedBitmap(b,PixelFormats.Bgra32,null,0);v.Freeze();return v;
   }
 }
 public static BitmapSource Grade(BitmapSource src,int mode,int[] p){
    var table=Curves.Table(mode,p);
    var bytes=new byte[768];
    for(int i=0;i<768;i++)bytes[i]=(byte)Math.Round(table[i]);
    int w=src.PixelWidth,h=src.PixelHeight;
    var pix=new byte[w*h*4];src.CopyPixels(pix,w*4,0);
    for(int i=0;i<pix.Length;i+=4){pix[i]=bytes[pix[i]+512];pix[i+1]=bytes[pix[i+1]+256];pix[i+2]=bytes[pix[i+2]];}
    var b=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pix,w*4);b.Freeze();return b;
 }
 public static void Png(BitmapSource b,string path){
    var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(b));using(var s=File.Create(path))e.Save(s);
 }
}
class AudioPair{
 readonly MediaPlayer[] players=new MediaPlayer[2];
 readonly System.Media.SoundPlayer[] pcm=new System.Media.SoundPlayer[2];
 readonly Options o;
 readonly Action<string> warn;
 public AudioPair(Options opt,Action<string> error){
    o=opt;warn=error;
    for(int i=0;i<2;i++)Load(i);
 }
 void Release(int i){
    if(players[i]!=null){players[i].Close();players[i]=null;}
    if(pcm[i]!=null){pcm[i].Stop();pcm[i].Stream.Dispose();pcm[i].Dispose();pcm[i]=null;}
 }
 public void Load(int i){
   Release(i);
   string f=Store.Local("audio"+i+o.Sounds[i]);
   if(o.Sounds[i]==""||!File.Exists(f)){
      f=Store.Asset("Audio/"+(i==0?"on":"off")+".wav");
      byte[] data=File.ReadAllBytes(f);
      if(data.Length<44||BitConverter.ToInt16(data,20)!=1||BitConverter.ToInt16(data,34)!=16||BitConverter.ToInt32(data,36)!=0x61746164)throw new InvalidDataException("内置提示音格式异常");
      for(int k=44;k+1<data.Length;k+=2){
        short sample=(short)(BitConverter.ToInt16(data,k)*o.Volume[i]/100);
        data[k]=(byte)sample;data[k+1]=(byte)(sample>>8);
      }
      pcm[i]=new System.Media.SoundPlayer(new MemoryStream(data,false));pcm[i].Load();
   }else{
      var mp=players[i]=new MediaPlayer();
      mp.MediaFailed+=delegate{warn("音效读取失败，可在设置中换用 WAV 或 MP3");};
      mp.Open(new Uri(f,UriKind.Absolute));
   }
 }
 public void Play(int i,bool preview=false){
    if(o.Mute&&!preview)return;
    Stop();if(o.Volume[i]==0)return;
    if(pcm[i]!=null)pcm[i].Play();
    else if(players[i]!=null){var p=players[i];p.Volume=o.Volume[i]/100.0;p.Position=TimeSpan.Zero;p.Play();}
 }
 public void Stop(){for(int i=0;i<2;i++){if(players[i]!=null)players[i].Stop();if(pcm[i]!=null)pcm[i].Stop();}}
 public void Close(){Release(0);Release(1);}
}
}
