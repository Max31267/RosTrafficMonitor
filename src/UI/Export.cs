using Microsoft.Win32;
using System.Text;
namespace RTN;

static class TableExport
{
    internal static string Csv(object? value)
    {
        if(value is not string)
            return Convert.ToString(value,CultureInfo.InvariantCulture)??"";
        var s=value.ToString()??"";
        if(s.TrimStart().Length>0 && "=+-@".Contains(s.TrimStart()[0]))s="'"+s;
        return "\""+s.Replace("\"","\"\"")+"\"";
    }

    public static void Write(string file,bool json,string[] names,IEnumerable<Dictionary<string,object>> data)
    {
        using var output=File.Create(file);
        if(json) JsonSerializer.Serialize(output,data);
        else
        {
            using var writer=new StreamWriter(output,new UTF8Encoding(true));
            writer.WriteLine(string.Join(";",names));
            foreach(var row in data)
                writer.WriteLine(string.Join(";",names.Select(key=>Csv(row[key]))));
        }
    }

    public static IEnumerable<Row> Range(Store db,long cut,Row[] hot,long begin,long end)
        =>db.Read(begin,Math.Min(end,cut)).Concat(hot.Between(Math.Max(begin,cut),end));
}

partial class Shell
{
    enum Scope { View,Period,Archive }

    Button ExportMenu(DataGrid grid)
    {
        var menu=new ContextMenu();
        foreach(var (scope,title) in new[]{(Scope.View,"ViewRows"),(Scope.Period,"PeriodRows"),(Scope.Archive,"AllRows")})
        {
            var group=new MenuItem{Header=L(title)};
            foreach(bool json in new[]{false,true})
            {
                var item=new MenuItem{Header=json?"JSON":"CSV"};
                item.Click+=(_,_)=>Safe(()=>Export(json,scope,grid));
                group.Items.Add(item);
            }
            menu.Items.Add(group);
        }
        var button=Btn(L("Export")+"   ⌄",()=>menu.IsOpen=true,true);
        button.ToolTip=L("ExportHint");
        menu.PlacementTarget=button;
        menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;
        return button;
    }

    static (string[] names,Dictionary<string,object>[] data) VisibleRows(DataGrid grid)
    {
        var names=grid.Columns.Where(c=>c.Visibility==Visibility.Visible && !string.IsNullOrEmpty(c.SortMemberPath))
            .OrderBy(c=>c.DisplayIndex).Select(c=>c.SortMemberPath).ToArray();
        var data=grid.Items.OfType<Entry>().Select(e=>names.ToDictionary(k=>k,k=>typeof(Entry).GetProperty(k)!.GetValue(e)??"")).ToArray();
        return (names,data);
    }

    async void Export(bool json,Scope scope=Scope.Archive,DataGrid? grid=null)
    {
        try
        {
            if(scope==Scope.View && (grid==null || grid.Items.Count==0 || vm.Loading))
            {
                MessageBox.Show(this,L("NoRows"),Title);
                return;
            }
            var dlg=new SaveFileDialog { Filter=json?"JSON|*.json":"CSV|*.csv",
                FileName="RTN-"+scope+"-"+DateTime.Now.ToString("yyyyMMdd") };
            if(!ConfirmPlainExport() || dlg.ShowDialog(this)!=true)return;
            string file=dlg.FileName;
            if(scope==Scope.View)
            {
                var (names,data)=VisibleRows(grid!);
                await Task.Run(()=>TableExport.Write(file,json,names,data));
                return;
            }
            long begin=scope==Scope.Archive?0:vm.Begin, end=scope==Scope.Archive?long.MaxValue:vm.Until;
            var (cut,hot)=engine.Window();
            await Task.Run(()=>
            {
                using var db=new Store(true);
                string[] columns=[json?"Utc":"UTC","Category","Country","App","Down","Up"];
                var data=TableExport.Range(db,cut,hot,begin,end).Select(r=>new Dictionary<string,object>{
                    [columns[0]]=DateTimeOffset.FromUnixTimeSeconds(r.K.T).UtcDateTime.ToString("O"),
                    ["Category"]=Neutral[r.Cat],["Country"]=r.K.Country,["App"]=r.K.App,["Down"]=r.V.Down,["Up"]=r.V.Up});
                TableExport.Write(file,json,columns,data);
            });
        }
        catch(Exception ex){MessageBox.Show(this,ex.Message,Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
}
