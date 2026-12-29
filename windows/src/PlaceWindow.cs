using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
namespace MeteoWindows;
internal sealed class PlaceWindow:Window
{
    internal static readonly Lazy<Places> Catalog=new(Places.Open);
    public Place? Selected{get;private set;}
    public PlaceWindow(){
        Title=L.T("Rechercher une ville","Find a city");Width=470;Height=415;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        var root=new DockPanel{Margin=new Thickness(15)};Content=root;
        var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
        head.Children.Add(new TextBlock{Text=L.T("Nom de la ville (recherche locale, sans connexion)","City name (offline search)"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,5)});
        var query=new TextBox{Padding=new Thickness(6)};head.Children.Add(query);
        var find=new Button{Content=L.T("Rechercher","Search"),Padding=new Thickness(8,5,8,5),Margin=new Thickness(0,5,0,5),IsDefault=true};head.Children.Add(find);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap};head.Children.Add(status);
        var foot=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
        var select=new Button{Content=L.T("Choisir","Select"),IsEnabled=false,Padding=new Thickness(12,5,12,5)};var close=new Button{Content=L.T("Annuler","Cancel"),IsCancel=true,Padding=new Thickness(12,5,12,5),Margin=new Thickness(7,0,0,0)};foot.Children.Add(select);foot.Children.Add(close);
        var list=new ListBox{DisplayMemberPath="Label",Margin=new Thickness(0,7,0,8)};root.Children.Add(list);
        list.SelectionChanged+=(_,_)=>select.IsEnabled=list.SelectedItem is Place;
        void Choose(){if(list.SelectedItem is Place p){Selected=p;DialogResult=true;}}
        select.Click+=(_,_)=>Choose();list.MouseDoubleClick+=(_,_)=>Choose();
        find.Click+=async (_,_)=>{
            string text=query.Text.Trim();if(text.Length<2){status.Text=L.T("Deux caractères minimum.","Enter at least two characters.");return;}
            find.IsEnabled=false;query.IsEnabled=false;list.ItemsSource=null;status.Text=L.T("Recherche…","Searching…");
            try{var result=await Task.Run(()=>Catalog.Value.Search(text));if(!IsVisible)return;list.ItemsSource=result;status.Text=result.Count==0?L.T("Aucun résultat. Tu peux saisir des coordonnées manuellement.","No results. You can enter coordinates manually."):L.T("Choisis un résultat.","Select a result.");}
            catch(Exception){status.Text=L.T("Base locale indisponible.","Offline index unavailable.");}
            finally{find.IsEnabled=true;query.IsEnabled=true;}
        };
        Loaded+=(_,_)=>query.Focus();
    }
}
