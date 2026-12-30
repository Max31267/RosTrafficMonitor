namespace RTN;
partial class Shell
{
    void Accounts()
    {
        var today=Local(vm.S.Time).Date;
        var start=new Options{Day=o.AccountDay??o.Day}.Start(today);
        var bill=Economy.Calculate(o,vm.S,start,today);
        var feedback=Text("",14,Accent,true);
        TextBox Input(string title,object value,int width=130) =>
            new(){Text=value.ToString(),ToolTip=title,Width=width,Margin=M(4),Foreground=Ink,Background=Surface};
        StackPanel Labelled(string s,FrameworkElement box)=>Stack(Text(s,13,Muted),box);
        var name=Input("Название","Мой тариф",190);
        var free=Input("Бесплатно",o.Free);
        var down=Input("Загрузка",o.Price);
        var up=Input("Отдача",o.Price);
        var step=Input("Ступень",0);
        var factor=Input("Множитель",1);
        var round=new CheckBox{Content="Округлять вверх до ГБ",Foreground=Ink,IsChecked=o.Round};
        var incoming=new CheckBox{Content="Только входящий",Foreground=Ink,IsChecked=o.InOnly};
        var date=new DatePicker{SelectedDate=today,DisplayDateStart=today,Width=155};
        bool Parse(TextBox field,out decimal n)=>decimal.TryParse(field.Text.Replace(',','.'),NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,out n)&&n>=0&&n<=1000000;
        void SavePlan(bool activate)
        {
            string key=name.Text.Trim();
            if(key.Length is 0 or >48 || !Parse(free,out var f)||!Parse(down,out var d)||!Parse(up,out var u)||
                !Parse(step,out var s)||!Parse(factor,out var m)||activate && (date.SelectedDate==null||date.SelectedDate<DateTime.Today))
            {
                feedback.Text="Название до 48 знаков, числа от 0 до 1 000 000, дата от сегодняшнего дня.";
                return;
            }
            var plan=new Rate(key,f,d,u,s,m,round.IsChecked==true,incoming.IsChecked==true);
            o.Profiles[key]=plan;
            if(activate)
            {
                o.AccountDay??=o.Day;
                o.Contracts[date.SelectedDate!.Value.Date]=plan;
            }
            o.Save();
            Go(5);
        }
        void Load(Rate r)
        {
            name.Text=r.Name;
            free.Text=r.Free.ToString();
            down.Text=r.Down.ToString();
            up.Text=r.Up.ToString();
            step.Text=r.Step.ToString();
            factor.Text=r.Factor.ToString();
            round.IsChecked=r.Round;
            incoming.IsChecked=r.Incoming;
        }
        var profiles=Stack(Text("Сравнение за текущий цикл • без начислений",17,Ink,true));
        foreach(var r in o.Profiles.Values.Prepend(Rate.Legacy(o)))
        {
            var cost=Economy.Calculate(o,vm.S,start,today,r).Sum;
            profiles.Children.Add(Line(Btn(r.Name,()=>Load(r)),Text($"{cost:N2} ₽   ·   ↓ {r.Down}   ↑ {r.Up} ₽/ГБ")));
        }
        var log=Stack(Text("История условий",17,Ink,true));
        foreach(var (day,r) in o.Contracts.OrderByDescending(x=>x.Key))
            log.Children.Add(Text($"{day:d}   {r.Name}   ·   {r.Free} ГБ бесплатно   ·   ↓ {r.Down}   ↑ {r.Up}   ·   после {r.Step} ГБ ×{r.Factor}"+(r.Round?" · округление":"")+(r.Incoming?" · только входящий":"")));
        Add(Card(Line(Btn("Обновить расчёт",()=>Go(5))),Text($"Лицевой счёт   /   с {start:d}   ·   {bill.Sum:N2} ₽",21,Accent,true),
            Text($"Использовано {bill.Usage:N3} ГБ   ·   бесплатно {bill.Usage-bill.Paid:N3}   ·   платно {bill.Paid:N3}   ·   после округления {bill.Units:N3} ГБ"),
            Text(bill.Partial?"Неполный период. Учитываются только наблюдаемые данные с даты первого назначения.":"Расчёт по сохранённым условиям. Суммы виртуальные.",13,Muted),
            Text("Дата действует с начала дня. Запись на ту же дату заменяется. Квота общая на цикл, ставки взвешены по направлениям за день.",13,Muted),
            Line(Labelled("Профиль",name),Labelled("Квота, ГБ",free),Labelled("↓ ₽/ГБ",down),Labelled("↑ ₽/ГБ",up),
                Labelled("После платных ГБ",step),Labelled("Множитель",factor)),
            Line(round,incoming),Line(Btn("Сохранить для сравнения",()=>SavePlan(false)),date,Btn("Применить с даты",()=>SavePlan(true),true)),feedback),
            Pair(Card(profiles),Card(log),1));
        var app=Input("Имя процесса","",230);
        var cap=Input("ГБ",1);
        var status=Text("",13,Muted);
        var caps=Stack(Text("Дневные лимиты • зарубежный трафик",18,Ink,true),
            Text("Введите имя процесса как в таблице приложений. Ноль снимает лимит. Уведомления не блокируют сеть.",13,Muted),
            Line(Labelled("Процесс",app),Labelled("ГБ в день",cap),Btn("Записать",()=>{
                string k=app.Text.Trim();
                if(k.Length==0||!Parse(cap,out var n)){status.Text="Проверьте имя и объём.";return;}
                if(n==0)o.DailyCaps.Remove(k);else o.DailyCaps[k]=n;
                o.Save();Go(5);
            })),status);
        foreach(var (key,n) in o.DailyCaps)
            caps.Children.Add(Live(()=>$"{key}    {vm.S.Totals.DailyApps.GetValueOrDefault(key)/1e9m:N3} / {n} ГБ"));
        var target=Input("Цель",50);
        var result=Text("",15,Accent,true);
        void Compute()
        {
            var all=vm.S.Totals.Today;
            result.Text=Parse(target,out var n)&&n<100&&all.Ru.Total+all.Abroad.Total>0
                ?$"Добавить российского трафика сегодня ≈ {Economy.Target(all.Ru,all.Abroad,n):N3} ГБ"
                :"Нужны данные и цель от 0 до 100 (не включая 100).";
        }
        Compute();
        Add(Pair(Card(caps),Card(Text("Импортозамещение",18,Ink,true),
            Line(Labelled("Цель, %",target),Btn("Рассчитать",Compute)),result,
            Text("При неизменном зарубежном объёме. Для обновления нажмите «Рассчитать».",13,Muted)),1));
    }
}
