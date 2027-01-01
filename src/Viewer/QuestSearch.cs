// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

partial class View {
 sealed class DropChoice {
  public readonly string Name,Key,Type;
  public readonly bool IsItem,Other;
  public DropChoice(string name,bool item,bool other){
   Name=name;Key=NormalName(name);IsItem=item;Other=other;
   Type=item?"Item":other?"Source":"Quest";
  }
 }
 Window LootWindow(){
  var host=new DockPanel{Background=Theme.Brush("Paper")};
  var win=new Window{Foreground=Theme.Brush("Ink"),Title="DDO Strongbox — Quest Search",Owner=w,Resources=w.Resources,Width=Math.Min(1280,w.ActualWidth),Height=Math.Min(820,w.ActualHeight),MinWidth=800,MinHeight=550,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=new Border{Padding=new Thickness(16),Background=Theme.Brush("Paper"),Child=host},FontSize=14,Background=Theme.Brush("Paper")};
  void Top(UIElement v){DockPanel.SetDock(v,Dock.Top);host.Children.Add(v);}
  Top(new TextBlock{Text="Quest Search",FontSize=23,FontWeight=FontWeights.SemiBold,Foreground=Theme.Brush("Accent")});
  var info=Caption(catalogStatus);
  Dividers(info);info.Margin=new Thickness(0,4,0,11);info.TextWrapping=TextWrapping.Wrap;Top(info);
  var bar=new WrapPanel();Top(bar);
  Action onPack=null,onQuest=null;
  var pack=new EffectPicker(new[]{"All packs"},"All packs",v=>onPack?.Invoke(),w.Resources,"packs"){Width=228,Margin=Gap};
  var quest=new EffectPicker(new[]{"None"},"None",v=>onQuest?.Invoke(),w.Resources,"quests and sources"){Width=255,Margin=Gap};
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
  var table=Table("Match|Certainty|93","ML|MinimumLevel|50","Mythic|Mythic|82","Exact Reaper effect|Reaper|375","Server / account|World|166","Character|Owner|175","Storage / tab|Place|240","Effects|Summary|750");bottom.Children.Add(table);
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
  bool committing=false;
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
     bool match=chosen.IsItem
      ? !d.Secondary&&Fields.Equal(d.ItemKey,chosen.Key)
      : Fields.Equal(d.QuestKey,chosen.Key)&&d.Other==chosen.Other;
     if(match)records.Add(d);
    }else if((!d.Secondary&&Fields.Equal(d.ItemKey,term))||Fields.Equal(d.QuestKey,term))records.Add(d);
    else if((!d.Secondary&&d.ItemKey.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)||d.QuestKey.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)partial.Add(d);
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
   quest.SetChoices(choices,selected);
   ShowList();
  }
  void Rebuild(){
   CloseHints();timer.Stop();
   ordered=drops.OrderBy(d=>d.Quest).ThenBy(d=>d.ML).ThenBy(d=>d.Name).ToList();
   options=ordered.SelectMany(d=>new[]{new DropChoice(d.Name,true,false),new DropChoice(d.Quest,false,d.Other)})
    .GroupBy(o=>new{o.Type,o.Key}).Select(g=>g.First()).OrderBy(o=>o.Name,StringComparer.OrdinalIgnoreCase).ToList();
   info.Text=catalogStatus;Dividers(info);
   var selected=pack.SelectedItem as string;
   var choices=new[]{"All packs"}.Concat(drops.Select(d=>d.PackLabel).Distinct().OrderBy(s=>s)).ToArray();
   pack.SetChoices(choices,selected);
   bar.IsEnabled=drops.Count!=0;Populate();
  }
  timer.Tick+=(s,e)=>ShowList();
  onPack=Populate;
  onQuest=ShowList;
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
}
