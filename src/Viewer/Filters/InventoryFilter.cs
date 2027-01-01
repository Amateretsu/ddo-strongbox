// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

partial class View {
 void Scope(){
  if(busy||db==null)return;
  string world=Box("World").SelectedIndex>0?Box("World").SelectedItem as string:null;
  if(world!=query.World){
   query.World=world;
   query.AccountKey=world!=null&&db.Accounts.TryGetValue(world,out var key)?key:null;
  }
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

 List<Item> CollectMatches(Item[] ordered,string term,HashSet<Exclusion> hidden,
  out List<Item> hiddenMatches,out int filteredCount){
  var results=new List<Item>();
  hiddenMatches=new List<Item>();
  List<Item> exact=null;
  filteredCount=0;
  // Walk the pre-sorted snapshot once. Keep exact names first within each rank.
  foreach(var x in ordered){
   if(!(quickMode?query.InScope(x)&&QuickAccept(x):query.Accept(x,library)))continue;
   bool excluded=hidden.Contains(x.Category)&&!Exempt(x);
   if(!excluded)filteredCount++;
   if(term.Length!=0&&x.SearchName.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
   if(excluded){hiddenMatches.Add(x);continue;}
   if(term.Length!=0&&Fields.Equal(x.SearchName,term)){
    if(exact==null)exact=new List<Item>();
    exact.Add(x);
   }else results.Add(x);
  }
  if(exact!=null)results.InsertRange(0,exact);
  return results;
 }

 bool updatingGrid;
 void Filter(bool nameOnly=false){
  if(busy||db==null)return;
  bool valid=quickMode||query.Root.Valid(lists,library);
  int count=last.Keys.Count(r=>r.Children==null);
  Get<TextBlock>("RuleCount").Text=quickMode?QuickSummary():!valid?"Incomplete rules":count==0?"No rules":count==1?"1 active rule":count+" active rules";
  IndicateRules();
  string term=NormalName(Quick.Text);
  var hidden=Hidden();
  var results=CollectMatches(valid?inventoryState.ordered:Array.Empty<Item>(),term,hidden,out hiddenRows,out int filteredCount);
  reloadHidden?.Invoke();
  var review=Get<Button>("HiddenInfo");
  review.Content=hiddenRows.Count.ToString("N0")+" hidden  ▾";
  review.IsEnabled=true;
  results=OrderResults(results);
  // A longer prefix often selects the same rows. Keep their WPF containers.
  updatingGrid=true;
  try{
   if(!nameOnly||!(grid.ItemsSource is List<Item> prior)||!prior.SequenceEqual(results))BindItems(results);
   grid.SelectedIndex=results.Count>0?0:-1;
   if(results.Count>0)grid.ScrollIntoView(grid.Items[0]);
  }finally{updatingGrid=false;}
  Get<TextBlock>("Count").Text=valid?(term.Length==0?$"{results.Count:N0} of {db.Rows.Count:N0} records":$"{results.Count:N0} of {filteredCount:N0} filtered records"):"Complete each rule with a listed value or a number.";
  Detail();
 }
}
