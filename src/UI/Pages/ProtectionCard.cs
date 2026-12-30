namespace RTN;

partial class Shell
{
    bool ConfirmPlainExport()=>Vault.Mode==Protection.Plain ||
        MessageBox.Show(this,L("VaultExportWarning"),Title,MessageBoxButton.YesNo,
            MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;

    Border ProtectionCard()
    {
        var mode=Vault.Mode;
        var heading=Ends(Text(L("VaultTitle"),18,Ink,true),Text(ProtectionFlow.Label(mode),16,Accent,true));
        var buttons=Line();
        foreach(var choice in Enum.GetValues<Protection>())
        {
            if(choice==mode && mode!=Protection.Password)continue;
            var caption=choice==mode?L("VaultChangePassword"):ProtectionFlow.Label(choice);
            buttons.Children.Add(Btn(caption,()=>{
                if(ReleaseUpdates.InProgress || engine is WindowCollector {Installing:true})
                {MessageBox.Show(this,L("VaultBusy"),Title);return;}
                if(MessageBox.Show(this,L(choice==Protection.Plain?"VaultDisable":"VaultChange",caption),
                    L("VaultTitle"),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                ShutdownDesktop(ProtectionFlow.ChangeBase+(int)choice);
            }));
        }
        if(mode!=Protection.Plain)buttons.Children.Add(Btn(L("VaultSaveKey"),ProtectionFlow.ExportKey,true));
        var box=Stack(heading,Divider(),Text(L("VaultExplain"),14,Ink),Text(L("VaultLimits"),13,Muted),buttons);
        if(o.Level>0)box.Children.Add(Text(L("VaultJoke"+mode),14,Accent));
        return Card(box);
    }
}
