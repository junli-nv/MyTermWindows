using System.Globalization;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
namespace MyTerm.Windows;

public enum InterfaceLanguage { System, Chinese, English }

internal static class L10n
{
    private sealed class State{public Dictionary<DependencyProperty,(string Source,string Rendered)> Text=[];public string[]? Items;public string[]? RenderedItems;public string? Template,Formatted;public object[]? Arguments;public bool Updating,Walking;public EventHandler? Layout;public RoutedEventHandler? Unload;public List<(DependencyPropertyDescriptor Property,EventHandler Handler)>? Watchers;}
    private static readonly ConditionalWeakTable<DependencyObject,State> states=new();
    private static readonly ConditionalWeakTable<DependencyObject,object> exclusions=new();
    private static readonly Dictionary<string,string> english=Load();
    private static readonly Dictionary<string,string> chinese=english.GroupBy(pair=>pair.Value).ToDictionary(group=>group.Key,group=>group.First().Key);
    private static readonly string[] prefixes=english.Keys.Where(key=>key.Length>=8||key.EndsWith('：')||key.EndsWith('“')).OrderByDescending(key=>key.Length).ToArray();
    private static readonly string[] suffixes=english.Keys.Where(key=>key.StartsWith(' ')||key.StartsWith('”')).OrderByDescending(key=>key.Length).ToArray();
    private static readonly string systemLanguage=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    private static bool? previousLanguage;
    private static bool refreshItems;
    public static bool English=>SettingsStore.Current.Language==InterfaceLanguage.English||SettingsStore.Current.Language==InterfaceLanguage.System&&systemLanguage!="zh";
    private static Dictionary<string,string> Load(){var result=new Dictionary<string,string>();foreach(var name in new[]{"en.json","en.windows.json","en.settings.json"}){var file=Path.Combine(AppContext.BaseDirectory,"Locales",name);if(File.Exists(file))foreach(var pair in JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(file))??[])result[pair.Key]=pair.Value;}return result;}
    public static string T(string value)=>Translate(value,English);
    internal static string Translate(string value,bool useEnglish)
    {
        if(!useEnglish)return chinese.GetValueOrDefault(value)??value;
        if(english.TryGetValue(value,out var exact))return exact;
        if(value.Contains('\n'))return string.Join('\n',value.Split('\n').Select(line=>Translate(line,true)));
        foreach(var prefix in prefixes)if(value.StartsWith(prefix,StringComparison.Ordinal)){var tail=value[prefix.Length..];foreach(var suffix in suffixes)if(tail.EndsWith(suffix,StringComparison.Ordinal))return english[prefix]+tail[..^suffix.Length]+english[suffix];return english[prefix]+tail;}
        foreach(var suffix in suffixes)if(value.EndsWith(suffix,StringComparison.Ordinal))return value[..^suffix.Length]+english[suffix];
        if(value.Contains(" · "))return string.Join(" · ",value.Split(" · ").Select(part=>english.GetValueOrDefault(part)??part));
        return value;
    }
    public static void Exclude(DependencyObject control)=>exclusions.GetValue(control,_=>new());
    public static void SetUserText(TextBlock block,string template,params object[] arguments){var state=states.GetValue(block,_=>new());state.Template=template;state.Arguments=arguments;state.Formatted=string.Format(T(template),arguments);block.Text=state.Formatted;}
    public static void Initialize(Application app)
    {
        EventManager.RegisterClassHandler(typeof(FrameworkElement),FrameworkElement.LoadedEvent,new RoutedEventHandler((sender,_)=>{
            if(sender is not DependencyObject element)return;
            Apply(element);
            Observe(element);
            // Translate logical descendants before the first input can reach a
            // newly shown window. Waiting for the periodic refresh can replace
            // a string ItemsSource in the middle of a real mouse press.
            if(element is Window)Visit(element);
        }),true);
        EventManager.RegisterClassHandler(typeof(FrameworkElement),FrameworkElement.UnloadedEvent,new RoutedEventHandler((sender,_)=>{
            if(sender is not DependencyObject element)return;
            if(element is Window)Visit(element,detach:true);else Unobserve(element);
        }),true);
        SettingsStore.Changed+=Refresh;
        Refresh();
    }
    private static void Observe(DependencyObject element)
    {
        if(element is not FrameworkElement framework||exclusions.TryGetValue(element,out _))return;
        var state=states.GetValue(element,_=>new());if(state.Watchers!=null)return;state.Watchers=[];
        state.Unload=(_,_)=>Unobserve(element);framework.Unloaded+=state.Unload;
        if(element is Window window){
            state.Layout=(_,_)=>{if(state.Walking||!window.IsLoaded)return;state.Walking=true;try{Visit(window);}finally{state.Walking=false;}};
            window.LayoutUpdated+=state.Layout;
        }
        var properties=new List<DependencyProperty>{FrameworkElement.ToolTipProperty,FrameworkElement.TagProperty};
        if(element is Window)properties.Add(Window.TitleProperty);
        if(element is TextBlock)properties.Add(TextBlock.TextProperty);
        if(element is ContentControl)properties.Add(ContentControl.ContentProperty);
        if(element is HeaderedItemsControl)properties.Add(HeaderedItemsControl.HeaderProperty);
        if(element is HeaderedContentControl)properties.Add(HeaderedContentControl.HeaderProperty);
        if(element is ItemsControl)properties.Add(ItemsControl.ItemsSourceProperty);
        foreach(var property in properties){
            var descriptor=DependencyPropertyDescriptor.FromProperty(property,element.GetType());
            if(descriptor==null)continue;
            EventHandler changed=(_,_)=>{if(state.Updating)return;state.Updating=true;try{Apply(element);}finally{state.Updating=false;}};
            descriptor.AddValueChanged(element,changed);state.Watchers.Add((descriptor,changed));
        }
    }
    private static void Unobserve(DependencyObject element)
    {
        if(!states.TryGetValue(element,out var state))return;
        if(element is FrameworkElement framework&&state.Unload!=null){framework.Unloaded-=state.Unload;state.Unload=null;}
        if(element is Window window&&state.Layout!=null){window.LayoutUpdated-=state.Layout;state.Layout=null;}
        if(state.Watchers==null)return;
        foreach(var watch in state.Watchers)watch.Property.RemoveValueChanged(element,watch.Handler);
        state.Watchers=null;
    }
    public static void Refresh()
    {
        if(Application.Current==null)return;
        refreshItems=previousLanguage.HasValue&&previousLanguage!=English;previousLanguage=English;
        foreach(Window window in Application.Current.Windows){if(window.IsLoaded){Apply(window);Visit(window);}}
        refreshItems=false;
    }
    private static void Visit(DependencyObject parent,HashSet<DependencyObject>? visited=null,bool detach=false)
    {
        visited??=[];if(!visited.Add(parent))return;
        if(detach)Unobserve(parent);else Observe(parent);
        if(parent is Visual||parent is System.Windows.Media.Media3D.Visual3D){int count=VisualTreeHelper.GetChildrenCount(parent);for(int i=0;i<count;i++){var child=VisualTreeHelper.GetChild(parent,i);if(!detach)Apply(child);Visit(child,visited,detach);}}
        // Collapsed toolbars and unopened menu items may not have visual children
        // yet. Their logical controls still need the current language.
        foreach(var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>().ToArray())if(!visited.Contains(child)){if(!detach)Apply(child);Visit(child,visited,detach);}
        if(parent is FrameworkElement element&&element.ContextMenu is{} context&&!visited.Contains(context)){if(!detach)Apply(context);Visit(context,visited,detach);}
    }
    private static void Property(DependencyObject control,DependencyProperty property)
    {
        if(BindingOperations.IsDataBound(control,property)||control.GetValue(property) is not string current)return;
        var state=states.GetValue(control,_=>new());var source=state.Text.TryGetValue(property,out var old)&&old.Rendered==current?old.Source:current;
        var rendered=T(source);state.Text[property]=(source,rendered);if(rendered!=current)control.SetCurrentValue(property,rendered);
    }
    internal static void Apply(DependencyObject control)
    {
        if(exclusions.TryGetValue(control,out _))return;
        if(control is TextBlock userText&&states.TryGetValue(control,out var formatState)&&formatState.Template!=null){if(userText.Text==formatState.Formatted){formatState.Formatted=string.Format(T(formatState.Template),formatState.Arguments!);userText.Text=formatState.Formatted;return;}formatState.Template=null;formatState.Arguments=null;}
        if(control is Window)Property(control,Window.TitleProperty);
        if(control is TextBlock)Property(control,TextBlock.TextProperty);
        if(control is ContentControl)Property(control,ContentControl.ContentProperty);
        if(control is HeaderedItemsControl)Property(control,HeaderedItemsControl.HeaderProperty);
        if(control is HeaderedContentControl)Property(control,HeaderedContentControl.HeaderProperty);
        if(control is FrameworkElement){Property(control,FrameworkElement.ToolTipProperty);Property(control,FrameworkElement.TagProperty);}
        if(control is ItemsControl items&&items.ItemsSource is string[] source){
            var state=states.GetValue(control,_=>new());if(!ReferenceEquals(source,state.RenderedItems))state.Items=source;
            var translated=state.Items!.Select(T).ToArray();if(!source.SequenceEqual(translated)){int selected=items is Selector selector?selector.SelectedIndex:-1;state.RenderedItems=translated;items.ItemsSource=translated;if(items is Selector selection)selection.SelectedIndex=selected;}
        }
        else if(refreshItems&&control is ItemsControl dynamicItems&&dynamicItems.ItemsSource!=null)dynamicItems.Items.Refresh();
        if(control is GridViewColumnHeader header&&header.Column!=null)Property(header.Column,GridViewColumn.HeaderProperty);
        if(control is DataGrid grid)foreach(var column in grid.Columns)Property(column,DataGridColumn.HeaderProperty);
    }
}

internal static class AppDialog
{
    public static MessageBoxResult Show(Window owner,string text,string caption="MyTerm",MessageBoxButton buttons=MessageBoxButton.OK,MessageBoxImage image=MessageBoxImage.None)=>ThemedMessageWindow.ShowMessage(owner,text,caption,buttons,image);
    public static MessageBoxResult Show(string text,string caption="MyTerm",MessageBoxButton buttons=MessageBoxButton.OK,MessageBoxImage image=MessageBoxImage.None)=>ThemedMessageWindow.ShowMessage(Application.Current?.Windows.OfType<Window>().FirstOrDefault(window=>window.IsActive),text,caption,buttons,image);
}
