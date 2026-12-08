using System.Windows;
using System.Windows.Controls;
namespace MyTerm.Windows;

internal sealed class RevealablePasswordBox : UserControl
{
    private readonly PasswordBox masked=new();
    private readonly TextBox visible=new(){Visibility=Visibility.Collapsed,IsUndoEnabled=false};
    private readonly CheckBox reveal=new(){Content="显示密码",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};
    private bool synchronizing;
    private Window? owner;
    public string Password{get=>masked.Password;set{masked.Password=value??"";}}
    public bool IsRevealed{get=>reveal.IsChecked==true;set=>reveal.IsChecked=value;}
    public event RoutedEventHandler? PasswordChanged;
    public RevealablePasswordBox()
    {
        Focusable=false;var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});Content=row;row.Children.Add(masked);row.Children.Add(visible);Grid.SetColumn(reveal,1);row.Children.Add(reveal);
        masked.PasswordChanged+=(_,_)=>{if(synchronizing)return;synchronizing=true;if(IsRevealed)visible.Text=masked.Password;synchronizing=false;PasswordChanged?.Invoke(this,new RoutedEventArgs());};
        visible.TextChanged+=(_,_)=>{if(synchronizing||!IsRevealed)return;synchronizing=true;masked.Password=visible.Text;synchronizing=false;PasswordChanged?.Invoke(this,new RoutedEventArgs());};
        void Toggle(){if(IsRevealed)AttachOwner();synchronizing=true;if(IsRevealed){visible.Text=masked.Password;masked.Visibility=Visibility.Collapsed;visible.Visibility=Visibility.Visible;visible.Focus();visible.CaretIndex=visible.Text.Length;}else{visible.Clear();visible.Visibility=Visibility.Collapsed;masked.Visibility=Visibility.Visible;}synchronizing=false;}
        reveal.Checked+=(_,_)=>Toggle();reveal.Unchecked+=(_,_)=>Toggle();
        Loaded+=(_,_)=>AttachOwner();
        Unloaded+=(_,_)=>{HidePassword();if(owner!=null)owner.Deactivated-=OwnerDeactivated;owner=null;};
    }
    private void AttachOwner(){var current=Window.GetWindow(this);if(ReferenceEquals(current,owner))return;if(owner!=null)owner.Deactivated-=OwnerDeactivated;owner=current;if(owner!=null)owner.Deactivated+=OwnerDeactivated;}
    private void OwnerDeactivated(object? sender,EventArgs e)=>HidePassword();
    public void HidePassword(){IsRevealed=false;visible.Clear();}
    public void Clear(){HidePassword();masked.Clear();}
    public new bool Focus()=>IsRevealed?visible.Focus():masked.Focus();
}
