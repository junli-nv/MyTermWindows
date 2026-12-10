using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MyTerm.Windows;

public sealed partial class TerminalPane
{
    internal Func<bool>? IsActivePane{get;set;}
    private Window? focusOwner;
    private DispatcherOperation? focusOperation;
    private bool explicitFocus;
    private IInputElement? focusOrigin;
    private bool waitingForPointerRelease;

    private void InitializeFocus()
    {
        var owner=Window.GetWindow(this);
        if(owner!=focusOwner){if(focusOwner!=null){focusOwner.Activated-=FocusOwnerActivated;focusOwner.IsEnabledChanged-=FocusOwnerEnabledChanged;}focusOwner=owner;if(owner!=null){owner.Activated+=FocusOwnerActivated;owner.IsEnabledChanged+=FocusOwnerEnabledChanged;}}
        QueueFocus(false,true);
    }
    private void FocusOwnerActivated(object? sender,EventArgs e)=>QueueFocus(false);
    private void FocusOwnerEnabledChanged(object sender,DependencyPropertyChangedEventArgs e){if(e.NewValue is true)QueueFocus(false);}

    // Explicit/ready requests run after layout at Loaded priority, before typing.
    // Passive activation restores run at idle, after WPF restores editor focus. Readiness,
    // selection and editor ownership are rechecked; background panes never retry.
    public void FocusTerminal()=>QueueFocus(true);
    internal void RestoreTerminalFocus()=>QueueFocus(false);
    private void QueueFocus(bool requested,bool readySignal=false)
    {
        if(disposed||Dispatcher.HasShutdownStarted)return;
        if(requested){explicitFocus=true;focusOrigin=Keyboard.FocusedElement;}
        var priority=requested||readySignal?DispatcherPriority.Loaded:DispatcherPriority.ContextIdle;
        if(focusOperation?.Status==DispatcherOperationStatus.Pending){if(focusOperation.Priority<priority)focusOperation.Priority=priority;return;}
        focusOperation=Dispatcher.BeginInvoke(priority,()=>{
            focusOperation=null;if(!ready&&!disposed)return;bool intent=explicitFocus;var origin=focusOrigin;explicitFocus=false;focusOrigin=null;
            var owner=Window.GetWindow(this);
            if(disposed||!ready||!IsVisible||!IsEnabled||owner?.IsActive!=true||!owner.IsEnabled||openMenu?.IsOpen==true||IsActivePane?.Invoke()==false)return;
            if(Mouse.Captured!=null||Mouse.LeftButton==MouseButtonState.Pressed){if(intent){explicitFocus=true;focusOrigin=origin;if(!waitingForPointerRelease){waitingForPointerRelease=true;ComponentDispatcher.ThreadFilterMessage+=FocusPointerReleased;}}return;}
            var focused=Keyboard.FocusedElement;
            if(IsProtectedFocus(focused)&&(!intent||!ReferenceEquals(focused,origin)))return;
            if(SearchVisible){if(intent)findQuery.Focus();return;}
            terminal.Focus();NativeTerminalInput.Focus(hwnd);
        });
    }
    private void FocusPointerReleased(ref MSG message,ref bool handled)
    {
        if(message.message!=0x202)return;ComponentDispatcher.ThreadFilterMessage-=FocusPointerReleased;waitingForPointerRelease=false;QueueFocus(false,true);
    }
    private static bool IsProtectedFocus(IInputElement? focused)
    {
        for(DependencyObject? element=focused as DependencyObject;element!=null;element=element is Visual?VisualTreeHelper.GetParent(element):LogicalTreeHelper.GetParent(element)){
            if(element is FrameworkElement{IsVisible:false})return false;
            if(element is TextBoxBase or PasswordBox or ComboBox or SftpPanel or MenuItem)return true;
        }
        return false;
    }
    private void DisposeFocus()
    {
        focusOperation?.Abort();focusOperation=null;focusOrigin=null;
        if(waitingForPointerRelease){ComponentDispatcher.ThreadFilterMessage-=FocusPointerReleased;waitingForPointerRelease=false;}
        if(focusOwner!=null){focusOwner.Activated-=FocusOwnerActivated;focusOwner.IsEnabledChanged-=FocusOwnerEnabledChanged;focusOwner=null;}
    }
}
