namespace RTN;
partial class Shell
{
    void Accounts()
    {
        var ledger=Stack();
        var total=Text("",24,Accent,true);
        decimal last=-1;
        DateTime cycle=default;
        void RefreshReceipts()
        {
            if(last==vm.Billing.Paid && cycle==vm.Start)return;
            last=vm.Billing.Paid;cycle=vm.Start;
            total.Text=L("ReceiptSum",last);
            ledger.Children.Clear();
            if(last==0)ledger.Children.Add(Text(L("NoReceipts"),14,Muted));
            foreach(var (date,sum) in vm.Billing.Receipts.OrderByDescending(x=>x.Key))
                ledger.Children.Add(Ends(Text(L("ReceiptPeriod",date,o.Start(date,1).AddDays(-1))+
                    (date==cycle?L("CurrentReceipt"):""),14,Muted),Text(L("ReceiptMoney",sum),16,Ink,true)));
        }
        RefreshReceipts();updates.Add(RefreshReceipts);
        Add(Card(Text(L("AccountTitle"),18,Ink,true),total,Text(L("AccountHint"),13,Muted),Divider(),ledger));
        TextBox Input(string title,object value,int width=130) =>
            new(){Text=value.ToString(),ToolTip=title,Width=width,Margin=M(4),Foreground=Ink,Background=Surface};
        StackPanel Labelled(string s,FrameworkElement box)=>Stack(Text(s,13,Muted),box);
        bool Parse(TextBox field,out decimal n)=>decimal.TryParse(field.Text.Replace(',','.'),NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,out n)&&n>=0&&n<=1000000;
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
