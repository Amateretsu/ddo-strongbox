// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

partial class View {
 sealed class CollectionPack {
  // Catalog Kind also covers armor and accessories. Match whole standard weapon
  // names so shared prefixes (Ferrocrystal Shield, Ethereal Ring) stay collectible.
  static readonly Regex StandardWeapon=new Regex(
   @"\A(?:(?:Epic|Legendary) )?"+
   @"(?:Ferrocrystal|Barovian's|Macabre|Morninglord's|Nightmother's|Flamesalt|Syranian|"+
   @"Sworn Silver|Ethereal|Duergarcraft|Calamitous|(?:Shining|Defiled) Reliquary"+
   @"(?: (?:Blessed|Booming|Burning|Caustic|Deathly|Freezing|Gleaming|Kinetic|Mending|Shocking)(?= Sceptre))?) "+
   @"(?:Bastard Sword|Battle ?Axe|Club|Dagger|Dart|Dwarven (?:War ?)?Axe|Falchion|"+
   @"Great ?(?:Axe|Club|Sword|Crossbow)|Hand ?Axe|Handwraps|(?:Heavy|Light) (?:Crossbow|Mace|Pick)|"+
   @"Kama|Khopesh|Kukri|Light Hammer|(?:Long|Short) ?(?:bow|sword)|Maul|Morningstar|Quarterstaff|"+
   @"Rapier|Repeating (?:Heavy|Light) Crossbow|Sceptre|Scepter|Scimitar|Shuriken|Sickle|"+
   @"Throwing (?:Axe|Dagger|Hammer)|Warhammer)\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  readonly List<Drop> sources=new List<Drop>();
  public string Name {get;}
  public int Total {get;}
  public int Collected {get;}
  public int Percent=>100*Collected/Total;
  public string Progress=>Percent+"%";
  public string Summary=>$"{Collected} / {Total} collected · {Total-Collected} missing";
  public override string ToString()=>Name+" "+Summary;

  CollectionPack(IGrouping<string,Drop> pack){
   Name=pack.Key;
   // Match IndexLoot's identity. A single item can be found in several quests.
   foreach(var name in pack.GroupBy(d=>d.Name,StringComparer.OrdinalIgnoreCase)){
    foreach(var level in name.GroupBy(d=>d.ML)){
     Total++;
     if(level.First().Exact.Count>0)Collected++;
     sources.AddRange(level.GroupBy(d=>d.GroupName,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()));
    }
   }
  }
  public static List<CollectionPack> Build(IEnumerable<Drop> drops)=>
   drops.Where(d=>!StandardWeapon.IsMatch(NormalName(d.Name)))
    .GroupBy(d=>d.PackLabel,StringComparer.OrdinalIgnoreCase)
    .OrderBy(g=>g.Key).Select(g=>new CollectionPack(g)).ToList();

  public SortedDictionary<string,List<Drop>> Groups(bool missingOnly){
   var result=new SortedDictionary<string,List<Drop>>(StringComparer.OrdinalIgnoreCase);
   foreach(var drop in sources.Where(d=>!missingOnly||d.Exact.Count==0).OrderBy(d=>d.Name).ThenBy(d=>d.ML)){
    if(!result.TryGetValue(drop.GroupName,out var rows))result.Add(drop.GroupName,rows=new List<Drop>());
    rows.Add(drop);
   }
   return result;
  }
 }

 static Expander SourceGroup(string source,List<Drop> rows,DataTemplate template){
  var body=new StackPanel();
  var columns=new DockPanel{Margin=new Thickness(8,6,8,0)};
  foreach(var field in new[]{"Copies","ML","Item"}){
   var label=new TextBlock{Text=field,Foreground=Theme.Brush("Muted")};
   if(field!="Item")label.Width=field=="Copies"?120:55;
   DockPanel.SetDock(label,Dock.Right);columns.Children.Add(label);
  }
  body.Children.Add(columns);
  body.Children.Add(new ItemsControl{ItemsSource=rows,ItemTemplate=template});
  var header=new TextBlock{Text=source+"    /    "+rows.Count(d=>d.Exact.Count==0)+" missing",
   TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold,Margin=new Thickness(4,6,4,6)};
  return new Expander{Header=header,IsExpanded=true,Content=body,Foreground=Theme.Brush("Ink"),
   Background=Theme.Brush("Panel"),Margin=new Thickness(0,0,0,10),HorizontalContentAlignment=HorizontalAlignment.Stretch};
 }

