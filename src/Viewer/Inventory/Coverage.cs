// SPDX-License-Identifier: MPL-2.0
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class View {
 Action reloadCoverage;
 Window CoverageWindow(){
  var body=new StackPanel{Margin=new Thickness(22,20,22,24),MaxWidth=925};
  var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Background=Theme.Brush("Paper")};
  var win=new Window{Title="DDO Strongbox — Cache Coverage",Owner=w,Content=scroll,FontSize=14,Width=790,Height=660,
   MinWidth=420,MinHeight=330,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Background=Theme.Brush("Paper"),Foreground=Theme.Brush("Ink")};
  TextBlock Copy(string text,string tone="Ink",int size=14,bool bold=false)=>new TextBlock{
   Text=text,TextWrapping=TextWrapping.Wrap,Foreground=Theme.Brush(tone),FontSize=size,
   FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};
  Border Card(UIElement child)=>new Border{Background=Theme.Brush("Card"),CornerRadius=new CornerRadius(8),
   Margin=new Thickness(0,0,0,12),Padding=new Thickness(17,14,17,14),Child=child};
  void Render(){
   body.Children.Clear();
   var top=new DockPanel{Margin=new Thickness(0,0,0,14)};
   var refresh=Btn("↻   Refresh",async ()=>await Refresh(),"Read the local Trove cache and catalog again");
   refresh.Margin=new Thickness(8,0,0,0);refresh.Background=Theme.Brush("Prime");refresh.Foreground=Theme.Brush("OnPrime");
   DockPanel.SetDock(refresh,Dock.Right);top.Children.Add(refresh);
   top.Children.Add(Copy("Cache Coverage","Ink",23,true));body.Children.Add(top);
   var stats=new UniformGrid{Columns=3};
   void Stat(int number,string title){
    var metric=new StackPanel{Margin=new Thickness(0,0,6,0)};
    metric.Children.Add(Copy(number.ToString("N0"),"Accent",24,true));
    metric.Children.Add(Copy(title,"Muted"));stats.Children.Add(metric);
   }
   Stat(db.Rows.Count,"Cached records");
   Stat(db.CharacterCount,"Characters");
   Stat(db.Notes.Count,db.Notes.Count==1?"Notice":"Notices");
   body.Children.Add(Card(stats));
   var reports=new StackPanel();
   reports.Children.Add(Copy(db.Notes.Count==0?"No cache notices":"Cache notices","Ink",17,true));
   foreach(var notice in db.Notes){
    reports.Children.Add(new Border{BorderBrush=Theme.Brush("Accent"),BorderThickness=new Thickness(3,0,0,0),
     Background=Theme.Brush("Panel"),Padding=new Thickness(12,9,12,9),Margin=new Thickness(0,10,0,0),
     Child=Copy(notice)});
   }
   var advice=Copy("DDO Strongbox shows records saved by Trove across all accounts, before inventory filters. Blank values are unknown. To update missing bank records, open those tabs in game, let Trove save, then refresh here.","Muted");
   advice.Margin=new Thickness(0,12,0,0);reports.Children.Add(advice);
   body.Children.Add(Card(reports));
   var source=new StackPanel();
   source.Children.Add(Copy("Trove cache","Ink",17,true));
   var pathText=Copy(Cache.Root,"Muted");pathText.Margin=new Thickness(0,6,0,5);source.Children.Add(pathText);
   source.Children.Add(Copy("Last read   "+cacheRead.ToString("g"),"Muted"));
   body.Children.Add(Card(source));
   scroll.ScrollToTop();
  }
  Render();reloadCoverage=Render;
  win.Closed+=(s,e)=>reloadCoverage=null;
  return win;
 }
}
