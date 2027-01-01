// SPDX-License-Identifier: MPL-2.0
using System.Web.Script.Serialization;
using System.Windows.Controls.Primitives;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Collections.Generic;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Media;

partial class View {
 Window w;
 Cache db;

 bool busy;
 DataGrid grid;
 CheckBox gems;
 Query query=new Query();
 Dictionary<string,string[]> lists=new Dictionary<string,string[]>();
 Dictionary<string,Query> saved=new Dictionary<string,Query>(StringComparer.OrdinalIgnoreCase);
 string current;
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
  grid.SelectionChanged+=(s,e)=>Detail();

  Box("World").SelectionChanged+=(s,e)=>Scope();
  Hook("Settings",OpenSettings);
  Hook("ClearName",()=>{Quick.Clear();Quick.Focus();});
  Get<Button>("ClearName").Visibility=Visibility.Collapsed;
  Quick.TextChanged+=(s,e)=>{
   Get<TextBlock>("NameHint").Visibility=Quick.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
   Get<Button>("ClearName").Visibility=Quick.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
   Filter();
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
   bool compact=e.NewSize.Width<1050;
   Get<Button>("Refresh").Content=e.NewSize.Width<910?"↻":"↻   Refresh";
   Get<Button>("Refresh").ToolTip="Refresh inventory";
   System.Windows.Automation.AutomationProperties.SetName(Get<Button>("Refresh"),"Refresh");
   Get<TextBlock>("LayoutLabel").Visibility=compact?Visibility.Collapsed:Visibility.Visible;
   Get<Border>("QuickBox").Width=compact?185:255;
   Get<TextBlock>("NameHint").Text=compact?"Find item by name":"Find item by name   (Ctrl+F)";
   Get<Button>("Refresh").Padding=compact?new Thickness(10,8,10,8):new Thickness(18,8,18,8);
   Get<TextBlock>("Status").Visibility=e.NewSize.Width<980?Visibility.Collapsed:Visibility.Visible;
  };
  Hook("Loot",()=>{if(db!=null)OpenPane("quest",LootWindow);});
  grid.MouseDoubleClick+=(s,e)=>{if(ItemsControl.ContainerFromElement(grid,e.OriginalSource as DependencyObject) is DataGridRow)Compare();};
  Hook("Saved",Saved);
  Hook("Save",Save);
  Hook("Refresh",async ()=>await Refresh());
 }
 async Task Refresh(){
  w.IsEnabled=false;
  Get<TextBlock>("Status").Text="Reading Trove…";
  try{Load(await Task.Run(()=>new Cache()));}
  catch(Exception e){Get<Button>("Notes").IsEnabled=db!=null;Get<TextBlock>("Status").Text="Could not refresh"; MessageBox.Show(w,e.Message,"Vault");}
  finally{w.IsEnabled=true;}
 }
 void Load(Cache cache){
  cacheRead=DateTime.Now;busy=true; db=cache; Get<Button>("Notes").IsEnabled=true;
  var r=db.Rows;

  IndexLoot();reloadQuest?.Invoke();
  ExclusionCounts(r);
  foreach(string key in Fields.Names){
   var options=key=="Effect"?r.SelectMany(x=>x.Built.Concat(x.Slotted)).Select(b=>b.Label):r.SelectMany(x=>Fields.Values(x,key));
   if(key=="Expansion / pack")options=drops.Select(d=>d.Pack);
   if(key=="Quest / source")options=drops.Where(d=>d.Quest!="Unknown source").Select(d=>d.GroupName);
   lists[key]=options.Where(t=>!string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t=>t,StringComparer.OrdinalIgnoreCase).ToArray();
  }
  Get<TextBlock>("Status").Text=string.Join(", ",r.Select(x=>x.World.Split('/')[0].Trim()).Distinct())+"    /    "+r.Where(x=>x.Owner!=null).Select(x=>x.Owner).Distinct().Count()+" characters    /    Read "+DateTime.Now.ToString("HH:mm");
  Dividers(Get<TextBlock>("Status"),true);
  Get<Button>("Notes").Content=db.Notes.Count==0?"Cache info":"⚠  "+db.Notes.Count;

  SetupQuick();Apply(query,current);reloadCoverage?.Invoke();
 }

 Action reloadCoverage;
 DateTime cacheRead;
 Window CoverageWindow(){
  var body=new StackPanel{Margin=new Thickness(22,20,22,24),MaxWidth=925};
  var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Background=Theme.Brush("Paper")};
  var win=new Window{Title="Vault — Cache Coverage",Owner=w,Content=scroll,FontSize=14,Width=790,Height=660,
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
   Stat(db.Rows.Where(i=>i.Owner!=null).Select(i=>new{i.World,i.Owner}).Distinct().Count(),"Characters");
   Stat(db.Notes.Count,db.Notes.Count==1?"Notice":"Notices");
   body.Children.Add(Card(stats));
   var reports=new StackPanel();
   reports.Children.Add(Copy(db.Notes.Count==0?"No cache notices":"Cache notices","Ink",17,true));
   foreach(var notice in db.Notes){
    reports.Children.Add(new Border{BorderBrush=Theme.Brush("Accent"),BorderThickness=new Thickness(3,0,0,0),
     Background=Theme.Brush("Panel"),Padding=new Thickness(12,9,12,9),Margin=new Thickness(0,10,0,0),
     Child=Copy(notice)});
   }
   var advice=Copy("Vault shows records saved by Trove across all accounts, before inventory filters. Blank values are unknown. To update missing bank records, open those tabs in game, let Trove save, then refresh here.","Muted");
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


 sealed class DropChoice {
  public readonly string Name,Key,Type;
  public readonly bool IsItem,Other;
  public DropChoice(string name,bool item,bool other){
   Name=name;Key=NormalName(name);IsItem=item;Other=other;
   Type=item?"Item":other?"Source":"Quest";
  }
 }
 public class Drop : QuestCatalog.Entry {
  internal string ItemKey,QuestKey;
  public string GroupName=>Other?"Other / "+Quest:Quest;
  public string PackLabel=>Pack??"Unassigned";
  public List<Item> Exact,Possible;
  public string Status=>Exact.Count>0?Exact.Count+" cached"+(Possible.Count>0?" + ?":""):Possible.Count>0?"Possible":"Not cached";
  public string Best=>Exact.Any(x=>Power(x)>0)?"+"+Exact.Max(Power):"";
  public string Reaper=>string.Join(" / ",Exact.Select(x=>x.Reaper).Where(s=>s!="").Distinct());
  public string Review {get;set;}
 }
 List<Drop> drops;
 string catalogStatus;
 void IndexLoot(){
  imageCache.Clear();
  drops=new List<Drop>();
  QuestCatalog catalog;
  try{
   if(!File.Exists(QuestCatalog.DefaultFile)){
    catalogStatus="No catalog. Run Vault-Catalog-Converter.exe, then click Refresh in Inventory.";
    return;
   }
   catalog=QuestCatalog.Read(QuestCatalog.DefaultFile);
  }catch(Exception ex){
   catalogStatus="Could not load the local catalog. Run the converter again, then refresh.";
   db.Notes.Add(catalogStatus+" "+ex.Message);return;
  }
  var byName=db.Rows.ToLookup(x=>x.Name,StringComparer.OrdinalIgnoreCase);
  var ambiguous=new HashSet<Item>();
  foreach(var entry in catalog.Items){
   var d=new Drop{Name=entry.Name,Icon=entry.Icon,Kind=entry.Kind,Source=entry.Source,Pack=entry.Pack,Quest=entry.Quest,ML=entry.ML,Other=entry.Other};
   var items=byName[d.Name];
   d.Exact=items.Where(x=>x.MinimumLevel==d.ML).OrderByDescending(Power).ThenByDescending(x=>x.Reaper.Length).ToList();
   d.Possible=items.Where(x=>!x.MinimumLevel.HasValue).ToList();
   foreach(var x in d.Exact){
    if(d.Icon!=null&&!ambiguous.Contains(x)){
     if(x.LocalIcon!=null&&x.LocalIcon!=d.Icon){x.LocalIcon=null;ambiguous.Add(x);}
     else x.LocalIcon=d.Icon;
    }
    if(d.Quest!="Unknown source")x.Quests.Add(d.GroupName);
    if(d.Pack!=null)x.Packs.Add(d.Pack);
   }
   d.ItemKey=NormalName(d.Name);d.QuestKey=NormalName(d.Quest);
   string flag=Flag(d.Exact);
   d.Review=flag.Contains("Trade-off")?"Trade-off":flag.Contains("Different")?"Compare":"";
   drops.Add(d);
  }
  catalogStatus=$"Local catalog   /   {drops.Count:N0} items   /   All cached characters and banks";
 }
 Window LootWindow(){
  var host=new DockPanel{Background=Theme.Brush("Paper")};
  var win=new Window{Foreground=Theme.Brush("Ink"),Title="Vault — Quest Search",Owner=w,Resources=w.Resources,Width=Math.Min(1280,w.ActualWidth),Height=Math.Min(820,w.ActualHeight),MinWidth=800,MinHeight=550,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=new Border{Padding=new Thickness(16),Background=Theme.Brush("Paper"),Child=host},FontSize=14,Background=Theme.Brush("Paper")};
  void Top(UIElement v){DockPanel.SetDock(v,Dock.Top);host.Children.Add(v);}
  Top(new TextBlock{Text="Quest Search",FontSize=23,FontWeight=FontWeights.SemiBold,Foreground=Theme.Brush("Accent")});
  var info=Caption(catalogStatus);
  Dividers(info);info.Margin=new Thickness(0,4,0,11);info.TextWrapping=TextWrapping.Wrap;Top(info);
  var bar=new WrapPanel();Top(bar);
  var pack=new ComboBox{Width=228,Margin=Gap};
  var quest=new ComboBox{Width=255,Margin=Gap,IsEditable=false,IsTextSearchEnabled=true};
  bar.Children.Add(Caption("Pack"));bar.Children.Add(pack);bar.Children.Add(Caption("Quest / source"));bar.Children.Add(quest);
  var search=new TextBox{Width=236,Padding=new Thickness(7,4,7,4),Margin=Gap,VerticalContentAlignment=VerticalAlignment.Center,ToolTip="Search all quest and item names (Ctrl+F). Use arrows and Enter to select. Esc dismisses suggestions or clears the search."};
  System.Windows.Automation.AutomationProperties.SetName(search,"Search all quests and items");
  bar.Children.Add(Caption("Find quest or item"));bar.Children.Add(search);
  var clear=Btn("Clear",()=>{search.Clear();search.Focus();});bar.Children.Add(clear);
  var count=Caption("");count.Margin=new Thickness(0,10,0,7);Top(count);
  var gridPanel=new Grid();
  gridPanel.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1.4,GridUnitType.Star),MinHeight=95});
  gridPanel.RowDefinitions.Add(new RowDefinition{Height=new GridLength(9)});
  gridPanel.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star),MinHeight=125});
  host.Children.Add(gridPanel);
  var list=Table("Item|Name|270","ML|ML|50","Quest / source|GroupName|204","Copies|Status|102","Mythic max|Best|108","Review|Review|98","Reaper across copies|Reaper|365","Type|Kind|118","Source|Source|490");
  list.Columns[2].Visibility=Visibility.Collapsed;gridPanel.Children.Add(list);
  var split=new GridSplitter{HorizontalAlignment=HorizontalAlignment.Stretch,Background=Brushes.Transparent};
  Grid.SetRow(split,1);gridPanel.Children.Add(split);
  var bottom=new DockPanel();Grid.SetRow(bottom,2);gridPanel.Children.Add(bottom);
  var label=new TextBlock{TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold,FontSize=16,Foreground=Theme.Brush("Accent"),Margin=new Thickness(0,0,0,4)};
  var note=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,7)};
  DockPanel.SetDock(label,Dock.Top);DockPanel.SetDock(note,Dock.Top);
  bottom.Children.Add(label);bottom.Children.Add(note);
  var table=Table("Match|Certainty|93","ML|MinimumLevel|50","Mythic|Mythic|82","Exact Reaper effect|Reaper|375","Character|Owner|175","Storage / tab|Place|240","Effects|Summary|750");bottom.Children.Add(table);
  list.SelectionChanged+=(s,e)=>{
   var d=list.SelectedItem as Drop;if(d==null)return;
   label.Text=d.Name+"    /    "+Flag(d.Exact);
   note.Text=d.PackLabel+"   /   "+(d.Other?"Other source   /   ":"")+(d.Source.Length==0?"Unknown source":d.Source)+(d.Possible.Count>0?"    /    Possible matches with blank ML are excluded from confirmed counts and bonuses.":"");
   Dividers(label);Dividers(note);
   table.ItemsSource=d.Exact.Concat(d.Possible).ToList();
  };
  // Keep suggestions independent of the two grids. Delay only the expensive grid updates.
  var suggestions=new ListBox{Focusable=false,MaxHeight=300,Width=378,Resources=w.Resources,
    Background=Theme.Brush("Card"),BorderBrush=Theme.Brush("Edge"),Foreground=Theme.Brush("Ink")};
  ScrollViewer.SetHorizontalScrollBarVisibility(suggestions,ScrollBarVisibility.Disabled);
  var popup=new Popup{PlacementTarget=search,Placement=PlacementMode.Bottom,VerticalOffset=3,
    HorizontalOffset=-142,Child=suggestions,Focusable=false,StaysOpen=true,AllowsTransparency=true};
  System.Windows.Automation.AutomationProperties.SetName(suggestions,"Matching quests, sources and items");
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(140)};
  bool rebuilding=false,committing=false;
  DropChoice chosen=null;
  List<DropChoice> options=new List<DropChoice>();
  List<Drop> ordered=new List<Drop>();
  void CloseHints(){popup.IsOpen=false;}
  void Suggest(){
   string term=NormalName(search.Text);
   if(term.Length==0||!search.IsVisible||!search.IsKeyboardFocusWithin||chosen!=null){CloseHints();return;}
   var names=options.Where(o=>o.Key.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)
    .OrderBy(o=>Fields.Equal(o.Key,term)?0:o.Key.StartsWith(term,StringComparison.OrdinalIgnoreCase)?1:2);
   var result=new List<DropChoice>();
   // Leave space for both quests and items when one kind has many hits.
   var best=new List<DropChoice>();
   int items=0,sources=0;
   foreach(var option in names){
    if(best.Count<8)best.Add(option);
    if(option.IsItem?items<4:sources<4){
     result.Add(option);
     if(option.IsItem)items++;else sources++;
    }
    if(result.Count==8)break;
   }
   foreach(var extra in best)if(result.Count<8&&!result.Contains(extra))result.Add(extra);
   suggestions.Items.Clear();
   foreach(var option in result){
    var row=new DockPanel();
    row.Children.Add(new TextBlock{Text=option.Type,Width=66,FontSize=12,VerticalAlignment=VerticalAlignment.Center,Foreground=Theme.Brush("Muted")});
    row.Children.Add(new TextBlock{Text=option.Name,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Theme.Brush("Ink")});
    var hint=new ListBoxItem{Content=row,Tag=option,ToolTip=option.Name,Focusable=false,Cursor=System.Windows.Input.Cursors.Hand};
    hint.PreviewMouseLeftButtonDown+=(s,e)=>{e.Handled=true;Accept(option);};
    suggestions.Items.Add(hint);
   }
   popup.IsOpen=result.Count>0;
  }
  void Accept(DropChoice option){
   timer.Stop();CloseHints();
   chosen=option;committing=true;
   search.Text=option.Name;search.CaretIndex=search.Text.Length;
   committing=false;ShowList();search.Focus();
  }
  void UpdateControls(){
   bool global=NormalName(search.Text).Length>0;
   pack.IsEnabled=quest.IsEnabled=!global;
   clear.IsEnabled=search.Text.Length>0;
  }
  void ShowList(){
   timer.Stop();UpdateControls();
   string term=NormalName(search.Text);
   bool global=term.Length>0;
   list.Columns[2].Visibility=global?Visibility.Visible:Visibility.Collapsed;
   if(drops.Count==0||(!global&&quest.SelectedIndex<=0)){
    list.ItemsSource=null;table.ItemsSource=null;
    label.Text=note.Text="";
    count.Text=drops.Count==0?"":"Choose a quest or source, or type a quest or item name.";
    return;
   }
   var records=new List<Drop>();
   var partial=new List<Drop>();
   foreach(var d in ordered){
    if(!global){
     if(d.GroupName==(string)quest.SelectedItem&&(pack.SelectedIndex==0||d.PackLabel==(string)pack.SelectedItem))records.Add(d);
    }else if(chosen!=null){
     if(chosen.IsItem?Fields.Equal(d.ItemKey,chosen.Key):Fields.Equal(d.QuestKey,chosen.Key)&&d.Other==chosen.Other)records.Add(d);
    }else if(Fields.Equal(d.ItemKey,term)||Fields.Equal(d.QuestKey,term))records.Add(d);
    else if(d.ItemKey.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0||d.QuestKey.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)partial.Add(d);
   }
   records.AddRange(partial);
   var scope=chosen!=null?chosen.Type+"   /   All packs":global?"Searching all packs and quests":"";
   count.Text=(global?scope+"    /    ":"")+$"{records.Count} listed drops    /    {records.Count(d=>d.Exact.Count>0)} matched by name and ML    /    {records.Count(d=>d.Review!="")} to compare";
   Dividers(count);list.ItemsSource=records;
   if(records.Count>0){list.SelectedIndex=0;list.ScrollIntoView(records[0]);}
   else{label.Text="No matching quest or item names";note.Text="Try part of a name or clear the search.";table.ItemsSource=null;}
  }
  void Populate(){
   var selected=quest.SelectedItem as string;
   var choices=new[]{"None"}.Concat(ordered.Where(d=>pack.SelectedIndex==0||d.PackLabel==(string)pack.SelectedItem)
    .Select(d=>d.GroupName).Distinct().OrderBy(n=>n.StartsWith("Other / ")).ThenBy(n=>n)).ToArray();
   rebuilding=true;
   quest.ItemsSource=choices;
   quest.SelectedIndex=Math.Max(0,Array.IndexOf(choices,selected));
   rebuilding=false;ShowList();
  }
  void Rebuild(){
   CloseHints();timer.Stop();
   ordered=drops.OrderBy(d=>d.Quest).ThenBy(d=>d.ML).ThenBy(d=>d.Name).ToList();
   options=ordered.SelectMany(d=>new[]{new DropChoice(d.Name,true,false),new DropChoice(d.Quest,false,d.Other)})
    .GroupBy(o=>new{o.Type,o.Key}).Select(g=>g.First()).OrderBy(o=>o.Name,StringComparer.OrdinalIgnoreCase).ToList();
   info.Text=catalogStatus;Dividers(info);
   var selected=pack.SelectedItem as string;
   var choices=new[]{"All packs"}.Concat(drops.Select(d=>d.PackLabel).Distinct().OrderBy(s=>s)).ToArray();
   rebuilding=true;
   pack.ItemsSource=choices;pack.SelectedIndex=Math.Max(0,Array.IndexOf(choices,selected));
   bar.IsEnabled=drops.Count!=0;Populate();
  }
  timer.Tick+=(s,e)=>ShowList();
  pack.SelectionChanged+=(s,e)=>{if(!rebuilding)Populate();};
  quest.SelectionChanged+=(s,e)=>{if(!rebuilding)ShowList();};
  search.TextChanged+=(s,e)=>{
   if(committing)return;
   chosen=null;timer.Stop();UpdateControls();Suggest();
   if(NormalName(search.Text).Length==0)ShowList();else timer.Start();
  };
  search.LostKeyboardFocus+=(s,e)=>CloseHints();
  search.IsVisibleChanged+=(s,e)=>{if(!search.IsVisible)CloseHints();};
  Window owner=null;
  void Dismiss(object sender,EventArgs e)=>CloseHints();
  host.Unloaded+=(s,e)=>{
   CloseHints();timer.Stop();
   if(owner!=null){owner.Deactivated-=Dismiss;owner.LocationChanged-=Dismiss;owner=null;}
  };
  host.Loaded+=(s,e)=>{
   owner=Window.GetWindow(host);
   if(owner!=null){owner.Deactivated+=Dismiss;owner.LocationChanged+=Dismiss;}
   search.Focus();if(search.Text.Length!=0)ShowList();
  };
  host.PreviewMouseDown+=(s,e)=>{if(!search.IsMouseOver)CloseHints();};
  host.PreviewKeyDown+=(s,e)=>{
   if(e.Key==System.Windows.Input.Key.F&&System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control){
    search.Focus();search.SelectAll();e.Handled=true;return;
   }
   if(e.Key==System.Windows.Input.Key.Escape&&popup.IsOpen){CloseHints();e.Handled=true;return;}
   if(e.Key==System.Windows.Input.Key.Escape&&search.Text.Length>0){search.Clear();e.Handled=true;return;}
   if(!search.IsKeyboardFocusWithin)return;
   if(e.Key==System.Windows.Input.Key.Down||e.Key==System.Windows.Input.Key.Up){
    if(!popup.IsOpen)Suggest();
    if(!popup.IsOpen)return;
    int n=suggestions.Items.Count,i=suggestions.SelectedIndex;
    suggestions.SelectedIndex=e.Key==System.Windows.Input.Key.Down?(i+1)%n:i<=0?n-1:i-1;
    suggestions.ScrollIntoView(suggestions.SelectedItem);e.Handled=true;
   }else if(e.Key==System.Windows.Input.Key.Enter){
    if(popup.IsOpen){
     var entry=(ListBoxItem)suggestions.Items[Math.Max(0,suggestions.SelectedIndex)];
     Accept((DropChoice)entry.Tag);
    }else ShowList();
    e.Handled=true;
   }
  };
  Rebuild();reloadQuest=Rebuild;return win;


 }



 static int Power(Item x)=>x.Boosts.DefaultIfEmpty(0).Max();
 static string Flag(List<Item> rows){
  if(rows.Count==0)return "No cached match";
  int best=rows.Max(Power);
  var top=rows.Where(x=>Power(x)==best).ToList();
  bool trade=rows.Any(x=>Power(x)<best&&x.Reaper!=""&&!top.Any(y=>y.Reaper==x.Reaper));
  bool diff=rows.Where(x=>x.Reaper!="").Select(x=>x.Reaper).Distinct().Count()>1;
  return (best>0?"Highest Mythic +"+best:"No Mythic recorded")+(trade?"   /   Trade-off — a lower Mythic copy has a different or additional Reaper effect":diff?"   /   Different Reaper effects":"");
 }
 List<Item> Copies(string name,int? ml)=>db.Rows.Where(x=>Fields.Equal(x.Name,name)&&x.MinimumLevel==ml).OrderByDescending(Power).ThenByDescending(x=>x.Reaper.Length).ToList();
 DataGrid Table(params string[] columns){
  var g=new DataGrid{IsReadOnly=true,AutoGenerateColumns=false,CanUserAddRows=false,SelectionMode=DataGridSelectionMode.Single,HeadersVisibility=DataGridHeadersVisibility.Column,RowHeight=35,GridLinesVisibility=DataGridGridLinesVisibility.None,Background=Theme.Brush("Card"),AlternatingRowBackground=Theme.Brush("Panel"),BorderThickness=new Thickness(0)};
  foreach(string spec in columns){
   var c=spec.Split('|');
   g.Columns.Add(new DataGridTextColumn{Header=c[0],Binding=new System.Windows.Data.Binding(c[1]),Width=new DataGridLength(double.Parse(c[2]))});
  }
  StyleLists(g);return g;
 }
 DataGrid CopyTable()=>Table("Mythic|Mythic|82","Reaper effect|Reaper|372","Character|Owner|190","Storage / tab|Place|220","Binding|Binding|170","Effects|Summary|750");
 void Compare(){
  if(!(grid.SelectedItem is Item item))return;
  var rows=Copies(item.Name,item.MinimumLevel);
  var host=new DockPanel{Background=Theme.Brush("Paper"),Margin=new Thickness(16)};
  var title=new TextBlock{Text=item.Name+"    /    ML "+(item.MinimumLevel?.ToString()??"—")+"    /    "+rows.Count+" matching records",FontSize=20,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};
  Dividers(title);var note=Caption(Flag(rows));Dividers(note);note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,8,0,10);
  var hint=Caption("Same name and minimum level across all cached storage. Blank bonuses are unrecorded. Check item effects for variants.");hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new Thickness(0,10,0,0);
  DockPanel.SetDock(title,Dock.Top);DockPanel.SetDock(note,Dock.Top);DockPanel.SetDock(hint,Dock.Bottom);
  host.Children.Add(title);host.Children.Add(note);host.Children.Add(hint);
  var table=CopyTable();table.ItemsSource=rows;host.Children.Add(table);
  OpenPane("compare:"+item.Name+" / ML "+item.MinimumLevel,()=>new Window{Foreground=Theme.Brush("Ink"),Title="Vault — Compare copies",Owner=w,Resources=w.Resources,Width=Math.Min(1140,w.ActualWidth),Height=415,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=host,FontSize=14,Background=Theme.Brush("Paper")});
 }


 void Scope(){
  if(busy||db==null)return;
  query.World=Box("World").SelectedIndex>0?Box("World").SelectedItem as string:null;
  query.Owner=Box("Owner").SelectedIndex>0?Box("Owner").SelectedItem as string:null;
  query.Place=Box("Place").SelectedIndex>0?Box("Place").SelectedItem as string:null;
  query.Gems=gems.IsChecked==true;Filter();
 }
 void Apply(Query q,string name){
  if(db==null)return;busy=true;query=q;current=name;
  Get<TextBlock>("Current").Text=name??"";
  void Set(string key,string field,string label,string value){
   var b=Box(key);
   b.ItemsSource=new[]{label}.Concat(lists[field]).Concat(value==null?new string[0]:new[]{value}).Distinct().ToArray();
   b.SelectedItem=value??label;
  }
  Set("World","Server / account","All servers / accounts",q.World);
  Set("Owner","Character","All characters",q.Owner);Set("Place","Storage","All storage",q.Place);
  gems.IsChecked=q.Gems;
  busy=false;Draw();
 }
 StackPanel Host=>Get<StackPanel>("Builder");
 void Draw(){
  busy=true;
  last.Clear();Host.Children.Clear();Host.Children.Add(Group(query.Root,0));
  busy=false;Filter();
 }
 void Filter(){
  if(busy||db==null)return;
  bool valid=quickMode||query.Root.Valid(lists);
  int count=last.Keys.Count(r=>r.Children==null);
  Get<TextBlock>("RuleCount").Text=quickMode?QuickSummary():!valid?"Incomplete rules":count==0?"No rules":count==1?"1 active rule":count+" active rules";
  IndicateRules();
  string term=NormalName(Quick.Text);
  var hidden=Hidden();
  var scoped=valid?db.Rows.Where(x=>quickMode?query.InScope(x)&&QuickAccept(x):query.Accept(x)).ToList():new List<Item>();
  bool IsHidden(Item x)=>hidden.Contains(x.Category)&&!Exempt(x);
  var filtered=scoped.Where(x=>!IsHidden(x)).ToList();
  hiddenRows=scoped.Where(x=>IsHidden(x)&&(term.Length==0||NormalName(x.Name).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
  reloadHidden?.Invoke();
  var review=Get<Button>("HiddenInfo");
  review.Content=hiddenRows.Count.ToString("N0")+" hidden  ▾";
  review.IsEnabled=true;
  var results=filtered.Where(x=>term.Length==0||NormalName(x.Name).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)
   .OrderBy(x=>term.Length!=0&&!Fields.Equal(NormalName(x.Name),term)?1:0)
   .ThenBy(x=>x.Name).ThenBy(x=>x.MinimumLevel).ToList();
  results=OrderResults(results);
  BindItems(results);
  grid.SelectedIndex=results.Count>0?0:-1;
  if(results.Count>0)grid.ScrollIntoView(grid.Items[0]);
  Get<TextBlock>("Count").Text=valid?(term.Length==0?$"{results.Count:N0} of {db.Rows.Count:N0} records":$"{results.Count:N0} of {filtered.Count:N0} filtered records"):"Complete each rule with a listed value or a number.";
  Detail();
 }
 static Brush Color(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex);
 static Thickness Gap=>new Thickness(0,0,7,0);
 Button Btn(string caption,Action click,string help=null){
  var b=new Button{Content=caption,Margin=Gap,Padding=new Thickness(11,5,11,5),ToolTip=help};
  b.Click+=(s,e)=>click();return b;
 }
 ComboBox Pick(IEnumerable<string> values,string value,int width,Action<string> change,bool edit=false){
  var b=new ComboBox{Width=width,Margin=Gap,IsEditable=edit,ItemsSource=values.ToArray(),SelectedItem=value,IsTextSearchEnabled=true};
  if(edit){
   b.Text=value??"";
   b.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((s,e)=>{
    if(!busy&&e.OriginalSource is TextBox t)change(t.Text.Trim());
   }));
  }else b.SelectionChanged+=(s,e)=>{if(!busy&&b.SelectedItem is string v)change(v);};
  return b;
 }
 // Display familiar comparisons while retaining saved query operator keys.
 static readonly Dictionary<string,string> rankLabels=new Dictionary<string,string>{
  {"any rank","Present"},{"absent","Not present"},{"is","=   Equals"},{"is not","≠   Not equal to"},
  {"below","<   Less than"},{"at most","≤   Less than or equal to"},
  {"above",">   Greater than"},{"at least","≥   Greater than or equal to"}
 };
 ComboBox RankOperator(Rule r){
  var labels=r.Ops().ToDictionary(key=>rankLabels[key],key=>key);
  var box=Pick(labels.Keys,rankLabels[r.Op],214,v=>{r.Op=labels[v];Draw();});
  System.Windows.Automation.AutomationProperties.SetName(box,"Rank comparison");
  return box;
 }
 TextBox Number(string value,Action<string> set){
  var t=new TextBox{Width=84,Margin=Gap,Padding=new Thickness(8,3,5,3),VerticalContentAlignment=VerticalAlignment.Center,Text=value??"",ToolTip="Enter a whole number. For a percentage, enter the displayed number."};
  t.TextChanged+=(s,e)=>{set(t.Text.Trim());Filter();};return t;
 }
 TextBlock Caption(string text)=>new TextBlock{Text=text,Margin=Gap,VerticalAlignment=VerticalAlignment.Center,Foreground=Theme.Brush("Muted"),FontWeight=FontWeights.SemiBold};
 FrameworkElement Group(Rule group,int depth,Action remove=null){
  var stack=new StackPanel();
  Panel head=Sidebar?(Panel)new WrapPanel():new StackPanel{Orientation=Orientation.Horizontal};
  stack.Children.Add(head);
  head.Children.Add(Pick(new[]{"Match all","Match any"},group.Any?"Match any":"Match all",124,v=>{group.Any=v=="Match any";Draw();}));
  void Add(Rule child){
   group.Children.Add(child);Draw();
   w.Dispatcher.BeginInvoke(new Action(()=>{if(last.TryGetValue(child,out var el))el.BringIntoView();}),DispatcherPriority.Loaded);
  }
  var plus=Btn("+ Rule",()=>{},"Choose a field to add a rule");
  plus.Click+=(s,e)=>Menu(plus,Fields.Builder.Select(field=>Entry(field,()=>Add(Rule.Make(field)))));
  head.Children.Add(plus);
  head.Children.Add(Btn("+ Group",()=>Add(Rule.Group(!group.Any)),"Add a nested group with its own match setting"));
  if(remove!=null)head.Children.Add(Btn("Remove group",remove));
  if(group.Children.Count==0)head.Children.Add(Caption("Add a rule or a group to begin."));
  if(Sidebar)WrapControls(head);
  for(int i=0;i<group.Children.Count;i++){
   var r=group.Children[i];
   Panel line=Sidebar?(Panel)new WrapPanel():new StackPanel{Orientation=Orientation.Horizontal};
   line.Margin=new Thickness(0,7,0,0);
   var join=Caption(i==0?"":group.Any?"OR":"AND");join.Width=Sidebar&&i==0?0:39;if(Sidebar&&i==0)join.Visibility=Visibility.Collapsed;join.FontSize=12;
   line.Children.Add(join);
   Action del=()=>{group.Children.Remove(r);Draw();};
   if(r.Children!=null)line.Children.Add(Group(r,depth+1,del));
   else{
    line.Children.Add(Pick(Fields.Builder.Union(new[]{r.Field}),r.Field,157,v=>{r.Field=v;r.BonusType="All";r.Value="";r.Amount=null;r.Op=r.Ops()[0];Draw();}));
    if(r.Effect){
     line.Children.Add(new EffectPicker(lists["Effect"],r.Value,v=>{r.Value=v;Filter();},w.Resources));
     var types=Pick(Bonus.Types,r.BonusType,145,v=>{r.BonusType=v;Filter();});
     types.ToolTip="Bonus type / All includes unknown types";
     System.Windows.Automation.AutomationProperties.SetName(types,"Bonus type");
     line.Children.Add(Caption("Bonus"));
     line.Children.Add(types);
     line.Children.Add(RankOperator(r));
     if(r.NeedsRank)line.Children.Add(Number(r.Amount,v=>r.Amount=v));
    }else{
     line.Children.Add(Pick(r.Ops(),r.Op,126,v=>{r.Op=v;Draw();}));
     if(!r.NoValue){
      if(r.Numeric)line.Children.Add(Number(r.Value,v=>r.Value=v));
      else if(r.Field=="Expansion / pack"){
       var packChoice=Pick(lists[r.Field],r.Value,274,v=>{r.Value=v;Filter();});
       packChoice.ToolTip="Only exact item name and ML matches from the converted local catalog. Use is missing for unmapped records.";
       line.Children.Add(packChoice);
      }
      else line.Children.Add(Pick(lists[r.Field],r.Value,277,v=>{r.Value=v;Filter();},true));
     }
    }
    line.Children.Add(Btn("×",del,"Remove this rule"));
   }
   if(Sidebar&&r.Children==null)line=ArrangeRule(line,r);
   stack.Children.Add(line);last[r]=line;
  }
  return new Border{Background=Theme.Brush(depth%2==0?"Panel":"Tag"),BorderBrush=Theme.Brush("Accent"),BorderThickness=new Thickness(3,0,0,0),Padding=new Thickness(10,7,9,7),Child=stack};
 }
 Dictionary<Rule,FrameworkElement> last=new Dictionary<Rule,FrameworkElement>();
 MenuItem Entry(string label,Action click){
  var m=new MenuItem{Header=new TextBlock{Text=label},Padding=new Thickness(8,4,14,4)};
  m.Click+=(s,e)=>click();return m;
 }
 void Menu(Button b,IEnumerable<MenuItem> entries){
  var menu=new ContextMenu{Resources=w.Resources,Background=Theme.Brush("Card"),Foreground=Theme.Brush("Ink"),PlacementTarget=b,Placement=PlacementMode.Bottom,FontSize=14};
  foreach(var entry in entries)menu.Items.Add(entry);
  menu.IsOpen=true;
 }
 void Example(Rule root){
  if(db==null)return;quickMode=false;Fold(false);query.Root=root;current=null;Get<TextBlock>("Current").Text="";Draw();
 }
 Rule Strength()=>Rule.Group(false,Rule.Make("Minimum level","9"),Rule.Make("Effect","Strength",type:"Insightful"));
 Rule Nested()=>Rule.Group(false,Rule.Make("Minimum level","9"),Rule.Group(true,Rule.Make("Effect","Strength",type:"Insightful"),Rule.Make("Effect","Dexterity",type:"Insightful")));
 void Examples(){
  Menu(Get<Button>("Examples"),new[]{
   Entry("ML 9 and Insightful Strength",()=>Example(Strength())),
   Entry("Feywild and Eminence of Winter",()=>Example(Rule.Group(false,Rule.Make("Expansion / pack","Fables of the Feywild"),Rule.Make("Set bonus","Eminence of Winter")))),
   Entry("Eminence of Winter",()=>Example(Rule.Group(false,Rule.Make("Set bonus","Eminence of Winter")))),
   Entry("Mythic +1 / +2",()=>Example(Rule.Group(false,Rule.Make("Mythic boost","","+1 / +2")))),
   Entry("Mythic +3 / +4",()=>Example(Rule.Group(false,Rule.Make("Mythic boost","","+3 / +4")))),
   Entry("ML 9 and either Insightful Strength or Insightful Dexterity",()=>Example(Nested()))
  });
 }


 string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VaultTrove","queries.json");
 JavaScriptSerializer serializer=new JavaScriptSerializer();
 Query Copy(Query q)=>serializer.Deserialize<Query>(serializer.Serialize(q));
 bool blocked;
 void ReadSaved(){
  try{
   if(File.Exists(path))saved=new Dictionary<string,Query>(serializer.Deserialize<Dictionary<string,Query>>(File.ReadAllText(path)),StringComparer.OrdinalIgnoreCase);
   foreach(var q in saved.Values){q.World=q.World?.Replace(" \u00b7 "," / ");q.Root.Upgrade();}
  }catch(Exception ex){blocked=true;MessageBox.Show("Could not read saved queries. The file will be left unchanged.\n"+ex.Message,"Vault");}
 }
 void Store(string name,Query q){
  if(blocked)throw new IOException("Saved queries could not be loaded. Check "+path);
  var next=new Dictionary<string,Query>(saved,StringComparer.OrdinalIgnoreCase);
  if(q==null)next.Remove(name);else next[name]=Copy(q);
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  string tmp=path+"."+Guid.NewGuid()+".tmp";
  File.WriteAllText(tmp,serializer.Serialize(next));
  if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
  saved=next;
 }
 Popup savedMenu;
 void LoadQuery(string name,bool edit){
  if(savedMenu!=null)savedMenu.IsOpen=false;
  if(quickMode){quickMode=false;ArrangePanels();}
  if(edit)Fold(false);
  Apply(Copy(saved[name]),name);
  if(edit){
   Get<ScrollViewer>("Scroll").ScrollToHome();
   Get<Button>("Save").ToolTip="Save your changes to "+name+" or enter a new name to save a copy.";
  }
 }
 void DeleteQuery(string name){
  savedMenu.IsOpen=false;
  if(MessageBox.Show(w,"Delete saved query “"+name+"”?","Vault",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  try{
   Store(name,null);
   if(Fields.Equal(current,name)){current=null;Get<TextBlock>("Current").Text="";}
  }catch(Exception ex){MessageBox.Show(w,ex.Message,"Could not delete");}
 }
 DockPanel QueryRow(string name){
  var row=new DockPanel{Background=Brushes.Transparent,Margin=new Thickness(0,2,0,2)};
  var actions=new StackPanel{Orientation=Orientation.Horizontal,Opacity=0,IsHitTestVisible=false};
  DockPanel.SetDock(actions,Dock.Right);
  var edit=Btn("Edit",()=>LoadQuery(name,true),"Open the query in the filter builder");
  var remove=Btn("Delete",()=>DeleteQuery(name),"Delete this saved query");
  actions.Children.Add(edit);actions.Children.Add(remove);
  row.Children.Add(actions);
  var load=Btn(name,()=>LoadQuery(name,false),name);
  load.Content=new TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis,Width=211};
  row.Children.Add(load);
  void Reveal(bool show){actions.Opacity=show?1:0;actions.IsHitTestVisible=show;}
  row.MouseEnter+=(s,e)=>Reveal(true);
  row.MouseLeave+=(s,e)=>Reveal(row.IsKeyboardFocusWithin);
  row.IsKeyboardFocusWithinChanged+=(s,e)=>Reveal(row.IsKeyboardFocusWithin||row.IsMouseOver);
  return row;
 }
 void Saved(){
  if(db==null)return;
  if(savedMenu!=null&&savedMenu.IsOpen){savedMenu.IsOpen=false;return;}
  var choices=new StackPanel();
  foreach(var name in saved.Keys.OrderBy(n=>n))choices.Children.Add(QueryRow(name));
  if(saved.Count==0)choices.Children.Add(Caption("No queries saved yet"));
  var scroller=new ScrollViewer{Content=choices,MaxHeight=355,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  var border=new Border{Resources=w.Resources,Child=scroller,Background=Theme.Brush("Card"),BorderBrush=Theme.Brush("Line"),BorderThickness=new Thickness(1),Padding=new Thickness(7),Width=425};
  savedMenu=new Popup{PlacementTarget=Get<Button>("Saved"),Placement=PlacementMode.Bottom,StaysOpen=false,Child=border};
  border.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){savedMenu.IsOpen=false;e.Handled=true;}};
  savedMenu.IsOpen=true;
 }

 void Save(){
  if(db==null)return;
  if(!query.Root.Valid(lists)){MessageBox.Show(w,"Complete each rule before saving.","Vault");return;}
  var panel=new StackPanel{Margin=new Thickness(20)};
  var dialog=new Window{Foreground=Theme.Brush("Ink"),Owner=w,Resources=w.Resources,Title="Save query",WindowStartupLocation=WindowStartupLocation.CenterOwner,SizeToContent=SizeToContent.Height,Width=440,ResizeMode=ResizeMode.NoResize,Content=panel,FontSize=14,Background=Theme.Brush("Paper")};
  panel.Children.Add(Caption("Query name"));
  var input=new TextBox{Text=current??"",MaxLength=80,Padding=new Thickness(6),Margin=new Thickness(0,8,0,8)};
  panel.Children.Add(input);
  panel.Children.Add(new TextBlock{Text="Includes server, character, storage and augment settings. The quick name search is temporary. Use a new name to save a copy.",TextWrapping=TextWrapping.Wrap});
  var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};
  var ok=Btn("Save",()=>{if(input.Text.Trim()!="")Commit();});ok.IsDefault=true;
  bar.Children.Add(Btn("Cancel",()=>dialog.Close()));bar.Children.Add(ok);panel.Children.Add(bar);
  panel.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};
  OpenPane("query",()=>dialog,true);
  void Commit(){
  string name=input.Text.Trim();
  if(saved.ContainsKey(name)&&MessageBox.Show(Window.GetWindow(panel)??w,"Replace saved query “"+name+"”?","Vault",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  try{Store(name,query);current=name;Get<TextBlock>("Current").Text=name;dialog.Close();}
  catch(Exception ex){MessageBox.Show(w,ex.Message,"Could not save");}
  }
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
   v.ReadPreferences();v.InitLayout(false);v.ReadExceptions();v.ReadSaved();v.ReadViews();v.w.Loaded+=async(s,e)=>await v.Refresh();app.Run(v.w);
  }catch(Exception ex){MessageBox.Show(ex.Message,"Vault");}
 }
}
