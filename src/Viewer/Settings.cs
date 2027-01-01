// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;

partial class View {
 const string BuiltIn="Built-in database",Converted="Locally converted database",Automatic="Automatic local import";
 static readonly string[] CatalogChoices={BuiltIn,Converted,Automatic};
 class Preferences {
  public string CatalogSource {get;set;}=BuiltIn;
  public string Appearance {get;set;}="Dark";
  public string Accent {get;set;}="";
  public string Layout {get;set;}
  public string ViewName {get;set;}
  public bool LastView {get;set;}=true;
  public bool Collapse {get;set;}=true;
  public bool Sockets {get;set;}=true;
  public string[] VisibleCategories {get;set;}=new string[0];
 }
 Preferences prefs=new Preferences();
 string SettingsPath=>Path.Combine(profileFolder,"settings.json");
 bool unreadableSettings;
 void ReadPreferences(){
  try{
   var stored=LocalFiles.ReadOptionalJson<Preferences>(SettingsPath);
   if(stored!=null){
    if(stored.VisibleCategories==null)throw new InvalidDataException("Missing category preferences.");
    prefs=stored;
   }
  }catch(Exception error){
   unreadableSettings=true;
   MessageBox.Show("Could not load settings. The original file will be preserved.\n"+error.Message,"DDO Strongbox");
  }
  foreach(var entry in switches)entry.Value.IsChecked=!prefs.VisibleCategories.Contains(entry.Key.ToString());
  query.Gems=prefs.Sockets;
  Appearance();
 }
 bool SavePreferences(Preferences next,Window owner){
  try{
   if(unreadableSettings)throw new IOException("Check "+SettingsPath+" before saving.");
   LocalFiles.WriteJson(SettingsPath,next);
   prefs=next;
   return true;
  }catch(Exception err){MessageBox.Show(owner,err.Message,"Could not save settings");return false;}
 }

