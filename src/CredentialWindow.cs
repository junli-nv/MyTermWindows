using System.Windows;
using System.Windows.Controls;
namespace MyTerm.Windows;

internal sealed class CredentialWindow : Window
{
    private readonly ListView entries=new();
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)};
    public CredentialWindow()
    {
        Title=L10n.T("密码管理");Width=800;Height=520;MinWidth=640;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(24)};Content=root;
        var heading=new StackPanel{Margin=new Thickness(0,0,0,18)};DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
        heading.Children.Add(new TextBlock{Text="保存的 SSH 密码",FontSize=23,FontWeight=FontWeights.SemiBold});heading.Children.Add(new TextBlock{Text="由 MyTerm 单独管理，使用 Windows 当前用户加密；连接导出不含密码。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);var buttons=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,16,0,0)};footer.Children.Add(buttons);
        var revealed=new TextBox{IsReadOnly=true,IsUndoEnabled=false,Visibility=Visibility.Collapsed,Margin=new Thickness(0,10,0,0)};footer.Children.Add(revealed);var viewPassword=new Button{Name="revealStoredPassword",Content="查看密码",Margin=new Thickness(0,0,8,0)};buttons.Children.Add(viewPassword);
        void HidePassword(){revealed.Clear();revealed.Visibility=Visibility.Collapsed;viewPassword.Content="查看密码";}
        viewPassword.Click+=(_,_)=>{try{if(revealed.Visibility==Visibility.Visible){HidePassword();return;}if(entries.SelectedItem is not StoredSshCredential selected)return;revealed.Text=SshCredentialStore.Default.Get(selected.Account)??"";revealed.Visibility=Visibility.Visible;viewPassword.Content="隐藏密码";status.Text="当前显示所选密码；切换条目、窗口失焦或关闭时会自动隐藏。";}catch(Exception ex){HidePassword();status.Text=ex.Message;}};
        entries.SelectionChanged+=(_,_)=>HidePassword();Deactivated+=(_,_)=>HidePassword();Closed+=(_,_)=>HidePassword();
        Add(buttons,"更新密码…",()=>{if(entries.SelectedItem is not StoredSshCredential entry)return;var dialog=new SshPasswordWindow(entry.Label,"输入新密码",false,submitLabel:"保存密码"){Owner=this};if(dialog.ShowDialog()==true){SshCredentialStore.Default.Save(entry.Account,entry.ProfileId,entry.Label,entry.Endpoint,dialog.Answer);Refresh();status.Text="密码已保存。点击完成返回。";}});
        Add(buttons,"复制密码",async()=>{if(entries.SelectedItem is StoredSshCredential entry){await ClipboardAccess.SetText(SshCredentialStore.Default.Get(entry.Account)??"");status.Text="密码已复制到剪贴板。";}});
        Add(buttons,"删除密码",()=>{if(entries.SelectedItem is StoredSshCredential entry&&AppDialog.Show(this,"删除保存的密码："+entry.Label+"？","删除密码",MessageBoxButton.YesNo)==MessageBoxResult.Yes){SshCredentialStore.Default.Delete(entry.Account);Refresh();}});
        Add(buttons,"刷新",Refresh);footer.Children.Add(status);ManagementActions.AddDone(this,footer);
        var view=new GridView();view.Columns.Add(new GridViewColumn{Header="连接",Width=260,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(StoredSshCredential.Label))});view.Columns.Add(new GridViewColumn{Header="目标",Width=290,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(StoredSshCredential.Endpoint))});view.Columns.Add(new GridViewColumn{Header="保存时间",Width=160,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(StoredSshCredential.Updated)){StringFormat="yyyy-MM-dd HH:mm"}});entries.View=view;root.Children.Add(entries);
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);Refresh();
    }
    private void Add(Panel panel,string title,Action action){var button=new Button{Content=title,Margin=new Thickness(0,0,8,0)};button.Click+=(_,_)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};panel.Children.Add(button);}
    private void Refresh(){try{var values=SshCredentialStore.Default.List();entries.ItemsSource=values;status.Text=values.Count+" 条保存的密码";}catch(Exception ex){status.Text=ex.Message;}}
}
