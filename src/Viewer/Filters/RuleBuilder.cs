// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class View {
 StackPanel Host=>Get<StackPanel>("Builder");
 void Draw(){
  busy=true;
  last.Clear();Host.Children.Clear();Host.Children.Add(Group(query.Root,0));
  busy=false;Filter();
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
    line.Children.Add(Pick(Fields.Builder.Union(new[]{r.Field}),r.Field,157,v=>{r.Field=v;r.AccountKey=null;r.BonusType="All";r.Value="";r.Amount=null;r.Op=r.Ops()[0];Draw();}));
    if(r.Effect){
     line.Children.Add(new EffectPicker(lists["Effect"],EffectCatalog.Canonical(r.Value),v=>{r.Value=v;Filter();},w.Resources));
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
      else line.Children.Add(Pick(lists[r.Field],r.Value,277,v=>{
       r.Value=v;
       if(r.Field=="Server / account")r.AccountKey=db.Accounts.TryGetValue(v,out var id)?id:null;
       Filter();
      },true));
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
}
