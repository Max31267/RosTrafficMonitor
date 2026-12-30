namespace RTN;

partial class Shell
{
    string SitePrivacy=>o.RecordSites
        ?"Сервисы сохраняются локально. Сеансовая сводка обозначает неполную детализацию до включения записи. Фоновая активность тоже учитывается."
        :"Новые данные сайтов только в ОЗУ до выхода. Сохранённый архив доступен. Домен определяется по TLS, HTTP и DNS.";
    bool ConfirmSiteClear()=>MessageBox.Show("Удалить все сохранённые сайты и текущий сеанс за все периоды? Общая статистика останется.",
        "История сайтов",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;

    Border PeriodPreferences()
    {
        var column=Stack(Text("Период при запуске",18,Ink,true),
            Text("Один фильтр для обзора, приложений, стран, сайтов, карты, истории, индекса и итогов. Выбор периода ничего не удаляет.",14,Muted));
        var from=new DatePicker{SelectedDate=o.RangeStart??vm.From,Margin=M(4)};
        var to=new DatePicker{SelectedDate=o.RangeEnd??vm.To,Margin=M(4)};
        void Choose(int i)
        {
            if(i==8)
            {
                if(from.SelectedDate is not DateTime a || to.SelectedDate is not DateTime b || b<a)
                {MessageBox.Show("Проверьте начало и конец периода.");return;}
                vm.From=a;vm.To=b;o.RangeStart=a;o.RangeEnd=b;
            }
            vm.Period=o.OpenPeriod=i;
            o.Save();
        }
        var dates=Line(from,to,Btn("Применить даты",()=>Choose(8)));
        dates.Visibility=o.OpenPeriod==8?Visibility.Visible:Visibility.Collapsed;
        column.Children.Add(Pick(PeriodLabels,Math.Clamp(o.OpenPeriod,0,9),i=>{
            dates.Visibility=i==8?Visibility.Visible:Visibility.Collapsed;
            Choose(i);
        }));
        column.Children.Add(dates);
        column.Children.Add(Text("Сеанс начинается с запуска РТН. Лимиты используют цикл тарифа, достижения — накопленный прогресс.",13,Muted));
        return Card(column);
    }

    Border StoragePreferences()
    {
        UIElement Duration(string title,int current,Action<int> change)
        {
            int[] days=[30,90,180,365,0];
            if(!days.Contains(current))days=[..days,current];
            return Stack(Text(title,13,Muted),Pick(days.Select(n=>n==0?"Бессрочно":$"{n} дн.").ToArray(),Array.IndexOf(days,current),i=>{
                if(i<0)return;
                var n=days[i];
                if(n>0 && (current==0||n<current) && MessageBox.Show($"При плановой очистке будут удалены данные старше {n} дней. Сократить срок?",
                    title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)
                {Go(10);return;}
                change(n);o.Save();Go(10);
            }));
        }
        return Card(Text("Запись и хранение",18,Ink,true),
            Flag("Вести общую историю трафика",o.RecordTraffic,v=>o.RecordTraffic=v),
            Text("При отключении новые объёмы не учитываются в общей статистике и лимитах. Архив остаётся доступен.",13,Muted),
            Duration("Трафик, страны и приложения",o.Keep,v=>o.Keep=v),Divider(),
            Flag("Хранить историю сайтов на диске",o.RecordSites,v=>{
                if(v && MessageBox.Show("Включить локальную запись? Сводки текущего сеанса тоже сохранятся. Архив останется на месте.",
                    "Сайты",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)
                {Go(10);return;}
                engine.SiteMode(v);o.Save();Go(10);
            }),Text(SitePrivacy,13,Muted),Text("Отдельная незашифрованная база содержит сервис, CDN, интервалы активности и объёмы. Срок действует и при отключённой записи.",13,Muted),
            Duration("Сайты",o.SiteKeep,v=>o.SiteKeep=v),Live(()=>engine.ArchiveError));
    }

    void Privacy()
    {
        long SizeOf(string pattern)=>Directory.Exists(Home)?Directory.EnumerateFiles(Home,pattern).Sum(x=>new FileInfo(x).Length):0;
        var sizes=Text("",15,Ink);
        var estimate=Text("",13,Muted);
        void Measure()
        {
            long traffic=SizeOf("traffic.db*"),sites=SizeOf("sites.db*");
            sizes.Text=$"Трафик   {vm.Size(traffic)}     /     Сайты   {vm.Size(sites)}     /     Геолокация   {vm.Size(SizeOf("country.mmdb"))}     /     Кэш в ОЗУ ≈ {vm.Size(vm.history.Cache.Bytes)}";
            // Compare main database files only. WAL is transient and can shrink at checkpoint.
            long size=SizeOf("traffic.db")+SizeOf("sites.db");
            var today=DateTime.Today;
            foreach(var d in o.ArchiveSizes.Keys.Where(d=>d<today.AddDays(-30) || d>today).ToArray())o.ArchiveSizes.Remove(d);
            o.ArchiveSizes[today]=size;
            o.Save();
            var first=o.ArchiveSizes.MinBy(pair=>pair.Key);
            int days=(today-first.Key).Days;
            estimate.Text=days==0?"Прогноз роста появится после замера в другой день. Замер при открытии этого раздела.":
                $"За {days} дн. основные базы без временных журналов изменились на {(size-first.Value)/1048576d:+0.00;-0.00;0} МиБ. Оценка через 30 дней ≈ {vm.Size(Math.Max(0,size+(size-first.Value)*30/days))}.";
        }
        Measure();
        var own=Stack(Text("Исходящие запросы РТН",18,Ink,true),
            Flag("Полностью автономный режим",o.Offline,v=>{o.SetOffline(v);Go(10);}),
            Text(o.Offline?"Внешние ссылки, проверка версии и загрузка DB-IP отключены. Локальную базу можно импортировать."
                :"GitHub получает запросы обновлений, DB-IP — запросы базы стран. Обнаруженные адреса сверяются локально.",14,Muted),
            Text("Последние 20 обращений за запуск · размер ответа по заголовку сервера",13,Muted),
            Live(()=>engine is WindowCollector peer?"Сборщик\n"+peer.Requests+"\nИнтерфейс\n"+RequestLog.Summary():RequestLog.Summary(),13,Ink),
            Line(Btn("Очистить журнал запросов",()=>{RequestLog.Clear();if(engine is WindowCollector peer)peer.ClearRequests();})));
        if(o.Level>0)own.Children.Add(Text("РосТрафикНадзор не продаёт ваши данные. Мы даже не знаем, кому их продать.",16,Accent,true));
        Add(PeriodPreferences(),Pair(Card(own),StoragePreferences(),1,930),Card(Text("Локальные данные",18,Ink,true),sizes,estimate,
            Text(Home,13,Muted),Text("Настройки и резервные копии хранятся отдельно. Очистка истории сайтов не удаляет общие счётчики.",13,Muted),
            Line(Btn("Обновить размер",Measure),Btn("Очистить кэш",()=>{vm.ClearCache();Measure();}),
            Btn("Очистить сайты",()=>{if(ConfirmSiteClear()){engine.ClearSites();Measure();}}),
            Btn("Очистить журнал событий",()=>{
                if(MessageBox.Show("Удалить записи журнала? Награды останутся.","Журнал",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                state.History.Clear();state.Save();
            }),Btn("Очистить только трафик",()=>{
                if(MessageBox.Show("Удалить общую историю трафика, стран и приложений за все периоды? Сайты и журнал останутся.",
                    "История трафика",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                engine.Reset(false);vm.ClearCache();Measure();
            }))));
    }

}
