using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Deck.Desktop;

// Notched, bevelled frame drawn with whole rectangles so it stays sharp like game UI.
public sealed class PixelFrame : Decorator
{
    private const double U=2;
    private static DependencyProperty Brush(string name)=>DependencyProperty.Register(name,typeof(Brush),typeof(PixelFrame),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FillProperty=Brush(nameof(Fill));
    public static readonly DependencyProperty OutlineProperty=Brush(nameof(Outline));
    public static readonly DependencyProperty EdgeProperty=Brush(nameof(Edge));
    public static readonly DependencyProperty LightProperty=Brush(nameof(Light));
    public static readonly DependencyProperty ShadeProperty=Brush(nameof(Shade));
    public static readonly DependencyProperty GlowProperty=Brush(nameof(Glow));
    public static readonly DependencyProperty BandProperty=DependencyProperty.Register(nameof(Band),typeof(double),typeof(PixelFrame),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsMeasure|FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty PaddingProperty=DependencyProperty.Register(nameof(Padding),typeof(Thickness),typeof(PixelFrame),new FrameworkPropertyMetadata(new Thickness(),FrameworkPropertyMetadataOptions.AffectsMeasure));
    public Brush? Fill { get=>(Brush?)GetValue(FillProperty); set=>SetValue(FillProperty,value); }
    public Brush? Outline { get=>(Brush?)GetValue(OutlineProperty); set=>SetValue(OutlineProperty,value); }
    public Brush? Edge { get=>(Brush?)GetValue(EdgeProperty); set=>SetValue(EdgeProperty,value); }
    public Brush? Light { get=>(Brush?)GetValue(LightProperty); set=>SetValue(LightProperty,value); }
    public Brush? Shade { get=>(Brush?)GetValue(ShadeProperty); set=>SetValue(ShadeProperty,value); }
    public Brush? Glow { get=>(Brush?)GetValue(GlowProperty); set=>SetValue(GlowProperty,value); }
    public double Band { get=>(double)GetValue(BandProperty); set=>SetValue(BandProperty,value); }
    public Thickness Padding { get=>(Thickness)GetValue(PaddingProperty); set=>SetValue(PaddingProperty,value); }
    public PixelFrame() { SnapsToDevicePixels=true; UseLayoutRounding=true; RenderOptions.SetEdgeMode(this,EdgeMode.Aliased); }
    private double Inset=>U+(Band>0?Band+U:0);
    protected override Size MeasureOverride(Size available)
    {
        double x=Inset*2+Padding.Left+Padding.Right,y=Inset*2+Padding.Top+Padding.Bottom;
        if(Child==null)return new Size(x,y);
        Child.Measure(new Size(Math.Max(0,available.Width-x),Math.Max(0,available.Height-y)));
        return new Size(Child.DesiredSize.Width+x,Child.DesiredSize.Height+y);
    }
    protected override Size ArrangeOverride(Size size)
    {
        Child?.Arrange(new Rect(Inset+Padding.Left,Inset+Padding.Top,Math.Max(0,size.Width-Inset*2-Padding.Left-Padding.Right),Math.Max(0,size.Height-Inset*2-Padding.Top-Padding.Bottom)));
        return size;
    }
    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,h=ActualHeight;
        if(w<U*4 || h<U*4)return;
        void Box(Brush? b,double x,double y,double bw,double bh) { if(b!=null && bw>0 && bh>0)dc.DrawRectangle(b,null,new Rect(x,y,bw,bh)); }
        Box(Outline,U,0,w-U*2,h); Box(Outline,0,U,w,h-U*2);
        if(Band>0)
        {
            Box(Edge,U,U,w-U*2,h-U*2);
            Box(Light,U,U,w-U*2,U); Box(Light,U,U,U,h-U*2);
            Box(Shade,U,h-U*2,w-U*2,U); Box(Shade,w-U*2,U,U,h-U*2);
            Box(Outline,U+Band,U+Band,w-2*(U+Band),h-2*(U+Band));
        }
        double i=Inset;
        Box(Fill,i,i,w-i*2,h-i*2);
        Box(Glow,i,i,w-i*2,h-i*2);
        if(Band>0)return;
        Box(Light,i,i,w-i*2,U); Box(Shade,i,h-i-U,w-i*2,U);
    }
}

// Original 12x12 sprites. Each character is one pixel; "f" follows the text color.
public sealed class PixelIcon : FrameworkElement
{
    public static readonly DependencyProperty KindProperty=DependencyProperty.Register(nameof(Kind),typeof(string),typeof(PixelIcon),new FrameworkPropertyMetadata("",FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ScaleProperty=DependencyProperty.Register(nameof(Scale),typeof(double),typeof(PixelIcon),new FrameworkPropertyMetadata(1d,FrameworkPropertyMetadataOptions.AffectsMeasure|FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ForegroundProperty=TextElement.ForegroundProperty.AddOwner(typeof(PixelIcon),new FrameworkPropertyMetadata(Brushes.White,FrameworkPropertyMetadataOptions.Inherits|FrameworkPropertyMetadataOptions.AffectsRender));
    public string Kind { get=>(string)GetValue(KindProperty); set=>SetValue(KindProperty,value); }
    public double Scale { get=>(double)GetValue(ScaleProperty); set=>SetValue(ScaleProperty,value); }
    public Brush Foreground { get=>(Brush)GetValue(ForegroundProperty); set=>SetValue(ForegroundProperty,value); }
    public PixelIcon() { SnapsToDevicePixels=true; UseLayoutRounding=true; VerticalAlignment=VerticalAlignment.Center; HorizontalAlignment=HorizontalAlignment.Center; RenderOptions.SetEdgeMode(this,EdgeMode.Aliased); }
    protected override Size MeasureOverride(Size _)=>new(12*Scale,12*Scale);
    protected override void OnRender(DrawingContext dc)
    {
        if(!Sprites.TryGetValue(Kind,out var rows))return;
        for(int y=0;y<rows.Length;y++)
            for(int x=0;x<rows[y].Length;x++)
            {
                char c=rows[y][x]; int run=1;
                while(x+run<rows[y].Length && rows[y][x+run]==c)run++;
                var brush=c=='f'?Foreground:Ink.GetValueOrDefault(c);
                if(brush!=null)dc.DrawRectangle(brush,null,new Rect(x*Scale,y*Scale,run*Scale,Scale));
                x+=run-1;
            }
    }
    private static Brush Solid(string hex) { var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }
    private static readonly Dictionary<char,Brush> Ink=new()
    {
        ['k']=Solid("#1A0B10"),['w']=Solid("#FFF6EC"),['y']=Solid("#FFD24A"),['o']=Solid("#E08A1E"),['g']=Solid("#6FDC8C"),['G']=Solid("#2E8B57"),
        ['b']=Solid("#7FB8F0"),['B']=Solid("#3B6CB0"),['p']=Solid("#C79BF2"),['P']=Solid("#7A48B8"),['r']=Solid("#F0606E"),['R']=Solid("#A62E40"),
        ['s']=Solid("#C9C3D0"),['S']=Solid("#77707F"),['c']=Solid("#8AF0E2"),['n']=Solid("#A8734C")
    };
    private static string[] S(string art)=>art.Split('/');
    internal static readonly Dictionary<string,string[]> Sprites=new()
    {
        ["gem"]=S(".....kk...../....kwck..../...kwcgbk.../..kwccgbbk../.kwcccgbbBk./kwccccgbbBBk/kpppppPPBBBk/.kpppPPPBBk./..kppPPPPk../...kpPPPk.../....kpPk..../.....kk....."),
        ["bolt"]=S("......kkkk../.....kyyok../....kyyok.../...kyyok..../..kyyykkkk../.kyyyyyyok../.kkkkyyok.../....kyok..../...kyok...../...kok....../...kk......./............"),
        ["power"]=S("............/..ff......../..ffff....../..ffffff..../..ffffffff../..ffffffff../..ffffffff../..ffffffff../..ffffff..../..ffff....../..ff......../............"),
        ["stop"]=S("............/............/..ffffffff../..ffffffff../..ffffffff../..ffffffff../..ffffffff../..ffffffff../..ffffffff../..ffffffff../............/............"),
        ["sound"]=S("............/.....f...f../....ff....f./.fffff.f..f./.fffff..f..f/.fffff..f..f/.fffff..f..f/.fffff..f..f/.fffff.f..f./....ff....f./.....f...f../............"),
        ["mute"]=S("............/.....f....../....ff....../.fffff.r...r/.fffff..r.r./.fffff...r../.fffff...r../.fffff..r.r./.fffff.r...r/....ff....../.....f....../............"),
        ["reload"]=S("............/...ffff..f../..ff..ff.ff./.ff....ffff./.f......fff./.f.....ffff./.f........../.f........f./.ff......ff./..ff....ff../...ffffff.../............"),
        ["expand"]=S("............/.ffff..ffff./.ff......ff./.f.f....f.f./.f........f./............/............/.f........f./.f.f....f.f./.ff......ff./.ffff..ffff./............"),
        ["shrink"]=S("............/....f..f..../....f..f..../..f.f..f.f../...ff..ff.../.ffff..ffff./.ffff..ffff./...ff..ff.../..f.f..f.f../....f..f..../....f..f..../............"),
        ["game"]=S("............/............/..kkkkkkkk../.kpppppppPk./kppkppppypPk/kpkkkpppppPk/kppkppprppPk/kpppPPPPppPk/kppPkkkkPpPk/kpPk....kPPk/.kk......kk./............"),
        ["spark"]=S(".....kk...../....kyyk..../....kyyk..../...kywwyk.../.kkywwwwykk./kyywwwwwwyyk/kyowwwwwwoyk/.kkywwwwokk./...kywwok.../....kyok..../....kyok..../.....kk....."),
        ["team"]=S("............/..kkk..kkk../.kgggkkbbbk./.kgGgkkbBbk./.kgggkkbbbk./..kkk..kkk../.kgggkkbbbk./kgggggkbbbbk/kgGGGgkbBBbk/kgggggkbbbbk/kkkkkkkkkkkk/............"),
        ["chart"]=S("............/.........kk./........kggk/........kgGk/.....kk.kgGk/....kyykkgGk/....kyokkgGk/.kkkkyokkgGk/krrkkyokkgGk/krRkkyokkgGk/krRkkyokkgGk/kkkkkkkkkkkk"),
        ["scroll"]=S("............/.kkkkkkkkk../knwwwwwwwwk./knwkkkkkwwk./.kwwwwwwwwk./.kwkkkkkwwk./.kwwwwwwwwk./.kwkkkkwwwk./.kwwwwwwkkkk/.kwwwwwknnnk/..kkkkkkkkk./............"),
        ["gear"]=S("....kkkk..../.kk.kssk.kk./kssksssskssk/kssssssssssk/.kssSkkSssk./kssskkkksssk/kssskkkksssk/.kssSkkSssk./kssssssssssk/kssksssskssk/.kk.kssk.kk./....kkkk...."),
        ["moon"]=S("....kkkk..../..kkyyyk..../.kyyyk....../.kyyk......./kyyk......../kyyk......../kyyk......../kyyyk.....k./.kyyyk...kyk/.kyyyykkkyk./..kkyyyyyk../....kkkkk..."),
        ["door"]=S("..kkkkkkkk../..knnnnnnk../..knkkkknk../..knknnknk../..knknnknk../..knkkkknk../..knnnnynk../..knnnnnnk../..knkkkknk../..knnnnnnk../.kkkkkkkkkk./............"),
        ["key"]=S("............/..kkkk....../.kyyyyk...../kyykkyyk..../kyk..kyykkkk/kyk..kyyyyyk/kyykkyykokok/.kyyyyk.k.k./..kkkk....../............/............/............"),
        ["clock"]=S("...kkkkkk.../..kwwwwwwk../.kwwwkkwwwk./kwwwwkkwwwwk/kwwwwkkwwwwk/kwwwwkkkkwwk/kwwwwkkkkwwk/kwwwwwwwwwwk/kwwwwwwwwwwk/.kwwwwwwwwk./..kwwwwwwk../...kkkkkk..."),
        ["chip"]=S("..k..kk..k../..k..kk..k../kkkkkkkkkkkk/..kggggggk../kkkgGGGGgkkk/..kgGccGgk../..kgGccGgk../kkkgGGGGgkkk/..kggggggk../kkkkkkkkkkkk/..k..kk..k../..k..kk..k.."),
        ["plug"]=S("...kk..kk.../...ks..sk.../...ks..sk.../..kkkkkkkk../..kggggggk../..kgGGGGgk../..kgGGGGgk../...kgGGgk.../....kkkk..../.....kk...../.....kkkk.../........kk.."),
        ["menu"]=S("............/............/.ffffffffff./.ffffffffff./............/.ffffffffff./.ffffffffff./............/.ffffffffff./.ffffffffff./............/............"),
        ["back"]=S("............/....ff....../...fff....../..ffff....../.fffffffffff/ffffffffffff/ffffffffffff/.fffffffffff/..ffff....../...fff....../....ff....../............"),
        ["grid"]=S("............/.fffff.fffff/.fffff.fffff/.fffff.fffff/.fffff.fffff/............/.fffff.fffff/.fffff.fffff/.fffff.fffff/.fffff.fffff/............/............"),
        ["main"]=S("............/.fffffff.fff/.fffffff.fff/.fffffff..../.fffffff.fff/.fffffff.fff/.fffffff..../.fffffff.fff/.fffffff.fff/............/............/............"),
        ["cinema"]=S("............/.fffffffffff/.fffffffffff/.fffffffffff/.fffffffffff/.fffffffffff/............/.fff.fff.fff/.fff.fff.fff/.fff.fff.fff/............/............"),
        ["cols"]=S("............/.ff.ff.ff.ff/.ff.ff.ff.ff/.ff.ff.ff.ff/.ff.ff.ff.ff/.ff.ff.ff.ff/.ff.ff.ff.ff/.ff.ff.ff.ff/.ff.ff.ff.ff/.ff.ff.ff.ff/............/............"),
        ["rows"]=S("............/.fffffffffff/.fffffffffff/............/.fffffffffff/.fffffffffff/............/.fffffffffff/.fffffffffff/............/.fffffffffff/.fffffffffff"),
        ["focus"]=S("............/.fffffffffff/.f.........f/.f.fffffff.f/.f.fffffff.f/.f.fffffff.f/.f.fffffff.f/.f.fffffff.f/.f.........f/.fffffffffff/............/............"),
        ["adjust"]=S("............/............/...f....f.../..ff....ff../.ffffffffff./ffffffffffff/ffffffffffff/.ffffffffff./..ff....ff../...f....f.../............/............"),
        ["panel"]=S("............/.fffffffffff/.f.....fffff/.f.....fffff/.f.....fffff/.f.....fffff/.f.....fffff/.f.....fffff/.f.....fffff/.fffffffffff/............/............"),
        ["dot"]=S("............/............/............/....ffff..../...ffffff.../...ffffff.../...ffffff.../...ffffff.../....ffff..../............/............/............")
    };
    public static StackPanel Label(string kind,string text,double scale=1)
    {
        var panel=new StackPanel { Orientation=Orientation.Horizontal };
        panel.Children.Add(new PixelIcon { Kind=kind,Scale=scale });
        if(text!="")panel.Children.Add(new TextBlock { Text=text,Margin=new Thickness(7,0,0,0),VerticalAlignment=VerticalAlignment.Center });
        return panel;
    }
}

internal static class TitleBar
{
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    // Windows 11 colors; older versions ignore the call and keep the default title bar.
    public static void Paint(Window window,Color back,Color text)
    {
        var handle=new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if(handle==IntPtr.Zero)return;
        int b=back.R|back.G<<8|back.B<<16,t=text.R|text.G<<8|text.B<<16;
        _=DwmSetWindowAttribute(handle,35,ref b,4); _=DwmSetWindowAttribute(handle,36,ref t,4);
    }
}
