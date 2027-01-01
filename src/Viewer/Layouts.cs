// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class View {
 const string Stacked="Stacked",Right="Details on right",Left="Filters on left",Only="Inventory only";
 static readonly string[] Modes={Stacked,Right,Left,Only};
 string mode=Stacked;
 bool folded;
 bool Sidebar=>mode==Left&&!folded&&!quickMode;
 string LayoutPath=>Path.Combine(profileFolder,"layout.txt");
 bool protectLayout;
 string ReadLayout(){
  try{
   var value=LocalFiles.ReadOptionalText(LayoutPath)?.Trim();
   if(value==null)return Right;
   if(Modes.Contains(value))return value;
   protectLayout=true;
  }catch(System.Text.DecoderFallbackException){protectLayout=true;}
  catch(IOException){protectLayout=true;}catch(UnauthorizedAccessException){protectLayout=true;}
  return Right;
 }
 void SaveLayout(string next){
  if(protectLayout)throw new IOException("The original layout file could not be read and has been preserved.");
  LocalFiles.WriteText(LayoutPath,next);
 }
 void InitLayout(bool test){
  var selector=Box("LayoutMode");
  selector.ItemsSource=Modes;selector.SelectedItem=Stacked;
  var previous=ReadLayout();
  bool starting=true;
  if(protectLayout)selector.ToolTip="Unreadable layout file preserved. Layout changes are temporary.";
  selector.SelectionChanged+=(s,e)=>{
   if(!(selector.SelectedItem is string next)||mode==next)return;
   mode=next;folded=false;ArrangePanels();
   if(starting||protectLayout)return;
   try{
    SaveLayout(next);
    selector.ToolTip="Switch layout";
   }catch(Exception err){
    selector.ToolTip="Could not save layout. "+err.Message;
    if(!test)MessageBox.Show(w,selector.ToolTip.ToString(),"DDO Strongbox");
   }
  };
  if(!test){selector.SelectedItem=Modes.Contains(prefs.Layout)?prefs.Layout:previous;Fold(prefs.Collapse);}
  starting=false;
 }
 void Fold(bool hide){
  if(folded==hide||mode==Only)return;
  folded=hide;ArrangePanels();
 }
 static GridLength Star(double n=1)=>new GridLength(n,GridUnitType.Star);
 static void Divide(Grid area,FrameworkElement first,GridSplitter split,FrameworkElement second,bool horizontal,
                    GridLength sizeA,GridLength sizeB,double minA,double minB,bool both){
  area.RowDefinitions.Clear();area.ColumnDefinitions.Clear();
  Grid.SetRow(first,0);Grid.SetColumn(first,0);
  Grid.SetColumn(split,horizontal?1:0);Grid.SetRow(split,horizontal?0:1);
  Grid.SetColumn(second,horizontal?2:0);Grid.SetRow(second,horizontal?0:2);
  split.ResizeDirection=horizontal?GridResizeDirection.Columns:GridResizeDirection.Rows;
  split.ResizeBehavior=GridResizeBehavior.PreviousAndNext;
  split.Visibility=both?Visibility.Visible:Visibility.Collapsed;
  if(horizontal){
   area.ColumnDefinitions.Add(new ColumnDefinition{Width=sizeA,MinWidth=minA});
   area.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(8)});
   area.ColumnDefinitions.Add(new ColumnDefinition{Width=sizeB,MinWidth=minB});
  }else{
   area.RowDefinitions.Add(new RowDefinition{Height=sizeA,MinHeight=minA});
   area.RowDefinitions.Add(new RowDefinition{Height=new GridLength(both?8:0)});
   area.RowDefinitions.Add(new RowDefinition{Height=sizeB,MinHeight=minB});
  }
 }
 void ArrangePanels(){
  bool only=mode==Only,side=Sidebar,right=mode==Right;
  var builder=Get<Border>("BuilderPanel");
  var details=Get<Border>("DetailsPanel");
  var scroll=Get<ScrollViewer>("Scroll");
  var layout=Get<Grid>("Layout");
  var lower=Get<Grid>("InventoryLayout");
  var results=Get<DockPanel>("ResultsPanel");
  var oldDetailHeight=details.ActualHeight;
  builder.Visibility=details.Visibility=only?Visibility.Collapsed:Visibility.Visible;
  scroll.Visibility=folded||quickMode?Visibility.Collapsed:Visibility.Visible;
  scroll.HorizontalScrollBarVisibility=side?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
  Host.MinWidth=side?0:720;
  Get<WrapPanel>("BuilderBar").Margin=new Thickness(0,0,0,folded?0:6);
  QuickLayout();
  bool compact=folded||quickMode;
  var first=only?new GridLength(0):compact?GridLength.Auto:side?new GridLength(395):Star(.95);
  Divide(layout,builder,Get<GridSplitter>("BuilderSplit"),results,side,first,Star(1.6),only||compact?0:side?345:135,side?465:190,!only&&!compact);
  var lastSize=only?new GridLength(0):right?new GridLength(405):folded&&oldDetailHeight>0?new GridLength(Math.Max(90,oldDetailHeight)):side?Star(.38):Star(.60);
  Divide(lower,grid,Get<GridSplitter>("DetailsSplit"),details,right,Star(),lastSize,right?450:85,only?0:right?250:65,!only);
  IndicateRules();
  if(db!=null){
   busy=true;
   try{last.Clear();Host.Children.Clear();Host.Children.Add(Group(query.Root,0));}
   finally{busy=false;}
   Detail();
  }
 }
 void IndicateRules(){
  var button=Get<Button>("ShowRules");
  button.Visibility=mode==Only&&(quickMode?typeCount>0||limitedML:query.Root.Active)?Visibility.Visible:Visibility.Collapsed;
  button.Content=Get<TextBlock>("RuleCount").Text;
 }
 Panel ArrangeRule(Panel line,Rule rule){
  var controls=line.Children.Cast<FrameworkElement>().ToArray();
  line.Children.Clear();
  var block=new StackPanel{Margin=new Thickness(0,9,0,0)};
  void Row(params FrameworkElement[] parts){
   var row=new WrapPanel();
   foreach(var part in parts)row.Children.Add(part);
   WrapControls(row);block.Children.Add(row);
  }
  Row(controls[0],controls[1],controls.Last());
  if(rule.Effect){
   Row(controls[2]);Row(controls[3],controls[4]);
   if(rule.NeedsRank)Row(controls[5],controls[6]);else Row(controls[5]);
  }else{
   Row(controls.Skip(2).Take(controls.Length-3).ToArray());
  }
  return block;
 }
 // Sidebar rules wrap as the user drags the splitter.
 void WrapControls(Panel row){
  foreach(FrameworkElement el in row.Children){
   var m=el.Margin;el.Margin=new Thickness(m.Left,m.Top,m.Right,5);
   if(el is ComboBox cb && cb.Width>235)cb.Width=235;
  }
 }
}
