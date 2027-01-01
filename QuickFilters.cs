// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class View {
 bool quickMode,adjusting;
 readonly HashSet<string> quickSlots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<Exclusion> quickCategories=new HashSet<Exclusion>();
 Slider minML,maxML;
 TextBox lowLabel,highLabel;
 Border spanML;
 // 260 DIP track with two 14 DIP thumbs and a 2 DIP gap at equal levels.
 double MLPosition(Slider s)=>(s==minML?7:23)+230*(s.Value-s.Minimum)/Math.Max(1,s.Maximum-s.Minimum);
 Button types;
 int typeCount=>quickSlots.Count+quickCategories.Count;
 bool limitedML=>minML!=null&&(minML.Value>minML.Minimum||maxML.Value<maxML.Maximum);
 bool QuickAccept(Item x){
  if(limitedML&&(!x.MinimumLevel.HasValue||x.MinimumLevel<minML.Value||x.MinimumLevel>maxML.Value))return false;
  return typeCount==0||quickCategories.Contains(x.Category)||x.EquipsTo.Any(quickSlots.Contains);
 }
 string QuickSummary(){
  var names=quickSlots.Concat(quickCategories.Select(c=>labels[c])).OrderBy(s=>s).ToArray();
  return (names.Length==0?"All types":names.Length==1?names[0]:names.Length+" types")+
   (limitedML?"   /   ML "+minML.Value+"–"+maxML.Value:"");
 }
 void ChooseMode(bool quick,bool collapse=false){
  quickMode=quick;folded=collapse;
  ArrangePanels();Filter();
 }
 void QuickLayout(){
  var q=Get<Button>("QuickMode");var a=Get<Button>("Fold");
  q.Content=quickMode&&!folded?"▾  Quick":"▸  Quick";
  a.Content=!quickMode&&!folded?"▾  Advanced":"▸  Advanced";
  q.Background=Theme.Brush(quickMode?"Selected":"Tag");
  a.Background=Theme.Brush(!quickMode?"Selected":"Tag");
  a.ToolTip="Use the advanced filter builder";
  Get<WrapPanel>("QuickBar").Visibility=quickMode&&!folded?Visibility.Visible:Visibility.Collapsed;
  foreach(var key in new[]{"Save","Examples","Current"})Get<FrameworkElement>(key).Visibility=quickMode?Visibility.Collapsed:Visibility.Visible;
  Get<TextBlock>("RuleCount").Visibility=folded?Visibility.Visible:Visibility.Collapsed;
 }
 void ClearQuick(){
  adjusting=true;quickSlots.Clear();quickCategories.Clear();
  if(minML!=null){minML.Value=minML.Minimum;maxML.Value=maxML.Maximum;}
  adjusting=false;QuickLabels();
 }
 void QuickLabels(){
  if(minML==null)return;
  lowLabel.Text=minML.Value.ToString();highLabel.Text=maxML.Value.ToString();
  spanML.Margin=new Thickness(MLPosition(minML),0,260-MLPosition(maxML),0);
  types.Content=typeCount==0?"Item types  ▾":typeCount==1?quickSlots.Concat(quickCategories.Select(c=>labels[c])).First()+"  ▾":"Item types ("+typeCount+")  ▾";
  types.ToolTip=typeCount==0?"Choose equipment slots or item categories":string.Join(", ",quickSlots.Concat(quickCategories.Select(c=>labels[c])));
 }
 void SetupQuick(){
  var panel=Get<WrapPanel>("QuickBar");
  int ceiling=Math.Max(1,db.Rows.Max(x=>x.MinimumLevel)??1);
  int floor=Math.Min(1,db.Rows.Min(x=>x.MinimumLevel)??1);
  if(minML!=null){
   adjusting=true;
   bool all=maxML.Value==maxML.Maximum;
   foreach(var slider in new[]{minML,maxML}){slider.Minimum=floor;slider.Maximum=ceiling;}
   if(all)maxML.Value=ceiling;
   adjusting=false;QuickLabels();return;
  }
  types=Btn("Item types  ▾",OpenTypes);
  panel.Children.Add(types);
  var pair=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(6,0,14,4)};
  var track=new Grid{Width=260,Height=30,Background=System.Windows.Media.Brushes.Transparent,Margin=new Thickness(10,0,10,0)};
  track.Children.Add(new Border{Background=Theme.Brush("Edge"),Height=4,CornerRadius=new CornerRadius(2),Margin=new Thickness(7,0,7,0)});
  spanML=new Border{Background=Theme.Brush("Accent"),Height=4,CornerRadius=new CornerRadius(2)};
  track.Children.Add(spanML);
  Slider Handle(bool lower){
   var slider=new Slider{Minimum=floor,Maximum=ceiling,Value=lower?floor:ceiling,
    Margin=lower?new Thickness(0,0,16,0):new Thickness(16,0,0,0),
    IsSnapToTickEnabled=true,TickFrequency=1,SmallChange=1,LargeChange=1,
    AutoToolTipPlacement=AutoToolTipPlacement.TopLeft,
    Template=(ControlTemplate)w.FindResource("LevelHandle")};
   System.Windows.Automation.AutomationProperties.SetName(slider,lower?"Minimum item level":"Maximum item level");
   slider.ValueChanged+=(s,e)=>{
    if(adjusting)return;
    adjusting=true;
    if(minML.Value>maxML.Value){if(lower)maxML.Value=minML.Value;else minML.Value=maxML.Value;}
    adjusting=false;QuickLabels();Filter();
   };
   track.Children.Add(slider);return slider;
  }
  minML=Handle(true);maxML=Handle(false);
  track.MouseLeftButtonDown+=(s,e)=>{
   double x=e.GetPosition(track).X;
   bool low=x<(MLPosition(minML)+MLPosition(maxML))/2;
   var target=low?minML:maxML;
   target.Focus();
   target.Value=Math.Round(target.Minimum+(x-(low?7:23))*(target.Maximum-target.Minimum)/230);
   e.Handled=true;
  };
  TextBox Entry(Slider target,string label){
   var box=new TextBox{Width=44,TextAlignment=TextAlignment.Center,Padding=new Thickness(3,4,3,4),VerticalAlignment=VerticalAlignment.Center,ToolTip=label};
   System.Windows.Automation.AutomationProperties.SetName(box,label);
   void Commit(){
    if(int.TryParse(box.Text.Trim(),out int n))target.Value=Math.Max(target.Minimum,Math.Min(target.Maximum,n));
    box.Text=target.Value.ToString();
   }
   box.GotKeyboardFocus+=(s,e)=>box.SelectAll();
   box.LostKeyboardFocus+=(s,e)=>Commit();
   box.PreviewKeyDown+=(s,e)=>{
    if(e.Key==System.Windows.Input.Key.Enter){Commit();box.SelectAll();e.Handled=true;}
    if(e.Key==System.Windows.Input.Key.Escape){box.Text=target.Value.ToString();box.SelectAll();e.Handled=true;}
   };
   pair.Children.Add(box);return box;
  }
  pair.Children.Add(Caption("Min ML"));
  lowLabel=Entry(minML,"Minimum item level");
  pair.Children.Add(track);
  highLabel=Entry(maxML,"Maximum item level");
  var end=Caption("Max ML");end.Margin=new Thickness(8,0,0,0);pair.Children.Add(end);
  panel.Children.Add(pair);
  panel.Children.Add(Btn("Reset quick",()=>{ClearQuick();Filter();},"Keep name, character, storage and advanced rules"));
  QuickLabels();
 }
 void OpenTypes(){
  var content=new StackPanel();
  var popup=new Popup{PlacementTarget=types,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true};
  var root=new DockPanel();
  popup.Child=new Border{Child=root,Background=Theme.Brush("Card"),BorderBrush=Theme.Brush("Edge"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),Padding=new Thickness(14),Width=310,Resources=w.Resources};
  var actions=new StackPanel{Orientation=Orientation.Horizontal};
  DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);
  root.Children.Add(new ScrollViewer{Content=content,MaxHeight=Math.Min(370,w.ActualHeight*.5),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  void Header(string text){
   content.Children.Add(new TextBlock{Text=text,Foreground=Theme.Brush("Accent"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,5,0,7)});
  }
  void Choice<T>(T value,string text,HashSet<T> chosen){
   var box=new CheckBox{Content=text,IsChecked=chosen.Contains(value),Margin=new Thickness(0,0,0,6),Foreground=Theme.Brush("Ink")};
   box.Click+=(s,e)=>{if(box.IsChecked==true)chosen.Add(value);else chosen.Remove(value);QuickLabels();Filter();};
   content.Children.Add(box);
  }
  Header("Equipment slots");
  foreach(var slot in lists["Equipment slot"].Concat(quickSlots).Where(s=>!string.IsNullOrEmpty(s)).Distinct().OrderBy(s=>s))Choice(slot,slot,quickSlots);
  Header("Item categories");
  var hidden=Hidden();
  foreach(var c in labels.OrderBy(i=>i.Value))Choice(c.Key,c.Value+(hidden.Contains(c.Key)?" (hidden)":""),quickCategories);
  actions.Children.Add(Btn("All types",()=>{
   quickSlots.Clear();quickCategories.Clear();
   foreach(var box in content.Children.OfType<CheckBox>())box.IsChecked=false;
   QuickLabels();Filter();
  }));
  actions.Children.Add(Btn("Done",()=>popup.IsOpen=false));
  root.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){popup.IsOpen=false;e.Handled=true;}};
  popup.Closed+=(s,e)=>{types.IsHitTestVisible=true;types.Focus();};
  types.IsHitTestVisible=false;popup.IsOpen=true;content.Children.OfType<CheckBox>().First().Focus();
 }
}
