using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;

namespace LightSteps {
static class Curves {
    public static readonly string[] Names = {"高亮", "地堡", "浓雾", "暖调"};
    // Bumped whenever the built-in curves change. Older settings files reset the default group once.
    public const int Revision = 41;
    public static int[] Points(string values){
        return Array.ConvertAll(values.Split(','), Int32.Parse);
    }
    public static readonly int[] Scale=Points("0,4,8,12,16,24,32,48,64,96,128,144,160,176,192,208,224,240,255");
    static readonly int[] X = Points("0,2,4,8,12,16,24,32,40,48,64,80,96,112,128,144,160,176,192,208,224,240,255");
    // 4.1 curves were fitted on 2560x1440 SDR gameplay captures (outdoor, dark interiors, dense fog) against a perceptual
    // lightness model of an SDR monitor with ambient reflection. Values are the full-strength curve; the defaults
    // run at 90 %. These are empirical approximations, not shader settings.
    static readonly int[][][] Y = {
        // Highlight: lift shadows and lower mids, keep 55 % of the slope above 200 so skies keep texture.
        new int[][] { Points("0,2,5,10,17,26,44,62,81,96,115,130,143,154,165,176,188,205,221,231,239,247,255") },
        // Bunker: steep toe for unlit interiors, compressed highlights so doorways stay readable.
        new int[][] { Points("0,6,13,26,40,53,80,104,120,133,149,161,172,181,189,197,206,214,222,230,238,247,255") },
        // Fog: spread the 96-208 band where mid-distance mist sits; shadows stay at or above 80 % of the source.
        new int[][] { Points("0,2,3,6,9,12,19,25,32,38,50,65,80,107,136,153,169,191,212,226,238,247,255") },
        // Warm: lift shadows close to Highlight but keep the mids softer, small warm offset (about +4 red / -4 blue at mid grey).
        new int[][] {
            Points("0,2,5,11,18,25,42,58,75,89,108,128,140,150,161,172,185,204,223,233,240,248,255"),
            Points("0,2,5,10,17,24,40,56,72,86,104,124,135,145,156,167,180,200,219,230,238,247,255"),
            Points("0,2,5,9,16,23,38,54,69,83,100,120,130,140,151,162,175,196,215,227,236,246,255")
        }
    };
    internal static double Map(int mode,int i,int strength,int channel) {
        var values=Y[mode][Y[mode].Length==1?0:channel];
        int j=1;
        while(X[j]<i) j++;
        double t=(double)(i-X[j-1])/(X[j]-X[j-1]);
        return i+(values[j-1]*(1-t)+values[j]*t-i)*strength/100.0;
    }
    public static int[] Defaults(int m) {
        // Strength, toe, shadow, middle, highlight protection, contrast, warmth and RGB.
        return Points(new[]{"90,0,0,0,0,0,0,0,0,0","90,0,0,0,0,0,0,0,0,0","90,0,0,0,0,0,0,0,0,0","90,0,0,0,0,0,0,0,0,0"}[m]);
    }
    public static double[] Table(int m,int[] p) {
        var a=new double[768];
        for(int c=0;c<3;c++){
            double prev=0;
            for(int i=0;i<256;i++){
                double t=i/255.0, lift=Map(m,i,100,c)-i;
                double low=i/13.0,shadow=i/43.0;
                double adjust=p[1]*.30*low*Math.Exp(1-low)+p[2]*.42*shadow*Math.Exp(1-shadow)
                    +4*t*(1-t)*(p[3]*.42+(t-.5)*p[5]*.96+(1-c)*p[6]*.23+p[7+c]*.35)
                    -p[4]*.32*6.75*t*t*(1-t);
                double x=i+Math.Max(-86,Math.Min(86,lift+adjust))*p[0]/100;
                x=Math.Max(i==0?0:prev+.16,Math.Min(255-(255-i)*.16,x));
                if(i==0||i==255)x=i;
                prev=a[256*c+i]=x;
            }
        }
        return a;
    }
    public static ushort[] Build(ushort[] input,int m,int[] p){
        var a=Table(m,p);var b=new ushort[768];
        for(int i=0;i<768;i++){
            int j=Math.Min(254,(int)a[i]),k=i/256*256+j;
            b[i]=(ushort)Math.Round(input[k]+(input[k+1]-input[k])*(a[i]-j));
        }
        return b;
    }
}
interface IOutput {
    string Id();
    ushort[] Read();
    bool Write(ushort[] a);
}
class MonitorOutput : IOutput {
    [DllImport("gdi32.dll", CharSet=CharSet.Unicode)] static extern IntPtr CreateDC(string driver,string name,string output,IntPtr mode);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(IntPtr dc,[Out] ushort[] values);
    [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr dc,[In] ushort[] values);
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags,out uint paths,out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags,ref uint n,[Out] byte[] paths,ref uint k,[Out] byte[] modes,IntPtr topology);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo([In,Out] byte[] packet);
    public readonly string Device;
    public MonitorOutput(string name){Device=name;}
    static byte[] Query(byte[] paths,int offset,int kind,int size) {
        var info=new byte[size];
        Buffer.BlockCopy(BitConverter.GetBytes(kind),0,info,0,4);
        Buffer.BlockCopy(BitConverter.GetBytes(size),0,info,4,4);
        Buffer.BlockCopy(paths,offset,info,8,12);
        if(DisplayConfigGetDeviceInfo(info)!=0) throw new Exception("无法确认显示模式。请改用游戏内设置。");
        return info;
    }
    public string Id() {
        uint n,k;
        if(GetDisplayConfigBufferSizes(2,out n,out k)!=0 || n==0) throw new Exception("未找到活动显示器。");
        // Active paths, DISPLAYCONFIG_PATH_INFO and DISPLAYCONFIG_MODE_INFO.
        var p=new byte[n*72]; var m=new byte[k*64];
        if(QueryDisplayConfig(2,ref n,p,ref k,m,IntPtr.Zero)!=0) throw new Exception("显示器配置有变化，请重启工具。");
        string id=null;
        for(int i=0;i<n;i++){
            var name=Query(p,i*72,1,84);
            if(System.Text.Encoding.Unicode.GetString(name,20,64).TrimEnd('\0')!=Device) continue;
            if(id!=null) throw new Exception("检测到复制屏幕，请改用单屏或扩展模式。");
            var color=Query(p,i*72+20,9,32);
            if((color[20]&2)!=0) throw new Exception("已开启 HDR 或高级颜色，请改用游戏内校准。");
            var dest=Query(p,i*72+20,2,420);
            id=BitConverter.ToString(color,8,12)+"-"+BitConverter.ToString(dest,36,8)+"-"+BitConverter.ToString(dest,100,256);
        }
        if(id==null) throw new Exception("显示器已变更，请重新启动工具。");
        return id;
    }
    public ushort[] Read() {
        var a=new ushort[768];
        IntPtr dc=CreateDC("DISPLAY",Device,null,IntPtr.Zero);
        if(dc==IntPtr.Zero) throw new Exception("无法访问显示器。");
        try {
            if(!GetDeviceGammaRamp(dc,a)) throw new Exception("驱动不支持读取显示曲线。");
            return a;
        } finally { DeleteDC(dc); }
    }
    public bool Write(ushort[] a) {
        IntPtr dc=CreateDC("DISPLAY",Device,null,IntPtr.Zero);
        if(dc==IntPtr.Zero) return false;
        try { return SetDeviceGammaRamp(dc,a); } finally { DeleteDC(dc); }
    }
}
public class Journal {
    public ushort[] Before,After,Previous;
    public string Target,Device;
}
class Session {
    readonly IOutput output;
    readonly string device;
    readonly Action<Journal> save;
    Journal j;
    public bool Active{get{return j!=null;}}
    public Session(IOutput d,string name,Action<Journal> persist){output=d;device=name;save=persist;}
    public static bool Same(ushort[] a,ushort[] b) {
        if(a==null||b==null||a.Length!=768||b.Length!=768)return false;
        for(int i=0;i<768;i++) if(Math.Abs(a[i]-b[i])>256) return false;
        return true;
    }
    void Forget(){j=null;save(null);}
    public static void Check(ushort[] a){
        if(a==null||a.Length!=768)throw new Exception("显示记录格式错误");
        for(int c=0;c<768;c+=256){
            if(a[c+255]-a[c]<30000)throw new Exception("显示曲线范围异常");
            for(int i=1;i<256;i++)if(a[c+i]<a[c+i-1])throw new Exception("检测到特殊校色，已停止控制");
        }
    }
    public bool Recoverable(Journal b){
        Check(b.Before);Check(b.After);
        if(b.Target!=output.Id()||b.Device!=device)return false;
        var a=output.Read();
        return !Same(a,b.Before)&&(Same(a,b.After)||Same(a,b.Previous));
    }
    public void Recover(Journal b){
        if(!Recoverable(b))throw new Exception("显示状态已变化，已取消还原");
        j=b;Restore();
    }
    public void Verify(){
        if(!Active)return;
        if(j.Target!=output.Id())throw new Exception("目标已更换，未写入新屏幕");
        var a=output.Read();
        if(!Same(a,j.After)&&!Same(a,j.Previous)){
            Forget();throw new Exception("外部更改了显示曲线，光阶已停止控制");
        }
    }
    public void Apply(int m,int[] p){
        Verify();
        string target=output.Id();
        if(Active&&target!=j.Target)throw new Exception("显示目标已改变");
        var a=Active?j.Before:output.Read();Check(a);
        var next=Curves.Build(a,m,p); Check(next);
        var record=new Journal{Device=device,Target=target,Before=a,Previous=Active?j.After:a,After=next};
        save(record);j=record;
        if(target!=output.Id())throw new Exception("显示目标已改变");
        bool ok=output.Write(next);
        var now=output.Read();
        if(!ok||!Same(now,next)){
            if(Same(now,j.Previous)||Same(now,next))Restore();
            else Forget();
            throw new Exception("驱动未按预期应用，已停止调色。请检查显示设置");
        }
        j.After=now;j.Previous=null;
        save(j);
    }
    public void Restore(){
        if(!Active)return;
        Verify();
        if(!output.Write(j.Before)||!Same(j.Before,output.Read()))throw new Exception("还原未通过读回检查，请重试");
        Forget();
    }
}
}



