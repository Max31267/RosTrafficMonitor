namespace RTN;

partial class Shell
{
    string SitePeriod=>o.MonthlySites?DateTime.Today.ToString("MMMM yyyy"):"Текущий сеанс";
    string SitePrivacy=>o.MonthlySites
        ?"Локальный архив до конца календарного месяца. Сервис определяется по DNS, TLS и HTTP. Фоновая активность тоже учитывается. Полные URL не записываются."
        :L("SitePrivacy");
    bool ConfirmSiteClear()=>!o.MonthlySites || MessageBox.Show("Удалить всю историю сайтов за месяц?",
        "История сайтов",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;

    void Privacy()
    {
        long SizeOf(string pattern)=>Directory.Exists(Home)?Directory.EnumerateFiles(Home,pattern).Sum(x=>new FileInfo(x).Length):0;
        var sizes=Text("",15,Ink);
        void Measure()=>sizes.Text=$"Трафик   {vm.Size(SizeOf("traffic.db*"))}     /     Сайты   {vm.Size(SizeOf("sites.db*"))}     /     Геолокация   {vm.Size(SizeOf("country.mmdb"))}     /     Кэш в ОЗУ ≈ {vm.Size(vm.history.Cache.Bytes)}";
        Measure();
        var own=Stack(Text("Исходящие запросы РТН",18,Ink,true),
            Flag("Полностью автономный режим",o.Offline,v=>{o.SetOffline(v);Go(10);}),
            Text(o.Offline?"Внешние ссылки, проверка версии и загрузка DB-IP отключены. Локальную базу можно импортировать."
                :"GitHub получает запросы обновлений, DB-IP — запросы базы стран. Обнаруженные адреса сверяются локально.",14,Muted),
            Text("Последние 20 обращений за запуск · размер ответа по заголовку сервера",13,Muted),
            Live(RequestLog.Summary,13,Ink),Line(Btn("Очистить журнал запросов",RequestLog.Clear)));
        if(o.Level>0)own.Children.Add(Text("РосТрафикНадзор не продаёт ваши данные. Мы даже не знаем, кому их продать.",16,Accent,true));
        var mode=Stack(Text("История сайтов",18,Ink,true),Text(SitePrivacy,14,Muted),
            Text("Сеанс — до закрытия РТН. Месяц — с момента включения до смены месяца, включая повторные запуски. Записываются сервис, CDN, время и объёмы в отдельную незашифрованную базу.",14,Muted),
            Line(Btn("Только сеанс",()=>Switch(false),!o.MonthlySites),Btn("Календарный месяц",()=>Switch(true),o.MonthlySites)),
            Text("Период остальных разделов при запуске",14,Muted),
            Pick(["Сеанс","Сегодня","Текущий месяц"],o.OpenPeriod==0?0:o.OpenPeriod==2?1:2,i=>{
                vm.Period=o.OpenPeriod=i==0?0:i==1?2:5;o.Save();
            }),Live(()=>engine.ArchiveError));
        void Switch(bool monthly)
        {
            if(monthly==o.MonthlySites && engine.ArchiveError=="")return;
            if(monthly && MessageBox.Show("Начать запись локальной истории с текущего момента? Сеансовая таблица начнётся заново.",
                "Сайты",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            if(!monthly&&!ConfirmSiteClear())return;
            engine.SiteMode(monthly);
            o.OpenPeriod=vm.Period=monthly?5:0;
            o.Save();Go(10);
        }
        Add(Pair(Card(own),Card(mode),1,930),Card(Text("Локальные данные",18,Ink,true),sizes,
            Text(Home,13,Muted),Text("Настройки и резервные копии хранятся отдельно. Очистка истории сайтов не удаляет общие счётчики.",13,Muted),
            Line(Btn("Обновить размер",Measure),Btn("Очистить кэш",()=>{vm.ClearCache();Measure();}),
            Btn("Очистить сайты",()=>{if(ConfirmSiteClear()){engine.ClearSites();Measure();}}),
            Btn("Очистить журнал событий",()=>{
                if(MessageBox.Show("Удалить записи журнала? Награды останутся.","Журнал",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                state.History.Clear();state.Save();
            }),Btn("Управление базой трафика",()=>{settingsTab=0;Go(10);}))));
    }

    void ActivityPanel(string key)
    {
        var list=new ListBox{Height=260,Background=Surface,Foreground=Ink};
        var status=Text("",13,Muted);
        void Read()
        {
            var rows=engine.Activity(key);
            status.Text=$"Минут с обменом за месяц · {rows.Count}. Нажмите «Обновить» для новых записей.";
            list.ItemsSource=rows.Select(x=>$"{Local(x.First):dd.MM HH:mm:ss} – {Local(x.Last):HH:mm:ss}     ↓ {vm.Size(x.Bytes.Down)}     ↑ {vm.Size(x.Bytes.Up)}     {x.Cdn}").ToArray();
        }
        Read();
        Add(Card(Ends(Text("Сетевая активность по минутам",17,Ink,true),Btn("Обновить",Read)),status,list));
    }
}