 Window CollectorWindow(){
  var host=new DockPanel{Margin=new Thickness(16)};
  var win=new Window{Title="DDO Strongbox — Collector",Owner=w,Resources=w.Resources,Content=host,
   Width=Math.Min(1200,w.ActualWidth),Height=Math.Min(820,w.ActualHeight),MinWidth=800,MinHeight=550,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,FontSize=14,
   Foreground=Theme.Brush("Ink"),Background=Theme.Brush("Paper")};
  void Top(DockPanel parent,FrameworkElement child){
   DockPanel.SetDock(child,Dock.Top);parent.Children.Add(child);
  }
  Top(host,new TextBlock{Text="Collector",FontSize=23,FontWeight=FontWeights.SemiBold,Foreground=Theme.Brush("Accent")});
  var info=Caption("");info.TextWrapping=TextWrapping.Wrap;info.Margin=new Thickness(0,4,0,12);Top(host,info);
  var content=new DockPanel();host.Children.Add(content);
  var sidebar=new DockPanel{Width=280,Margin=new Thickness(0,0,16,0)};
  content.Children.Add(sidebar);
  Top(sidebar,Caption("Find expansion or pack"));
  var search=new TextBox{Padding=new Thickness(7,5,7,5),Margin=new Thickness(0,5,0,8)};
  AutomationProperties.SetName(search,"Find expansion or pack");Top(sidebar,search);
  var list=new ListBox{ItemTemplate=(DataTemplate)w.Resources["CollectorPack"],BorderThickness=new Thickness(0)};
  AutomationProperties.SetName(list,"Expansions and packs");
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  sidebar.Children.Add(list);

  var detail=new DockPanel();
  content.Children.Add(new Border{Child=detail,Background=Theme.Brush("Card"),Padding=new Thickness(14),CornerRadius=new CornerRadius(5)});
  var heading=new DockPanel();Top(detail,heading);
  var missing=new CheckBox{Content="Missing only",IsChecked=true,VerticalAlignment=VerticalAlignment.Center};
  DockPanel.SetDock(missing,Dock.Right);heading.Children.Add(missing);
  var title=new TextBlock{FontSize=20,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=Gap};
  heading.Children.Add(title);
  var summary=Caption("");summary.Margin=new Thickness(0,6,0,6);Top(detail,summary);
  var meter=new ProgressBar{Height=6,Background=Theme.Brush("Edge"),Foreground=Theme.Brush("Accent"),BorderThickness=new Thickness(0)};
  AutomationProperties.SetName(meter,"Pack completion");Top(detail,meter);
  var note=new TextBlock{Text="Possible matches have no cached ML and count as missing.",TextWrapping=TextWrapping.Wrap,
   Foreground=Theme.Brush("Muted"),Margin=new Thickness(0,6,0,14)};
  Top(detail,note);
  var groups=new StackPanel();
  var scroll=new ScrollViewer{Content=groups,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  detail.Children.Add(scroll);

  List<CollectionPack> packs=null;
  void ShowPack(){
   groups.Children.Clear();scroll.ScrollToTop();
   var pack=list.SelectedItem as CollectionPack;
   title.Text=pack?.Name??"No matching packs";
   summary.Text=pack==null?"Clear the search to see all packs.":pack.Summary+"    /    "+pack.Progress;
   missing.Visibility=meter.Visibility=note.Visibility=pack==null?Visibility.Collapsed:Visibility.Visible;
   if(pack==null)return;
   meter.Maximum=pack.Total;meter.Value=pack.Collected;
   foreach(var group in pack.Groups(missing.IsChecked==true))
    groups.Children.Add(SourceGroup(group.Key,group.Value,(DataTemplate)w.Resources["CollectorRow"]));
   if(groups.Children.Count==0)groups.Children.Add(new TextBlock{
    Text="Pack complete. Clear “Missing only” to see all items.",TextWrapping=TextWrapping.Wrap});
  }
  void FilterPacks(){
   var selected=(list.SelectedItem as CollectionPack)?.Name;
   string term=search.Text.Trim();
   var matches=packs.Where(p=>p.Name.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).ToList();
   list.ItemsSource=matches;
   list.SelectedItem=matches.FirstOrDefault(p=>p.Name==selected)??matches.FirstOrDefault();
   if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
   else ShowPack();
  }
  void Rebuild(){
   packs=CollectionPack.Build(drops);
   content.Visibility=packs.Count==0?Visibility.Collapsed:Visibility.Visible;
   info.Text=drops.Count==0?catalogStatus:packs.Count==0?"No collectible items remain after excluding standard weapons.":
    "Local catalog    /    All cached characters and banks    /    One per name and ML    /    Standard weapon lines excluded.";
   FilterPacks();
  }
  list.SelectionChanged+=(s,e)=>ShowPack();
  missing.Checked+=(s,e)=>ShowPack();missing.Unchecked+=(s,e)=>ShowPack();
  search.TextChanged+=(s,e)=>FilterPacks();
  Rebuild();reloadCollector=Rebuild;
  return win;
 }
}
