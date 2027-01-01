// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Globalization;

partial class View {
 static Brush tagBackground=>Theme.Brush("Tag");
 static Brush tagText=>Theme.Brush("Accent");
 static Brush lightRule=>Theme.Brush("Edge");
 static Brush darkRule=>lightRule;
 internal static void Dividers(TextBlock line,bool dark=false){
  var parts=System.Text.RegularExpressions.Regex.Split(line.Text,@" {3,}/ {3,}");
  if(parts.Length<2)return;
  line.Inlines.Clear();
  foreach(var part in parts.Where(s=>!string.IsNullOrWhiteSpace(s))){
   if(line.Inlines.Count>0)line.Inlines.Add(new InlineUIContainer(new Border{
    Width=1,Height=line.FontSize,Background=dark?darkRule:lightRule,Margin=new Thickness(11,0,11,0)
   }){BaselineAlignment=BaselineAlignment.Center});
   line.Inlines.Add(new Run(part));
  }
 }
 static Border Tag(string text,bool wrap){
  return new Border{CornerRadius=new CornerRadius(5),Background=tagBackground,
   Padding=new Thickness(7,3,7,3),Margin=new Thickness(0,wrap?2:0,5,wrap?2:0),
   VerticalAlignment=VerticalAlignment.Center,Child=new TextBlock{Text=text,Foreground=tagText,
    FontSize=13,TextWrapping=wrap?TextWrapping.Wrap:TextWrapping.NoWrap}};
 }
 static void Tags(StackPanel host,bool center,params string[] values){
  var row=new WrapPanel{HorizontalAlignment=center?HorizontalAlignment.Center:HorizontalAlignment.Left,Margin=new Thickness(0,3,0,1)};
  foreach(var text in values.Where(t=>!string.IsNullOrWhiteSpace(t)))row.Children.Add(Tag(text,true));
  if(row.Children.Count>0)host.Children.Add(row);
 }
 class ListColumn:DataGridTextColumn,IValueConverter {
  protected override FrameworkElement GenerateElement(DataGridCell cell,object item){
   var host=new ContentControl{VerticalAlignment=VerticalAlignment.Center,ClipToBounds=true,Focusable=false};
   host.SetBinding(ContentControl.ContentProperty,new Binding(((Binding)Binding).Path.Path){Converter=this});
   return host;
  }
  public object Convert(object value,Type type,object parameter,CultureInfo culture){
   var text=value as string;
   if(string.IsNullOrWhiteSpace(text)||text=="—")return new TextBlock{Text=text};
   var key=((Binding)Binding).Path.Path;
   var separator=key=="Slot"||key=="Mythic"?", ":key=="Summary"?"   /   ":key=="Set"||key.EndsWith("Place")?"  /  ":" / ";
   var parts=text.Split(new[]{separator},StringSplitOptions.RemoveEmptyEntries);
   var strip=new StackPanel{Orientation=Orientation.Horizontal,ToolTip=string.Join("\n",parts)};
   foreach(var part in parts)strip.Children.Add(Tag(part,false));
   return strip;
  }
  public object ConvertBack(object value,Type type,object parameter,CultureInfo culture){throw new NotSupportedException();}
 }
 static void StyleLists(DataGrid table){
  var fields=new[]{"Place","PackNames","Mythic","Reaper","Slot","Set","Summary","Item.Place","Item.World"};
  for(int i=0;i<table.Columns.Count;i++){
   if(!(table.Columns[i] is DataGridTextColumn c)||!(c.Binding is Binding b))continue;
   bool name=b.Path.Path=="Name"||b.Path.Path=="Item.Name";
   if(!name&&!fields.Contains(b.Path.Path))continue;
   DataGridTextColumn next=name?(DataGridTextColumn)new ItemColumn():new ListColumn();
   next.Header=c.Header;next.Binding=b;next.SortMemberPath=b.Path.Path;next.Width=c.Width;
   table.Columns.RemoveAt(i);table.Columns.Insert(i,next);
  }
 }
}
