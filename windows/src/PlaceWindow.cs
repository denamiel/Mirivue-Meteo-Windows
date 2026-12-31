using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Automation;
using System.Windows;
using System.Windows.Controls;
namespace MeteoWindows;
internal sealed class PlaceWindow:Window
{
    internal static readonly Lazy<Places> Catalog=new(Places.Open);
    // Shared for the lifetime of the app: rate limit and cache across dialog openings.
    static readonly Lazy<GeocodingClient> Online=new(()=>new GeocodingClient());
    readonly CancellationTokenSource lifetime=new();
    internal TextBox QueryBox{get;}
    internal ComboBox Mode{get;}
    internal Button SearchButton{get;}
    internal ListBox Results{get;}
    internal Button SelectButton{get;}
    internal TextBlock StatusText{get;}
    public Place? Selected{get;private set;}
    public PlaceWindow(GeocodingClient? service=null){
        Title=L.T("Rechercher un lieu","Find a place");Width=470;Height=465;MinWidth=380;MinHeight=320;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        var root=new DockPanel{Margin=new Thickness(15)};Content=root;
        var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
        head.Children.Add(new TextBlock{Text=L.T("Nom du lieu","Place name"),Margin=new Thickness(0,0,0,5)});
        var query=new TextBox{Padding=new Thickness(6),MaxLength=100};QueryBox=query;AutomationProperties.SetName(query,L.T("Nom du lieu","Place name"));head.Children.Add(query);
        var mode=new ComboBox{ItemsSource=new[]{L.T("En ligne (Open-Meteo)","Online (Open-Meteo)"),L.T("Hors ligne (catalogue intégré)","Offline (built-in catalogue)")},SelectedIndex=0,Margin=new Thickness(0,6,0,2)};Mode=mode;AutomationProperties.SetName(mode,L.T("Mode de recherche","Search mode"));head.Children.Add(mode);
        var notice=new TextBlock{FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,2)};head.Children.Add(notice);
        void UpdateNotice()=>notice.Text=mode.SelectedIndex==0?L.T("Le nom saisi est envoyé à Open-Meteo uniquement lorsque tu recherches.","Only the entered name is sent to Open-Meteo when you search."):L.T("Recherche locale, sans connexion Internet.","Local search, no Internet connection.");
        UpdateNotice();
        var find=new Button{Content=L.T("Rechercher","Search"),Padding=new Thickness(8,5,8,5),Margin=new Thickness(0,5,0,5),IsDefault=true};SearchButton=find;head.Children.Add(find);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap};StatusText=status;head.Children.Add(status);
        var foot=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
        var select=new Button{Content=L.T("Choisir","Select"),IsEnabled=false,Padding=new Thickness(12,5,12,5)};var close=new Button{Content=L.T("Annuler","Cancel"),IsCancel=true,Padding=new Thickness(12,5,12,5),Margin=new Thickness(7,0,0,0)};SelectButton=select;foot.Children.Add(select);foot.Children.Add(close);
        var list=new ListBox{DisplayMemberPath="Label",Margin=new Thickness(0,7,0,8)};Results=list;root.Children.Add(list);
        mode.SelectionChanged+=(_,_)=>{UpdateNotice();list.ItemsSource=null;status.Text="";};
        query.TextChanged+=(_,_)=>{list.ItemsSource=null;status.Text="";};
        list.SelectionChanged+=(_,_)=>select.IsEnabled=list.SelectedItem is Place;
        void Choose(){if(list.SelectedItem is Place p){Selected=p;DialogResult=true;}}
        select.Click+=(_,_)=>Choose();list.MouseDoubleClick+=(_,_)=>Choose();
        find.Click+=async (_,_)=>{
            string text=query.Text.Trim();if(text.Length<2){status.Text=L.T("Deux caractères minimum.","Enter at least two characters.");return;}
            find.IsEnabled=false;query.IsEnabled=false;mode.IsEnabled=false;list.ItemsSource=null;status.Text=L.T("Recherche…","Searching…");
            try{IReadOnlyList<Place> result=mode.SelectedIndex==0
                ?await (service??Online.Value).SearchAsync(text,L.French?"fr":"en",lifetime.Token)
                :await Task.Run(()=>Catalog.Value.Search(text),lifetime.Token);
                if(!IsVisible)return;list.ItemsSource=result;status.Text=result.Count==0?L.T("Aucun résultat. Essaie l’autre mode de recherche ou saisis les coordonnées manuellement.","No results. Try the other search mode or enter coordinates manually."):L.T("Choisis un résultat.","Select a result.");}
            catch(OperationCanceledException) when(lifetime.IsCancellationRequested){}
            catch(Exception){if(IsVisible)status.Text=mode.SelectedIndex==0?L.T("Recherche en ligne indisponible. Essaie le mode hors ligne ou réessaie plus tard.","Online search unavailable. Try offline mode or try again later."):L.T("Base locale indisponible.","Offline index unavailable.");}
            finally{if(IsVisible){find.IsEnabled=true;query.IsEnabled=true;mode.IsEnabled=true;}}
        };
        Loaded+=(_,_)=>query.Focus();
        Closed+=(_,_)=>lifetime.Cancel();
    }
}
