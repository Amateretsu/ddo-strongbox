// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class View {
 static int Power(Item x)=>x.Boosts.DefaultIfEmpty(0).Max();
 enum ReviewKind { None, Compare, TradeOff }

 static ReviewKind ReviewCopies(List<Item> rows,out int best){
  best=0;
  if(rows.Count==0)return ReviewKind.None;
  int highest=rows.Max(Power);
  best=highest;
  var topEffects=new HashSet<string>(rows.Where(x=>Power(x)==highest).Select(x=>x.ReaperKey));
  if(rows.Any(x=>Power(x)<highest&&x.Reaper!=""&&!topEffects.Contains(x.ReaperKey)))
   return ReviewKind.TradeOff;
  return rows.Where(x=>x.Reaper!="").Select(x=>x.ReaperKey).Distinct().Skip(1).Any()
   ?ReviewKind.Compare:ReviewKind.None;
 }

 static string Flag(List<Item> rows){
  if(rows.Count==0)return "No cached match";
  var kind=ReviewCopies(rows,out int best);
  string summary=best>0?"Highest Mythic +"+best:"No Mythic recorded";
  switch(kind){
   case ReviewKind.TradeOff:return summary+"   /   Trade-off — a lower Mythic copy has a different or additional Reaper effect";
   case ReviewKind.Compare:return summary+"   /   Different Reaper effects";
   default:return summary;
  }
 }
 List<Item> Copies(string name,int? ml)=>db.Rows.Where(x=>Fields.Equal(x.Name,name)&&x.MinimumLevel==ml).OrderByDescending(Power).ThenByDescending(x=>x.Reaper.Length).ToList();
 DataGrid CopyTable()=>Table("Mythic|Mythic|82","Reaper effect|Reaper|372","Server / account|World|166","Character|Owner|190","Storage / tab|Place|220","Binding|Binding|170","Effects|Summary|750");
 event Action reloadCopies;
 void ReloadComparisons(){
  reloadQuest?.Invoke();
  reloadCopies?.Invoke();
 }
 void Compare(){
  if(!(grid.SelectedItem is Item item))return;
  string name=item.Name;
  int? ml=item.MinimumLevel;
  OpenPane("compare:"+name+" / ML "+ml,()=>ComparisonWindow(name,ml));
 }
 Window ComparisonWindow(string name,int? ml){
  var host=new DockPanel{Background=Theme.Brush("Paper"),Margin=new Thickness(16)};
  var title=new TextBlock{FontSize=20,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};
  var note=Caption("");note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,8,0,10);
  var hint=Caption("Same name and minimum level across all cached storage. Blank bonuses are unrecorded. Check item effects for variants.");hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new Thickness(0,10,0,0);
  DockPanel.SetDock(title,Dock.Top);DockPanel.SetDock(note,Dock.Top);DockPanel.SetDock(hint,Dock.Bottom);
  host.Children.Add(title);host.Children.Add(note);host.Children.Add(hint);
  var table=CopyTable();host.Children.Add(table);
  var win=new Window{Foreground=Theme.Brush("Ink"),Title="DDO Strongbox — Compare copies",Owner=w,Resources=w.Resources,Width=Math.Min(1140,w.ActualWidth),Height=415,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=host,FontSize=14,Background=Theme.Brush("Paper")};
  void Reload(){
   var prior=table.SelectedItem as Item;
   var rows=Copies(name,ml);
   title.Text=name+"    /    ML "+(ml?.ToString()??"—")+"    /    "+rows.Count+" matching records";
   note.Text=Flag(rows);Dividers(title);Dividers(note);
   table.ItemsSource=rows;
   if(prior==null)return;
   // A location can contain several copies. Avoid selecting an arbitrary replacement.
   var matches=rows.Where(x=>x.AccountKey==prior.AccountKey&&x.Owner==prior.Owner&&x.Place==prior.Place&&
    x.Mythic==prior.Mythic&&x.ReaperKey==prior.ReaperKey).Take(2).ToList();
   if(rows.Contains(prior))table.SelectedItem=prior;
   else if(matches.Count==1)table.SelectedItem=matches[0];
  }
  Reload();reloadCopies+=Reload;
  win.Closed+=(s,e)=>reloadCopies-=Reload;
  return win;
 }
}
