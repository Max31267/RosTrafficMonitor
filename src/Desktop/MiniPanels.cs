using System.Windows.Interop;

namespace RTN;
sealed record MiniPanel(string Name,string Device,int Fields,string Color,double Scale);

partial class Shell
{
    readonly Dictionary<Window,Action> panels=new();
    static readonly string[] metrics=["Скорость","Трафик сегодня","За рубеж","Доля РФ","Остаток квоты","Стоимость"];
    Border PanelBuilder()
    {
        int selected=3;
        var screens=Forms.Screen.AllScreens.Select(x=>x.DeviceName).ToArray();
        int screen=Math.Clamp(o.Monitor,0,screens.Length-1);
        var name=new TextBox{Width=175,Text="Панель "+(o.Panels.Count+1),Foreground=Ink,Background=Surface};
        var fields=Line();
        for(int i=0;i<metrics.Length;i++)
        {
            int mask=1<<i;
            var box=new CheckBox{Content=metrics[i],IsChecked=(selected&mask)!=0,Margin=M(5),Foreground=Ink};
            box.Checked+=(_,_)=>selected|=mask;
            box.Unchecked+=(_,_)=>selected&=~mask;
            fields.Children.Add(box);
        }
        var ui=Stack(Text("Дополнительные виджеты",18,Ink,true),
            Text("При создании используются текущий цвет и масштаб. Перетащите панель мышью, правый щелчок закроет её.",13,Muted),
            fields,Line(name,Pick(screens,screen,i=>screen=i),Btn("Создать и открыть",()=>{
                if(selected==0||string.IsNullOrWhiteSpace(name.Text))return;
                var preset=new MiniPanel(name.Text.Trim(),screens[screen],selected,o.Tint,o.Zoom);
                o.Panels.Add(preset);o.Save();OpenMini(preset);Go(10);
            },true)));
        foreach(var preset in o.Panels)
        {
            ui.Children.Add(Line(Text(preset.Name+" · "+preset.Device),
                Btn("Открыть",()=>OpenMini(preset)),Btn("Удалить",()=>{
                    foreach(var w in panels.Keys.Where(w=>ReferenceEquals(w.Tag,preset)).ToArray())w.Close();
                    o.Panels.RemoveAll(p=>ReferenceEquals(p,preset));o.Save();Go(10);
                })));
        }
        ui.Children.Add(Btn("Закрыть дополнительные виджеты",()=>{foreach(var w in panels.Keys.ToArray())w.Close();}));
        return Card(ui);
    }

    void OpenMini(MiniPanel spec)
    {
        var stack=Stack(Text(spec.Name,16,B(spec.Color),true));
        var lines=Enumerable.Range(0,metrics.Length).Where(i=>(spec.Fields&(1<<i))!=0)
            .Select(i=>(i,label:Text("",14,Brushes.White))).ToArray();
        foreach(var line in lines)stack.Children.Add(line.label);
        var border=Card(stack);
        border.Background=B("#141D24");
        border.LayoutTransform=new ScaleTransform(spec.Scale,spec.Scale);
        var w=new Window{Tag=spec,Content=border,WindowStyle=WindowStyle.None,ShowInTaskbar=false,Topmost=o.Top,
            SizeToContent=SizeToContent.WidthAndHeight,ResizeMode=ResizeMode.NoResize,Opacity=o.Opacity,Background=border.Background};
        void Render()
        {
            if(o.HideGame && Full()){w.Hide();return;}
            if(!w.IsVisible)w.Show();
            var day=vm.S.Totals.Today;
            foreach(var (i,label) in lines)
                label.Text=metrics[i]+"   "+(i switch {
                    0=>vm.Both(vm.Rate),1=>vm.Size(day.Web.Total),2=>vm.Size(day.Abroad.Total),
                    3=>Pct(day.Index),4=>o.AllPaid?"—":$"{vm.Remaining:N2} ГБ",_=>$"{vm.Cost:N2} ₽"});
        }
        w.MouseLeftButtonDown+=(_,_)=>w.DragMove();
        w.MouseRightButtonUp+=(_,_)=>w.Close();
        w.Closed+=(_,_)=>{panels.Remove(w);ReturnIfIdle();};
        panels[w]=Render;
        w.Show();
        var area=(Forms.Screen.AllScreens.FirstOrDefault(x=>x.DeviceName==spec.Device)??Forms.Screen.AllScreens[0]).WorkingArea;
        int offset=20+panels.Count%8*32;
        SetWindowPos(new WindowInteropHelper(w).Handle,0,area.Left+offset,area.Top+offset,0,0,21);
        Render();
    }
}
