// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class View {
 string sortEffect,sortBonus;
 bool highFirst=true;
 DataGridColumn effectsColumn,rankColumn;
 void InitEffectSort(){
  effectsColumn=grid.Columns.First(c=>Equals(c.Header,"Effects"));
  rankColumn=new ListColumn{Header="Rank",Binding=new System.Windows.Data.Binding("RankDisplay"),Width=184,Visibility=Visibility.Collapsed,SortMemberPath="SortRank"};
  grid.Columns.Insert(1,rankColumn);
  grid.Sorting+=SortColumn;
 }
 void SortColumn(object sender,DataGridSortingEventArgs e){
  if(e.Column==effectsColumn||e.Column==rankColumn){
   e.Handled=true;
   if(db!=null)OpenPane("sort",SortPrompt,true);
  }else if(sortEffect!=null){
   sortEffect=sortBonus=null;
   rankColumn.Visibility=Visibility.Collapsed;
   rankColumn.SortDirection=null;
  }
 }
 void SetSort(string effect,string kind,bool descending){
  sortEffect=effect;sortBonus=effect==null?null:string.IsNullOrWhiteSpace(kind)?"Any":kind;highFirst=descending;
  foreach(var c in grid.Columns)c.SortDirection=null;
  rankColumn.Visibility=effect==null?Visibility.Collapsed:Visibility.Visible;
  if(effect!=null){
   string title=effect+" ("+sortBonus+")";
   rankColumn.Header=title;
   rankColumn.Width=Math.Max(sortBonus=="Any"?235:165,Math.Min(335,40+title.Length*7.3));
  }
  Filter();
  if(grid.Items.Count>0&&effect!=null)grid.ScrollIntoView(grid.Items[0],rankColumn);
 }
 IEnumerable<Bonus> SourceEffects(Item item)=>query.Gems?item.Built.Concat(item.Slotted):item.Built;
 List<Item> OrderResults(List<Item> rows){
  if(sortEffect==null)return rows;
  foreach(var x in rows){
   var matches=SourceEffects(x).Where(b=>Fields.Equal(b.Label,EffectCatalog.Canonical(sortEffect))&&(sortBonus=="Any"||Fields.Equal(b.Type,sortBonus)))
     .OrderByDescending(b=>b.Value).ToArray();
   var match=matches.FirstOrDefault();
   x.SortRank=match?.Value;
   x.RankDisplay=match==null?"—":!match.Value.HasValue?"Present":("+"+match.Value+(match.Source.Contains("%")?"%":""));
   x.RankTip=match==null?null:string.Join("\n\n",matches.Where(b=>b.Value==match.Value)
    .Select(b=>b.Display+"\n"+Origin(x,b)).Distinct());
   if(match!=null&&sortBonus=="Any"){
    var types=matches.Where(b=>b.Value==match.Value).Select(b=>b.Type).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t=>t);
    x.RankDisplay+=" "+string.Join(" / ",types);
   }
  }
  return rows.OrderBy(x=>x.SortRank.HasValue?0:x.RankDisplay=="—"?2:1)
    .ThenBy(x=>highFirst?-(long?)x.SortRank:(long?)x.SortRank).ToList();
 }
 Window SortPrompt(){
  var body=new StackPanel{Margin=new Thickness(18)};
  var dialog=new Window{Foreground=Theme.Brush("Ink"),Owner=w,Title="Sort by effect",Width=430,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=body,Resources=w.Resources,FontSize=14,Background=Theme.Brush("Paper")};
  var available=db.Rows.SelectMany(SourceEffects).Where(b=>b.Value.HasValue)
   .GroupBy(b=>b.Label,StringComparer.OrdinalIgnoreCase)
   .ToDictionary(g=>g.Key,g=>g.Select(b=>b.Type).Distinct().OrderBy(t=>t).ToArray(),StringComparer.OrdinalIgnoreCase);
  body.Children.Add(Caption("Search numeric effects"));
  var text=new TextBox{Padding=new Thickness(7,5,7,5),Margin=new Thickness(0,6,0,4)};
  var options=new ListBox{Height=183,Padding=new Thickness(3),Margin=new Thickness(0,0,0,10)};
  var bonus=new ComboBox{Margin=new Thickness(0,5,0,10)};
  var direction=new ComboBox{ItemsSource=new[]{"Highest to lowest","Lowest to highest"},SelectedIndex=sortEffect==null||highFirst?0:1,Margin=new Thickness(0,5,0,10)};
  body.Children.Add(text);body.Children.Add(options);body.Children.Add(Caption("Bonus type (optional)"));body.Children.Add(bonus);
  body.Children.Add(Caption("Order"));body.Children.Add(direction);
  body.Children.Add(new TextBlock{Text="Uses each item’s highest matching value. Items without a numeric match stay at the bottom.",TextWrapping=TextWrapping.Wrap,Foreground=Theme.Brush("Muted")});
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,15,0,0)};
  var apply=Btn("Sort",()=>{SetSort((string)options.SelectedItem,(string)bonus.SelectedItem,direction.SelectedIndex==0);dialog.Close();});apply.IsDefault=true;apply.IsEnabled=false;
  if(sortEffect!=null)buttons.Children.Add(Btn("Clear sort",()=>{SetSort(null,null,true);dialog.Close();}));
  var cancel=Btn("Cancel",()=>dialog.Close());buttons.Children.Add(cancel);buttons.Children.Add(apply);body.Children.Add(buttons);
  options.SelectionChanged+=(s,e)=>{
   bonus.ItemsSource=options.SelectedItem is string label?new[]{"Any"}.Concat(available[label]).ToArray():new string[0];
   bonus.SelectedIndex=options.SelectedIndex>=0?0:-1;apply.IsEnabled=options.SelectedIndex>=0;
  };
  void Search(){
   string q=text.Text.Trim();
   options.ItemsSource=available.Keys.Where(n=>n.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)
    .OrderBy(n=>Fields.Equal(n,q)?0:n.StartsWith(q,StringComparison.OrdinalIgnoreCase)?1:2).ThenBy(n=>n).ToArray();
   if(options.Items.Count>0&&q.Length>0)options.SelectedIndex=0;
   if(options.SelectedItem!=null)options.ScrollIntoView(options.SelectedItem);
  }
  text.TextChanged+=(s,e)=>Search();
  Search();
  if(sortEffect!=null&&available.ContainsKey(EffectCatalog.Canonical(sortEffect))){options.SelectedItem=EffectCatalog.Canonical(sortEffect);options.ScrollIntoView(sortEffect);if(bonus.Items.Contains(sortBonus))bonus.SelectedItem=sortBonus;}
  body.Loaded+=(s,e)=>text.Focus();
  return dialog;
 }
}
