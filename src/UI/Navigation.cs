namespace RTN;

partial class Shell
{
    readonly PageState[] states=Enumerable.Range(0,13).Select(_=>new PageState()).ToArray();
    PageState CurrentPage=>states[page];
    List<Action> updates=>CurrentPage.Updates;

    string[] PeriodLabels=>[L("Charts35"), L("Shell290"), L("Charts36"), L("Shell291"), L("Shell292"), L("Shell293"), L("Shell294"), L("Charts38"), L("Shell295"), L("Shell296")];

    void ReleasePage()
    {
        ForgetSites();
        CurrentPage.Release();
        statusLine=null;
        engine.Sites.Visible=false;
        body=new();
        icons.Clear();
        vm.Release();
    }

    Border Navigation(int index, DockPanel root)
    {
        var nav=Stack();
        var labels=new List<FrameworkElement>();
        var caption=Stack(Text("РосТрафикНадзор",15,Ink,true),Text("РТН    /    0.17.0",11,Muted,true));
        labels.Add(caption);
        var brand=new Image{Source=Brand(),Width=34,Height=34,Margin=M(4)};
        var logo=Btn("",()=>{o.RailIcons=!o.RailIcons; o.Save(); Go(index);});
        logo.ToolTip=L("ToggleMenu");
        logo.Background=logo.BorderBrush=Brushes.Transparent;
        logo.Content=Row(brand,caption);
        logo.HorizontalContentAlignment=HorizontalAlignment.Left;
        logo.Padding=new(4,4,0,4);
        logo.Margin=new(0,0,0,13);
        nav.Children.Add(logo);
        int[] symbols=[0xe80f,0xe71d,0xe774,0xe909,0xe81c,0xe9d2,0xe9d9,0xe734,0xe9f9,0xea8f,0xe713,0xe71b,0xe787];
        foreach(int id in new[]{0,1,2,11,3,12,4,5,6,7,8,9,10})
        {
            if(id is 0 or 4 or 9)
            {
                var heading=Caption(L(id==0?"Shell287":id==4?"Analysis":"Tools"));
                heading.Margin=new(13,16,2,8);
                labels.Add(heading);
                nav.Children.Add(heading);
            }
            bool selected=id==index;
            var button=Btn("",()=>{if(page==id)entity=null;indexTrail.Clear();indexUnit=-1;if(id==12)OpenCalendar(DateTime.Today,2);else Go(id);});
            button.ToolTip=Pages[id];
            button.Margin=new(0,2,0,2);
            button.HorizontalAlignment=HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Padding=new(8,5,4,5);
            button.Background=selected?SelectedBrush:Brushes.Transparent;
            button.BorderBrush=Brushes.Transparent;
            var icon=Glyph(symbols[id],selected?Accent:Muted);
            var label=Text(NeutralPages[id],14,selected?Accent:Ink,selected);
            labels.Add(label);
            button.Content=Row(icon,label);
            System.Windows.Automation.AutomationProperties.SetName(button,NeutralPages[id]);
            nav.Children.Add(button);
        }
        var link=Btn("IP Geolocation by DB-IP",()=>OpenUrl("https://db-ip.com/"));
        link.ToolTip="IP Geolocation by DB-IP";
        link.Padding=new(4,5,4,5);
        link.FontSize=12;
        link.Margin=new(0,10,0,0);
        var side=new DockPanel();
        DockPanel.SetDock(link,Dock.Bottom);side.Children.Add(link);
        side.Children.Add(new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var left=new Border{Child=side,Background=Rail,Padding=new(10,14,10,14),BorderBrush=Rule,BorderThickness=new(0,0,1,0)};
        bool? previous=null;
        void Sync(double width)
        {
            bool small=o.RailIcons||width<1090;
            if(previous==small)return;
            previous=small;
            left.Width=small?80:228;
            foreach(var label in labels)label.Visibility=small?Visibility.Collapsed:Visibility.Visible;
            link.Content=small?"DB-IP":"IP Geolocation by DB-IP";
        }
        Sync(ActualWidth>0?ActualWidth:Width);
        left.Loaded+=(_,_)=>Sync(root.ActualWidth);
        SizeChangedEventHandler size=(_,e)=>Sync(e.NewSize.Width);
        root.SizeChanged+=size;
        return left;
    }

    FrameworkElement PageHeader(int index)
    {
        var tools=Line();
        var title=Text(Pages[index],28,Ink,true);
        title.Margin=new(4,2,12,4);
        UIElement headingTitle=title;
        if(trail.Count>0 && !(index==6 && indexTrail.Count>0))
        {
            var back=Btn("‹ "+L("Preferences147"),BackToList);
            back.ToolTip=L("ReturnPage",NeutralPages[trail.Peek().page]);
            headingTitle=Line(back,title);
        }
        var heading=Ends(headingTitle,tools);
        var header=Stack(heading);
        header.Margin=new(4,2,4,12);
        if (index is 0 or 1 or 2 or 3 or 4 or 6 or 8 or 11)
        {
            var filter = Line(Pick(PeriodLabels, vm.Period, i =>
            {
                indexTrail.Clear();indexUnit=-1;vm.Period = i;
                Go(page);
            }));
            if (vm.Period == 8)
            {
                var a = new DatePicker
                {
                    SelectedDate = vm.From,
                    Margin = M(4)
                };
                var b = new DatePicker
                {
                    SelectedDate = vm.To,
                    Margin = M(4)
                };
                filter.Children.Add(a);
                filter.Children.Add(b);
                filter.Children.Add(Btn(L("Shell297"), () =>
                {
                    if (a.SelectedDate <= b.SelectedDate)
                    {
                        indexTrail.Clear();indexUnit=-1;vm.From = a.SelectedDate!.Value;
                        vm.To = b.SelectedDate!.Value;
                        Go(page);
                    }
                }));
            }


            if(vm.Period==8) header.Children.Add(filter);
            else tools.Children.Add(filter);
        }

        return header;
    }

    void MountPage(int index, DockPanel root, Border left)
    {
        DockPanel.SetDock(left,Dock.Left);root.Children.Add(left);
        var status=statusLine=Live(()=>vm.Status,13,Muted);
        status.TextWrapping=TextWrapping.NoWrap;
        status.TextTrimming=TextTrimming.CharacterEllipsis;
        if(vm.Loading)status.Text=L("WaitingForData");
        var lamp=new System.Windows.Shapes.Ellipse{Width=8,Height=8,Margin=M(8)};
        void Signal(){
            lamp.Fill=engine.Net.Paused?Muted:engine.Net.Active?Accent:Tone(1);
            status.ToolTip=vm.Status;
        }
        Signal();updates.Add(Signal);
        var pause=Btn(engine.Net.Paused?L("Shell288"):L("Shell289"),Toggle);
        var widgetButton=Btn(L("Desktop93"),ToggleWidget);
        var actions=Line(pause,widgetButton);
        var ribbon=new Border{Background=Rail,Padding=new(12,5,12,5),Child=Ends(Row(lamp,status),actions),BorderBrush=Rule,BorderThickness=new(0,1,0,0)};
        DockPanel.SetDock(ribbon,Dock.Bottom);root.Children.Add(ribbon);
        var sheet=body;
        var state=states[index];
        var scroll=new ScrollViewer { Content=sheet,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        var border=new Border{Child=scroll};
        scroll.SizeChanged+=(_,e)=>{
            sheet.SetViewport(e.NewSize.Height-1);
            double inset=e.NewSize.Width<780?7:e.NewSize.Width<1650?18:28;
            sheet.Margin=new(inset,0,inset,0);
            border.Padding=new(0,inset,0,Math.Max(6,inset-6));
        };
        bool compact=index is 5 or 9 or 10;
        if(compact)sheet.MaxWidth=1400;
        else if(index is 0 or 6 or 7 or 8)sheet.MaxWidth=2550;
        scroll.Loaded+=(_,_)=>scroll.ScrollToVerticalOffset(state.Scroll);
        state.Cleanup.Add(()=>state.Scroll=scroll.VerticalOffset);
        root.Children.Add(border);
        Content=root;
        Fade(sheet);
    }
}
