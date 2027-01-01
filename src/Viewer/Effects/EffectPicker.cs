// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

class EffectPicker:ToggleButton {
 internal readonly TextBox Search=new TextBox{Padding=new Thickness(7,5,7,5),Margin=new Thickness(7)};
 internal readonly ListBox Choices=new ListBox{Height=235,BorderThickness=new Thickness(0),IsTextSearchEnabled=false};
 internal readonly Popup Flyout=new Popup{Placement=PlacementMode.Bottom,StaysOpen=false};
 readonly TextBlock title=new TextBlock{TextTrimming=TextTrimming.CharacterEllipsis};
 string[] options;
 readonly string subject;
 readonly EffectCatalog catalog;
 internal string SelectedItem {get;private set;}
 internal int SelectedIndex=>Array.IndexOf(options,SelectedItem);
 internal void SetChoices(string[] list,string previous){
  options=list;Label(list.Contains(previous)?previous:list.FirstOrDefault());
  if(Flyout.IsOpen)Narrow();
 }
 readonly Action<string> changed;
 readonly TextBlock hint=new TextBlock{Margin=new Thickness(9,5,9,4),Foreground=Theme.Brush("Muted")};
 public EffectPicker(string[] values,string selected,Action<string> set,ResourceDictionary resources,string subject="effects",EffectCatalog catalog=null){
  this.catalog=catalog;
  this.subject=subject;
  System.Windows.Automation.AutomationProperties.SetName(Search,"Search "+subject);
  Resources=resources;Foreground=Theme.Brush("Ink");
  options=values;changed=set;
  Width=235;MinHeight=29;Padding=new Thickness(8,3,7,3);Margin=new Thickness(0,0,7,0);
  Background=Theme.Brush("Card");HorizontalContentAlignment=HorizontalAlignment.Stretch;
  var label=new DockPanel();
  var arrow=new TextBlock{Text="▾",Foreground=Theme.Brush("Accent"),Margin=new Thickness(6,0,0,0)};
  DockPanel.SetDock(arrow,Dock.Right);label.Children.Add(arrow);label.Children.Add(title);Content=label;
  Label(selected);
  Flyout.PlacementTarget=this;
  var panel=new StackPanel{Width=325};
  panel.Children.Add(hint);panel.Children.Add(Search);panel.Children.Add(Choices);
  Flyout.Child=new Border{Resources=resources,Background=Theme.Brush("Card"),BorderBrush=Theme.Brush("Accent"),BorderThickness=new Thickness(1),Child=panel};
  Search.TextChanged+=(s,e)=>Narrow();
  Checked+=(s,e)=>{
   Search.Clear();Narrow();Flyout.IsOpen=true;
   Dispatcher.BeginInvoke(new Action(()=>{if(Flyout.IsOpen)Keyboard.Focus(Search);}),DispatcherPriority.Input);
  };
  Unchecked+=(s,e)=>Flyout.IsOpen=false;
  Flyout.Closed+=(s,e)=>IsChecked=false;
  Unloaded+=(s,e)=>Flyout.IsOpen=false;
  Choices.PreviewMouseLeftButtonUp+=(s,e)=>{
   if(ItemsControl.ContainerFromElement(Choices,e.OriginalSource as DependencyObject) is ListBoxItem item){
    Choices.SelectedItem=item.Content;Commit();e.Handled=true;
   }
  };
  panel.PreviewKeyDown+=(s,e)=>{
   switch(e.Key){
    case Key.Escape:Flyout.IsOpen=false;Focus();break;
    case Key.Enter:Commit();break;
    case Key.Up:case Key.Down:
     if(Choices.Items.Count>0){
      Choices.SelectedIndex=Math.Max(0,Math.Min(Choices.Items.Count-1,Choices.SelectedIndex+(e.Key==Key.Up?-1:1)));
      Choices.ScrollIntoView(Choices.SelectedItem);
     }break;
    default:return;
   }
   e.Handled=true;
  };
 }
 void Label(string text){
  SelectedItem=text;
  title.Text=string.IsNullOrEmpty(text)?"Search effects…":text;
  ToolTip=string.IsNullOrEmpty(text)?"Choose an effect by name":text;
 }
 void Narrow(){
  string term=Search.Text.Trim().Replace('’','\'');
  var matches=term.Length>0?catalog?.AliasMatches(term):null;
  var selection=options.Where(n=>term.Length==0||matches?.Contains(n)==true||n.Replace('’','\'').IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)
    .OrderBy(n=>string.Equals(n,term,StringComparison.OrdinalIgnoreCase)?0:n.StartsWith(term,StringComparison.OrdinalIgnoreCase)?1:2).ThenBy(n=>term.Length==0?0:n.Length).ToArray();
  Choices.ItemsSource=selection;
  hint.Text=selection.Length==0?"No matching "+subject:"Search "+subject+"   /   "+selection.Length+" available";View.Dividers(hint);
  if(selection.Length>0){Choices.SelectedIndex=0;Choices.ScrollIntoView(selection[0]);}
 }
 internal void Commit(){
  if(!(Choices.SelectedItem is string value))return;
  Label(value);Flyout.IsOpen=false;changed(value);Focus();
 }
}
