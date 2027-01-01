// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

partial class View {
 void Scope(){
  if(busy||db==null)return;
  string world=Box("World").SelectedIndex>0?Box("World").SelectedItem as string:null;
  query.SelectAccount(world,db);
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

 bool updatingGrid;
 void Filter(bool nameOnly=false){
  if(busy||db==null)return;
  bool valid=quickMode||query.Root.Valid(lists,library);
  int count=last.Keys.Count(r=>r.Children==null);
  Get<TextBlock>("RuleCount").Text=quickMode?QuickSummary():!valid?"Incomplete rules":count==0?"No rules":count==1?"1 active rule":count+" active rules";
  IndicateRules();
  string term=NormalName(Quick.Text);
  var quick=quickMode?new QuickSelection(quickSlots,quickCategories,
   limitedML?minML.Value:(double?)null,limitedML?maxML.Value:(double?)null):null;
  var matches=InventoryMatches.Collect(valid?inventoryState.ordered:Array.Empty<Item>(),term,Hidden(),
   exceptions,query,library,quick);
  hiddenRows=matches.Hidden;
  reloadHidden?.Invoke();
  var review=Get<Button>("HiddenInfo");
  review.Content=hiddenRows.Count.ToString("N0")+" hidden  ▾";
  review.IsEnabled=true;
  var results=OrderResults(matches.Visible);
  // A longer prefix often selects the same rows. Keep their WPF containers.
  updatingGrid=true;
  try{
   if(!nameOnly||!(grid.ItemsSource is List<Item> prior)||!prior.SequenceEqual(results))BindItems(results);
   grid.SelectedIndex=results.Count>0?0:-1;
   if(results.Count>0)grid.ScrollIntoView(grid.Items[0]);
  }finally{updatingGrid=false;}
  Get<TextBlock>("Count").Text=valid?(term.Length==0?$"{results.Count:N0} of {db.Rows.Count:N0} records":$"{results.Count:N0} of {matches.FilteredCount:N0} filtered records"):"Complete each rule with a listed value or a number.";
  Detail();
 }
}