 Action syncCategories,refreshCatalogStatus;
 void RememberCategories(){
  var next=serializer.Deserialize<Preferences>(serializer.Serialize(prefs));
  next.VisibleCategories=switches.Where(p=>p.Value.IsChecked!=true).Select(p=>p.Key.ToString()).ToArray();
  if(!unreadableSettings)SavePreferences(next,w);
  syncCategories?.Invoke();
  Filter();
 }
 DockPanel settingsPage;
 void OpenSettings(){
  if(settingsPage!=null){SelectPane(panes.First(i=>i.Key=="settings"));return;}
  Get<Popup>("HiddenMenu").IsOpen=false;
  var win=new Window{Title="Settings",Owner=w,Width=920,Height=730,MinWidth=630,MinHeight=420,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontSize=14,Foreground=Theme.Brush("Ink"),Background=Theme.Brush("Paper")};
  var layout=new DockPanel{Background=Theme.Brush("Paper")};
  bool confirmed=false;
  void ClosePage(){confirmed=true;win.Close();}
  win.Closed+=(s,e)=>{syncCategories=null;refreshCatalogStatus=null;settingsPage=null;previewMode=previewHex=null;Appearance();};
  var title=new DockPanel{Background=Theme.Brush("Card")};
  var back=new Button{Content="←  Back to inventory"};
  back.Background=Theme.Brush("Panel");back.Foreground=Theme.Brush("Ink");
  back.Margin=new Thickness(20,14,18,14);back.Padding=new Thickness(13,8,13,8);
  title.Children.Add(back);
  title.Children.Add(new TextBlock{Text="Settings",FontSize=22,VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold,Foreground=Theme.Brush("Ink")});
  title.Children.Add(new TextBlock{Text="DDO Strongbox   "+Release.Version,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,22,0),Foreground=Theme.Brush("Accent")});
  DockPanel.SetDock(title,Dock.Top);layout.Children.Add(title);
  var footer=new DockPanel{Margin=new Thickness(20,12,20,16),MaxWidth=864};
  DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
  var body=new StackPanel{Margin=new Thickness(20,20,20,0),MaxWidth=864};
  layout.Children.Add(new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=body});
  StackPanel Card(string heading,string hint){
   var stack=new StackPanel();
   body.Children.Add(new Border{Background=Theme.Brush("Card"),CornerRadius=new CornerRadius(7),Padding=new Thickness(18,14,18,14),Margin=new Thickness(0,0,0,10),Child=stack});
   stack.Children.Add(new TextBlock{Text=heading,FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=Theme.Brush("Accent")});
   stack.Children.Add(new TextBlock{Text=hint,Margin=new Thickness(0,3,0,12),Foreground=Theme.Brush("Muted"),TextWrapping=TextWrapping.Wrap});
   return stack;
  }
  var appearance=AppearanceControls(Card("Appearance","Preview Graphite in light or dark mode. Save to keep these colors."));
  var sourceCard=Card("Catalog source","Save settings, then click Refresh in Inventory. Automatic local import reads a nearby DDOBuilderV2 folder.");
  var source=new ComboBox{ItemsSource=CatalogChoices};
  System.Windows.Automation.AutomationProperties.SetName(source,"Catalog source");
  sourceCard.Children.Add(source);
  var status=new TextBlock{Margin=new Thickness(0,8,0,0),TextWrapping=TextWrapping.Wrap,Foreground=Theme.Brush("Muted")};
  sourceCard.Children.Add(status);
  refreshCatalogStatus=()=>status.Text="Active   "+(catalogStatus??"Waiting for inventory");
  refreshCatalogStatus();
  var catalogCard=Card("Effect catalog","Review Trove discoveries and V2 effects, merge aliases, and set local bonus types.");
  var manage=Btn("Manage effects",()=>{if(library!=null)OpenPane("effect-catalog",CatalogWindow);});
  manage.HorizontalAlignment=HorizontalAlignment.Left;manage.IsEnabled=library!=null;
  catalogCard.Children.Add(manage);
  var general=Card("Startup","These defaults apply when you open DDO Strongbox. Saved queries keep their own socket settings.");
  var row=new UniformGrid{Columns=2,Margin=new Thickness(0,0,0,8)};general.Children.Add(row);
  ComboBox Choice(string label,string[] values){
   var stack=new StackPanel{Margin=new Thickness(0,0,10,0)};
   stack.Children.Add(Caption(label));
   var combo=new ComboBox{ItemsSource=values,Margin=new Thickness(0,5,0,0)};
   System.Windows.Automation.AutomationProperties.SetName(combo,label);
   stack.Children.Add(combo);row.Children.Add(stack);return combo;
  }
  var modes=Choice("Panel layout",new[]{"Last used layout"}.Concat(Modes).ToArray());
  var names=views.Saved.Select(v=>v.Name).OrderBy(n=>n).ToArray();
  var viewChoice=Choice("Inventory view",new[]{"Last used view","Default view"}.Concat(names).ToArray());
  CheckBox Toggle(Panel panel,string label){
   var check=new CheckBox{Content=label,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(5,5,3,5)};
   panel.Children.Add(check);return check;
  }
  var collapse=Toggle(general,"Start with the filter builder collapsed");
  var sockets=Toggle(general,"Include socketed augments in effect searches and sorting");
  var inventory=Card("Hide from inventory","Saved changes apply now and on startup. DDO Strongbox also remembers changes made in the inventory dropdown.");
  var categories=new UniformGrid{Columns=3};
  inventory.Children.Add(categories);
  var checks=new Dictionary<Exclusion,CheckBox>();
  foreach(var pair in labels.OrderBy(p=>p.Value)){
   var check=Toggle(categories,pair.Value);
   check.ToolTip=switches[pair.Key].ToolTip;
   checks.Add(pair.Key,check);
  }
  var actions=new WrapPanel{Margin=new Thickness(0,12,0,0)};
  inventory.Children.Add(actions);
  void SetChecks(Func<Exclusion,bool> hidden){
   foreach(var pair in checks)pair.Value.IsChecked=hidden(pair.Key);
  }

  actions.Children.Add(Btn("Show everything",()=>SetChecks(k=>false)));
  actions.Children.Add(Btn("Hide all categories",()=>SetChecks(k=>true)));
  void Populate(Preferences p){
   source.SelectedItem=CatalogChoices.Contains(p.CatalogSource)?p.CatalogSource:BuiltIn;
   appearance.Mode.SelectedItem=Theme.Modes.Contains(p.Appearance)?p.Appearance:"Dark";
   appearance.Code.Text=Theme.Valid(p.Accent)?p.Accent:"";
   modes.SelectedIndex=Array.IndexOf(Modes,p.Layout)+1;
   viewChoice.SelectedIndex=p.LastView?0:Array.FindIndex(names,n=>Fields.Equal(n,p.ViewName))+2;
   collapse.IsChecked=p.Collapse;sockets.IsChecked=p.Sockets;
   SetChecks(k=>!p.VisibleCategories.Contains(k.ToString()));
  }
  Populate(prefs);
  Preferences Form()=>new Preferences{Appearance=(string)appearance.Mode.SelectedItem,Accent=appearance.Hex,Layout=modes.SelectedIndex>0?(string)modes.SelectedItem:null,
    CatalogSource=(string)source.SelectedItem,
    LastView=viewChoice.SelectedIndex==0,ViewName=viewChoice.SelectedIndex>1?(string)viewChoice.SelectedItem:null,
    Collapse=collapse.IsChecked==true,Sockets=sockets.IsChecked==true,
    VisibleCategories=checks.Where(k=>k.Value.IsChecked!=true).Select(k=>k.Key.ToString()).ToArray()};
  // Merge dropdown edits into untouched controls, preserving pending edits in Settings.
  var baseline=Form();
  var lastHidden=Hidden();
  syncCategories=()=>{
   var now=Hidden();
   foreach(var pair in checks){
    bool was=lastHidden.Contains(pair.Key);
    if(was!=now.Contains(pair.Key)&&pair.Value.IsChecked==was)pair.Value.IsChecked=!was;
   }
   lastHidden=now;
   baseline.VisibleCategories=checks.Keys.Where(k=>!now.Contains(k)).Select(k=>k.ToString()).ToArray();
  };
  win.Closing+=(s,e)=>{
   if(confirmed)return;
   if(serializer.Serialize(Form())!=serializer.Serialize(baseline)&&MessageBox.Show(Window.GetWindow(layout)??w,"Discard your unsaved settings?","Back to inventory",
    MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)e.Cancel=true;
  };
  back.Click+=(s,e)=>win.Close();
  layout.KeyDown+=(s,e)=>{
   if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;win.Close();}
  };
  var save=Btn("Save settings",()=>{
   if(!appearance.Valid){appearance.Code.Focus();appearance.Code.SelectAll();return;}
   var next=Form();
   if(!SavePreferences(next,w))return;
   bool changed=switches.Any(pair=>pair.Value.IsChecked!=checks[pair.Key].IsChecked);
   var selected=grid.SelectedItem;
   foreach(var pair in switches)pair.Value.IsChecked=checks[pair.Key].IsChecked;
   ClosePage();
   if(changed){
    Filter();
    if(selected!=null&&grid.Items.Contains(selected)){
     grid.SelectedItem=selected;grid.ScrollIntoView(selected);
    }
   }
  });
  save.Background=Theme.Brush("Prime");save.Foreground=Theme.Brush("OnPrime");save.Margin=new Thickness();save.Padding=new Thickness(14,8,14,8);
  var cancel=Btn("Cancel",ClosePage);
  foreach(var b in new[]{save,cancel}){DockPanel.SetDock(b,Dock.Right);footer.Children.Add(b);}
  var reset=Btn("Restore defaults",()=>Populate(new Preferences()),"Reset this form. Save to confirm.");
  reset.HorizontalAlignment=HorizontalAlignment.Left;footer.Children.Add(reset);
  settingsPage=layout;win.Content=layout;OpenPane("settings",()=>win);
  back.Focus();
 }
}
