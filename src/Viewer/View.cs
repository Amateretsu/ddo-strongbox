// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;

partial class View {
 Window w;
 string profileFolder=LocalFiles.ProfileFolder;
 readonly JavaScriptSerializer serializer=new JavaScriptSerializer();
 bool busy;
 DataGrid grid;
 CheckBox gems;
 Query query=new Query();
 T Get<T>(string name) where T:class => w.FindName(name) as T;
 ComboBox Box(string k)=>Get<ComboBox>(k);
 TextBox Quick=>Get<TextBox>("QuickName");
 static string NormalName(string text)=>(text??"").Trim().Replace('’','\'');
 void Hook(string name,Action action){Get<Button>(name).Click+=(s,e)=>action();}
 View(){
  w=(Window)XamlReader.Load(Assembly.GetExecutingAssembly().GetManifestResourceStream("View.xaml"));
  w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width-16);
  w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height-16);
  grid=Get<DataGrid>("Results");gems=Get<CheckBox>("Gems");
  WatchAppearance();InitWorkspace();
  w.Title+="    "+Release.Version;
  StyleLists(grid);InitExclusions();InitEffectSort();InitViews();
  RowMenu(grid,o=>o is Item x&&Exempt(x)?ExceptionAction(x,false):null);
  grid.SelectionChanged+=(s,e)=>{if(!updatingGrid)Detail();};

  Box("World").SelectionChanged+=(s,e)=>Scope();
  Hook("Settings",OpenSettings);
  Hook("ClearName",()=>{Quick.Clear();Quick.Focus();});
  Get<Button>("ClearName").Visibility=Visibility.Collapsed;
  Quick.TextChanged+=(s,e)=>{
   Get<TextBlock>("NameHint").Visibility=Quick.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
   Get<Button>("ClearName").Visibility=Quick.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
   Filter(true);
  };
  w.PreviewKeyDown+=(s,e)=>{
   if(active!=null||prompt!=null&&!prompt.Detached)return;
   if(e.Key==System.Windows.Input.Key.OemComma&&System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control){
    e.Handled=true;OpenSettings();return;
   }
   if(e.Key==System.Windows.Input.Key.F&&System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control){
    Quick.Focus();Quick.SelectAll();e.Handled=true;
   }else if(e.Key==System.Windows.Input.Key.Escape&&Quick.Text.Length>0&&!(e.OriginalSource is ComboBox)&&!(e.OriginalSource is TextBox tb&&tb!=Quick)){
    Quick.Clear();e.Handled=true;
   }
  };
  Box("Owner").SelectionChanged+=(s,e)=>Scope();
  Box("Place").SelectionChanged+=(s,e)=>Scope();
  gems.Click+=(s,e)=>Scope();
  Hook("Notes",()=>{if(db!=null)OpenPane("coverage",CoverageWindow);});

  Hook("Clear",()=>{ClearQuick();Quick.Clear();Apply(new Query(),null);});
  Hook("ShowRules",()=>Box("LayoutMode").SelectedItem=Stacked);
  Hook("QuickMode",()=>ChooseMode(true,quickMode&&!folded));
  Hook("Fold",()=>ChooseMode(false,!quickMode&&!folded));
  Hook("Examples",Examples);
  Hook("Compare",Compare);
  Get<DockPanel>("TopBar").SizeChanged+=(s,e)=>{
   bool compact=e.NewSize.Width<1220;
   Get<StackPanel>("Brand").Visibility=e.NewSize.Width<1080?Visibility.Collapsed:Visibility.Visible;
   Get<Button>("Refresh").Content=e.NewSize.Width<910?"↻":"↻   Refresh";
   Get<Button>("Refresh").ToolTip="Refresh inventory";
   System.Windows.Automation.AutomationProperties.SetName(Get<Button>("Refresh"),"Refresh");
   Get<TextBlock>("LayoutLabel").Visibility=compact?Visibility.Collapsed:Visibility.Visible;
   Get<Border>("QuickBox").Width=compact?185:255;
   Get<TextBlock>("NameHint").Text=compact?"Find item by name":"Find item by name   (Ctrl+F)";
   Get<Button>("Refresh").Padding=compact?new Thickness(10,8,10,8):new Thickness(18,8,18,8);
   Get<TextBlock>("Status").Visibility=e.NewSize.Width<1100?Visibility.Collapsed:Visibility.Visible;
  };
  Hook("Loot",()=>{if(db!=null)OpenPane("quest",LootWindow);});
  Hook("Collector",()=>{if(db!=null)OpenPane("collector",CollectorWindow);});
  grid.MouseDoubleClick+=(s,e)=>{if(ItemsControl.ContainerFromElement(grid,e.OriginalSource as DependencyObject) is DataGridRow)Compare();};
  Hook("Saved",Saved);
  Hook("Save",Save);
  Hook("Refresh",async ()=>await Refresh());
 }
 static Brush Color(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex);
 static Thickness Gap=>new Thickness(0,0,7,0);
 Button Btn(string caption,Action click,string help=null){
  var b=new Button{Content=caption,Margin=Gap,Padding=new Thickness(11,5,11,5),ToolTip=help};
  b.Click+=(s,e)=>click();return b;
 }
 TextBlock Caption(string text)=>new TextBlock{Text=text,Margin=Gap,VerticalAlignment=VerticalAlignment.Center,Foreground=Theme.Brush("Muted"),FontWeight=FontWeights.SemiBold};
 MenuItem Entry(string label,Action click){
  var m=new MenuItem{Header=new TextBlock{Text=label},Padding=new Thickness(8,4,14,4)};
  m.Click+=(s,e)=>click();return m;
 }
 void Menu(Button b,IEnumerable<MenuItem> entries){
  var menu=new ContextMenu{Resources=w.Resources,Background=Theme.Brush("Card"),Foreground=Theme.Brush("Ink"),PlacementTarget=b,Placement=PlacementMode.Bottom,FontSize=14};
  foreach(var entry in entries)menu.Items.Add(entry);
  menu.IsOpen=true;
 }
 static void ShiftWheel(object sender,System.Windows.Input.MouseWheelEventArgs e){
  var viewer=(ScrollViewer)sender;
  if(e.Delta==0 || viewer.ScrollableWidth<=0 ||
     viewer.HorizontalScrollBarVisibility==ScrollBarVisibility.Disabled ||
     (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift)==0)return;
  // DataGrid horizontal offsets are in device-independent pixels, even with row virtualization.
  viewer.ScrollToHorizontalOffset(viewer.HorizontalOffset - 72.0*e.Delta/120.0);
  e.Handled=true;
 }

 [STAThread] static void Main(string[] args){
  try{
   var app=new Application();
   EventManager.RegisterClassHandler(typeof(ScrollViewer),UIElement.PreviewMouseWheelEvent,
    new System.Windows.Input.MouseWheelEventHandler(ShiftWheel));
   var v=new View();
   v.ReadPreferences();
   v.InitLayout(false);
   v.ReadExceptions();
   v.ReadSaved();
   v.ReadViews();
   v.w.Loaded+=async(s,e)=>await v.Refresh();
   app.Run(v.w);
  }catch(Exception ex){MessageBox.Show(ex.Message,"DDO Strongbox");}
 }
}
