// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class View {
 sealed class Pane {
  public string Key,Label;
  public Window Float;
  public FrameworkElement Content;
  public DockPanel Frame;
  public Button Tab;
  public bool Detached,Prompt;
  public Pane Previous;
 }
 readonly List<Pane> panes=new List<Pane>();
 Pane active,prompt;
 Grid desktop;
 DockPanel workspace,strip;
 WrapPanel tabs;
 Button inventoryTab;
 FrameworkElement inventory;
 Border shade;
 Action reloadHidden,reloadQuest,reloadExceptions,reloadCollector;
 void InitWorkspace(){
  inventory=(FrameworkElement)w.Content;w.Content=null;
  desktop=new Grid();
  workspace=new DockPanel();
  strip=new DockPanel{Background=Theme.Brush("Panel"),Visibility=Visibility.Collapsed};
  DockPanel.SetDock(strip,Dock.Top);
  var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(4,5,6,1)};
  DockPanel.SetDock(actions,Dock.Right);
  actions.Children.Add(Btn("↗  Pop out",()=>Detach(active)));
  actions.Children.Add(Btn("Close",()=>active?.Float.Close()));
  strip.Children.Add(actions);
  tabs=new WrapPanel{Margin=new Thickness(8,5,0,1)};
  inventoryTab=Btn("Inventory",()=>SelectPane(null));
  tabs.Children.Add(inventoryTab);strip.Children.Add(tabs);
  workspace.Children.Add(strip);
  workspace.Children.Add(inventory);
  desktop.Children.Add(workspace);w.Content=desktop;
  w.Closed+=(s,e)=>Application.Current.Shutdown();
 }
 void SelectPane(Pane p){
  if(p!=null&&!panes.Contains(p))p=null;
  if(p!=null&&p.Detached){
   if(p.Float.WindowState==WindowState.Minimized)p.Float.WindowState=WindowState.Normal;
   p.Float.Activate();return;
  }
  active=p;
  Get<DockPanel>("InventoryPage").Visibility=p==null?Visibility.Visible:Visibility.Collapsed;
  void Highlight(Button b,bool selected){
   b.Background=Theme.Brush(selected?"Selected":"Tag");
   b.Foreground=Theme.Brush(selected?"Accent":"Muted");
   b.BorderBrush=Theme.Brush(selected?"Accent":"Line");
  }
  Highlight(inventoryTab,p==null);
  foreach(var item in panes.Where(i=>!i.Prompt)){
   if(!item.Detached)item.Content.Visibility=item==p?Visibility.Visible:Visibility.Collapsed;
   Highlight(item.Tab,item==p);
   item.Tab.Content=item.Label+(item.Detached?"  ↗":"");
  }
  strip.Visibility=panes.Any(i=>!i.Prompt)?Visibility.Visible:Visibility.Collapsed;
  ((StackPanel)strip.Children[0]).Visibility=p==null?Visibility.Collapsed:Visibility.Visible;
  if(p!=null)p.Tab.BringIntoView();
 }
 void OpenPane(string key,Func<Window> create,bool compact=false){
  var existing=panes.FirstOrDefault(i=>i.Key==key);
  if(existing!=null){SelectPane(existing);return;}
  if(compact&&prompt!=null){if(prompt.Detached)prompt.Float.Activate();return;}
  var win=create();
  var p=new Pane{Key=key,Label=win.Title.Replace("DDO Strongbox — ",""),Float=win,
   Content=(FrameworkElement)win.Content,Previous=active,Prompt=compact};
  win.Content=null;
  if(win.Resources!=w.Resources)win.Resources=w.Resources;
  p.Frame=new DockPanel{Background=Theme.Brush("Paper")};
  panes.Add(p);
  win.Closed+=(s,e)=>{
   panes.Remove(p);
   foreach(var other in panes.Where(i=>i.Previous==p))other.Previous=null;
   if(key=="hidden")reloadHidden=null;
   if(key=="quest")reloadQuest=null;
   if(key=="collector")reloadCollector=null;
   if(key=="exceptions")reloadExceptions=null;
   if(p.Prompt){
    if(shade!=null)desktop.Children.Remove(shade);
    shade=null;prompt=null;workspace.IsEnabled=true;
    if(active==null)grid.Focus();
   }else{
    Get<Grid>("Pages").Children.Remove(p.Content);
    tabs.Children.Remove(p.Tab);
    SelectPane(active==p?(p.Previous?.Detached==false?p.Previous:null):active);
   }
  };
  if(compact){
   prompt=p;
   p.Content.KeyDown+=(s,e)=>{if(e.Key==Key.Escape&&!e.Handled){e.Handled=true;win.Close();}};
  }else{
   p.Tab=Btn(p.Label,()=>SelectPane(p),key.StartsWith("compare:")?key.Substring(8):p.Label);
   tabs.Children.Add(p.Tab);
  }
  DockPane(p);
 }
 void Frame(Pane p){
  p.Frame.Children.Clear();
  var bar=new DockPanel{Background=Theme.Brush("Panel"),LastChildFill=true};
  var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(4,6,4,2)};
  actions.Children.Add(Btn(p.Detached?"↙  Dock back":"↗  Pop out",()=>{if(p.Detached)DockPane(p);else Detach(p);}));
  if(!p.Detached)actions.Children.Add(Btn("×",()=>p.Float.Close(),"Close"));
  DockPanel.SetDock(actions,Dock.Right);bar.Children.Add(actions);
  bar.Children.Add(new TextBlock{Text=p.Label,FontWeight=FontWeights.SemiBold,FontSize=15,Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center,Foreground=Theme.Brush("Ink")});
  DockPanel.SetDock(bar,Dock.Top);p.Frame.Children.Add(bar);
  p.Frame.Children.Add(p.Content);
 }
 void DockPane(Pane p){
  if(p.Detached){
   p.Float.Hide();p.Float.Content=null;
   p.Frame.Children.Clear();p.Detached=false;w.Activate();
  }
  if(p.Prompt){
   Frame(p);
   shade=new Border{Background=new SolidColorBrush(System.Windows.Media.Color.FromArgb(135,0,0,0)),
    Child=new Border{Width=p.Float.Width,BorderThickness=new Thickness(1),BorderBrush=Theme.Brush("Edge"),
     VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,
     Child=new ScrollViewer{Content=p.Frame,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}};
   workspace.IsEnabled=false;
   desktop.Children.Add(shade);
  }else{
   Get<Grid>("Pages").Children.Add(p.Content);
   SelectPane(p);
  }
 }
 void Detach(Pane p){
  if(p==null||p.Detached)return;
  if(p.Prompt){
   desktop.Children.Remove(shade);
   ((ScrollViewer)((Border)shade.Child).Child).Content=null;
   shade=null;workspace.IsEnabled=true;
  }else Get<Grid>("Pages").Children.Remove(p.Content);
  p.Detached=true;
  if(!p.Prompt)SelectPane(null);
  Frame(p);
  p.Float.Content=p.Frame;
  p.Float.Show();
  TitleTheme(p.Float,lastDark??true);
  p.Float.Activate();
 }
}
