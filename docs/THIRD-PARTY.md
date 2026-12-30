# Источники и зависимости

[IP Geolocation by DB-IP](https://db-ip.com/). [DB-IP Country Lite](https://db-ip.com/db/download/ip-to-country-lite) распространяется по [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). База загружается по выбору пользователя, в поставку не включена.

Карта построена на [Natural Earth](https://www.naturalearthdata.com/about/terms-of-use/), публичное достояние. Используется [Admin 0 Countries 1:50m](https://github.com/nvkelso/natural-earth-vector/tree/master/geojson). На таком масштабе некоторые небольшие территории отсутствуют. Границы, страны и дуги показаны для визуализации измерений. Миниатюры флагов — [FlagCDN](https://flagcdn.com/).

[Npcap](https://npcap.com/guide/) устанавливается отдельно и используется в соответствии с условиями разработчика.

Версии зафиксированы в packages.lock.json. Документация компонентов:

- [SharpPcap](https://github.com/dotpcap/sharppcap), [PacketDotNet](https://github.com/dotpcap/packetnet), [MaxMind.Db](https://github.com/maxmind/MaxMind-DB-Reader-dotnet).
- [Microsoft.Data.Sqlite](https://learn.microsoft.com/dotnet/standard/data/sqlite/transactions), [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/observableobject).
- [WPF UI](https://wpfui.lepo.co/documentation/getting-started.html). С 0.10.2 графики строятся средствами WPF.
- Windows IP Helper — [таблица TCP](https://learn.microsoft.com/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedtcptable), [таблица UDP](https://learn.microsoft.com/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedudptable), [интерфейсы](https://learn.microsoft.com/windows/win32/api/netioapi/ns-netioapi-mib_if_row2).

Лицензии сторонних компонентов сохраняют силу. Тексты, поставляемые в пакетах NuGet, скопированы в каталог licenses сборки.
Для выделения домена используется локальная копия [Public Suffix List](https://publicsuffix.org/list/public_suffix_list.dat), лицензия [MPL 2.0](https://mozilla.org/MPL/2.0/).

## Шифрование

- [SQLCipher Community Edition](https://www.zetetic.net/sqlcipher/) — Copyright (c) 2008, ZETETIC LLC. Включена сторонняя сборка SQLitePCLRaw.bundle_e_sqlcipher. Это не официальная сборка Zetetic.
- [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw), [LibTomCrypt](https://github.com/libtom/libtomcrypt).
- Тексты лицензий SQLCipher, SQLitePCLRaw и LibTomCrypt находятся в docs в исходниках и в каталоге licenses установленного приложения.
