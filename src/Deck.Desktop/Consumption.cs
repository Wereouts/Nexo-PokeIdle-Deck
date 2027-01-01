using Deck.Core;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Deck.Desktop;

public partial class MainWindow
{
    private List<ResourceSample> history=[];
    private DateTimeOffset chartRead=DateTimeOffset.MinValue;
    private int chartGeneration;
    private readonly TimeSpan[] periods=[TimeSpan.FromMinutes(5),TimeSpan.FromMinutes(30),TimeSpan.FromHours(1),TimeSpan.FromHours(6),TimeSpan.FromHours(24),TimeSpan.FromDays(7)];
    private readonly List<UIElement> hover=[];
    private const double ChartLeft=84,ChartTop=10,ChartBottom=26,Step=4;
    private double chartMax=1;

    private async Task RefreshChart()
    {
        int g=++chartGeneration; var index=Math.Clamp(PeriodChoice.SelectedIndex,0,periods.Length-1); chartRead=DateTimeOffset.UtcNow;
        try { var data=await Task.Run(()=>Model.Store.History(periods[index])); if(g!=chartGeneration || exiting)return; history=data; DrawChart(); } catch(Exception e) { Model.Status="Histórico indisponível: "+e.GetType().Name; }
    }
    private double ChartX(DateTimeOffset at)=>ChartLeft+(at-history[0].At).TotalSeconds/Math.Max(1,(history[^1].At-history[0].At).TotalSeconds)*Math.Max(1,Chart.ActualWidth-ChartLeft-10);
    private double ChartY(double mb)=>ChartTop+(1-mb/chartMax)*(Chart.Height-ChartTop-ChartBottom);
    private TextBlock ChartText(string text,double left,double top,string color="Muted")
    {
        var t=new TextBlock { Text=text }; t.SetResourceReference(TextBlock.ForegroundProperty,color);
        Canvas.SetLeft(t,left); Canvas.SetTop(t,top); Chart.Children.Add(t); return t;
    }
    private void DrawChart()
    {
        Chart.Children.Clear(); hover.Clear();
        if(Chart.ActualWidth<120)return;
        if(history.Count<2) { ChartText("Juntando medições. O gráfico aparece em cerca de um minuto.",12,90,"Fg"); ChartSummary.Text=""; return; }
        double top=history.Max(s=>s.PrivateMb),unit=Math.Pow(10,Math.Floor(Math.Log10(Math.Max(1,top/3))));
        double step=new[]{1d,2,2.5,5,10}.Select(m=>m*unit).First(v=>v*3>=top);
        chartMax=step*3;
        for(int i=0;i<=3;i++)
        {
            double y=Math.Round(ChartY(step*i));
            var grid=new Rectangle { Width=Chart.ActualWidth-ChartLeft,Height=2 }; grid.SetResourceReference(Shape.FillProperty,"Input");
            Canvas.SetLeft(grid,ChartLeft); Canvas.SetTop(grid,y); Chart.Children.Add(grid);
            var label=ChartText($"{step*i:0.#} MB",0,y-11); label.Width=ChartLeft-8; label.TextAlignment=TextAlignment.Right;
        }
        // Columns on a 4 px grid give the stepped look; gaps stay empty while the deck was closed.
        var area=new StreamGeometry(); var edge=new StreamGeometry(); double floor=Math.Round(ChartY(0));
        var gap=TimeSpan.FromSeconds(Math.Max(150,periods[Math.Max(0,PeriodChoice.SelectedIndex)].TotalSeconds/720*3));
        using(var a=area.Open()) using(var e=edge.Open())
        {
            void Box(StreamGeometryContext c,double x,double y,double h) { c.BeginFigure(new Point(x,y),true,true); c.PolyLineTo([new Point(x+Step,y),new Point(x+Step,y+h),new Point(x,y+h)],false,false); }
            double begin=history[0].At.ToUnixTimeMilliseconds(),span=Math.Max(1,history[^1].At.ToUnixTimeMilliseconds()-begin),width=Chart.ActualWidth-ChartLeft-10; int k=0;
            for(double x=ChartLeft;x<ChartLeft+width;x+=Step)
            {
                double at=begin+(x-ChartLeft)/width*span;
                while(k<history.Count-2 && history[k+1].At.ToUnixTimeMilliseconds()<at)k++;
                var (p,n)=(history[k],history[k+1]);
                if(n.At-p.At>gap)continue;
                double ratio=Math.Clamp((at-p.At.ToUnixTimeMilliseconds())/Math.Max(1,(n.At-p.At).TotalMilliseconds),0,1);
                double y=Math.Round(ChartY(p.PrivateMb+(n.PrivateMb-p.PrivateMb)*ratio)/2)*2;
                Box(a,x,y,floor-y); Box(e,x,y,Step);
            }
        }
        foreach(var (shape,opacity) in new[]{(area,.25),(edge,1d)})
        {
            shape.Freeze(); var path=new System.Windows.Shapes.Path { Data=shape,Opacity=opacity,IsHitTestVisible=false }; path.SetResourceReference(Shape.FillProperty,"Accent");
            RenderOptions.SetEdgeMode(path,EdgeMode.Aliased); Chart.Children.Add(path);
        }
        string format=history[^1].At-history[0].At>TimeSpan.FromHours(20)?"dd/MM HH:mm":"HH:mm";
        ChartText(history[0].At.LocalDateTime.ToString(format),ChartLeft,Chart.Height-22);
        var last=ChartText(history[^1].At.LocalDateTime.ToString(format),0,Chart.Height-22); last.Width=Chart.ActualWidth-10; last.TextAlignment=TextAlignment.Right;
        ChartSummary.Text=$"Menor {history.Min(s=>s.PrivateMb):F0} MB · média {history.Average(s=>s.PrivateMb):F0} MB · maior {top:F0} MB";
    }
    private void ChartHover(object sender,MouseEventArgs e)
    {
        ChartLeave(sender,e);
        if(history.Count<2 || Chart.ActualWidth<120)return;
        double x=e.GetPosition(Chart).X; if(x<ChartLeft)return;
        var s=history.MinBy(h=>Math.Abs(ChartX(h.At)-x))!; double at=ChartX(s.At);
        var line=new Rectangle { Width=2,Height=Chart.Height-ChartTop-ChartBottom,IsHitTestVisible=false }; line.SetResourceReference(Shape.FillProperty,"Muted");
        Canvas.SetLeft(line,at); Canvas.SetTop(line,ChartTop);
        var tip=new PixelFrame { Style=(Style)FindResource("Chip"),IsHitTestVisible=false,Child=new TextBlock { Text=$"{s.At.LocalDateTime:dd/MM HH:mm} · {s.PrivateMb:F0} MB" } }; tip.SetResourceReference(PixelFrame.OutlineProperty,"Accent");
        tip.Measure(new Size(300,60)); Canvas.SetLeft(tip,Math.Min(at+6,Chart.ActualWidth-tip.DesiredSize.Width-4)); Canvas.SetTop(tip,ChartTop);
        foreach(UIElement item in new UIElement[]{line,tip}) { hover.Add(item); Chart.Children.Add(item); }
    }
    private void ChartLeave(object sender,MouseEventArgs e) { foreach(var item in hover)Chart.Children.Remove(item); hover.Clear(); }
}
