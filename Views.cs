// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class View {
 public class ColumnState {
  public string Id {get;set;}
  public double Width {get;set;}
  public bool Visible {get;set;}
 }
 public class InventoryView {
  public string Name {get;set;}
  public List<ColumnState> Columns {get;set;}
  public List<SortDescription> Sorts {get;set;}
  public string Effect {get;set;}
  public string Bonus {get;set;}
  public bool Descending {get;set;}
 }
 public class ViewStore {
  public List<InventoryView> Saved {get;set;}=new List<InventoryView>();
  public string Active {get;set;}
 }
 ViewStore views=new ViewStore();
 InventoryView original;
 bool invalidViews;
 string ViewsFile=>Path.Combine(Path.GetDirectoryName(path),"views.json");
 string ColumnKey(DataGridColumn col)=>col==rankColumn?"@rank":col.SortMemberPath;
 InventoryView Snapshot(string name)=>new InventoryView{
  Name=name,Effect=sortEffect,Bonus=sortBonus,Descending=highFirst,
  Sorts=grid.Items.SortDescriptions.ToList(),
  Columns=grid.Columns.OrderBy(c=>c.DisplayIndex).Select(c=>new ColumnState{
   Id=ColumnKey(c),Width=c.Width.IsAbsolute?c.Width.Value:Math.Max(24,c.ActualWidth),Visible=c.Visibility==Visibility.Visible
  }).ToList()
 };
 void InitViews(){
  original=Snapshot(null);
  Hook("Views",ViewMenu);
  ViewHint();
 }
 void ViewHint(){
  Get<Button>("Views").ToolTip=(views.Active??"Default view")+"\nDrag headers to reorder. Resize at a header edge, then save a view.";
 }
 void ReadViews(){
  if(!File.Exists(ViewsFile))return;
  try{
   var file=serializer.Deserialize<ViewStore>(File.ReadAllText(ViewsFile));
   if(file.Saved.Any(x=>string.IsNullOrWhiteSpace(x.Name)||x.Columns==null||x.Sorts==null||x.Columns.Any(c=>c==null||c.Width<=0||c.Width>100000)))throw new InvalidDataException("Invalid view");
   foreach(var savedView in file.Saved)savedView.Effect=GameText.Label(savedView.Effect);
   views=file;
   if(!prefs.LastView)views.Active=views.Saved.FirstOrDefault(x=>Fields.Equal(x.Name,prefs.ViewName))?.Name;
   ApplyView(views.Saved.FirstOrDefault(x=>x.Name==views.Active)??original);
  }catch(Exception err){
   invalidViews=true;views=new ViewStore();ApplyView(original);
   MessageBox.Show(w,"Could not load views. The saved file will remain unchanged.\n"+err.Message,"DDO Strongbox");
  }
 }
 bool StoreViews(List<InventoryView> savedViews,string active){
  try{
   if(invalidViews)throw new IOException("Check "+ViewsFile+" before editing views.");
   var next=new ViewStore{Saved=savedViews,Active=active};
   Directory.CreateDirectory(Path.GetDirectoryName(ViewsFile));
   string temp=ViewsFile+"."+Guid.NewGuid()+".tmp";
   File.WriteAllText(temp,serializer.Serialize(next));
   if(File.Exists(ViewsFile))File.Replace(temp,ViewsFile,null);else File.Move(temp,ViewsFile);
   views=next;ViewHint();return true;
  }catch(Exception err){MessageBox.Show(w,err.Message,"Could not save views");return false;}
 }
 List<SortDescription> pendingSort;
 void BindItems(List<Item> rows){
  var sorts=pendingSort??grid.Items.SortDescriptions.ToList();
  pendingSort=null;
  grid.ItemsSource=rows;
  foreach(var c in grid.Columns)c.SortDirection=null;
  using(grid.Items.DeferRefresh()){
   grid.Items.SortDescriptions.Clear();
   if(sortEffect==null)foreach(var s in sorts){
    var col=grid.Columns.FirstOrDefault(c=>c!=rankColumn&&c!=effectsColumn&&ColumnKey(c)==s.PropertyName);
    if(col==null)continue;
    grid.Items.SortDescriptions.Add(s);
    col.SortDirection=s.Direction;
   }
  }
  if(sortEffect!=null)rankColumn.SortDirection=highFirst?ListSortDirection.Descending:ListSortDirection.Ascending;
 }
 void ApplyView(InventoryView view){
  pendingSort=view.Sorts;
  SetSort(view.Effect,view.Bonus,view.Descending);
  int index=0;
  foreach(var state in view.Columns){
   var col=grid.Columns.FirstOrDefault(c=>ColumnKey(c)==state.Id);
   if(col==null)continue;
   col.DisplayIndex=index++;
   col.Width=state.Width;
   if(col!=rankColumn)col.Visibility=state.Visible?Visibility.Visible:Visibility.Collapsed;
  }
  if(!grid.Columns.Any(c=>c!=rankColumn&&c.Visibility==Visibility.Visible))grid.Columns[0].Visibility=Visibility.Visible;
  ViewHint();
  if(grid.Items.Count>0)grid.ScrollIntoView(grid.Items[0],grid.Columns.Where(k=>k.Visibility==Visibility.Visible).OrderBy(k=>k.DisplayIndex).First());
 }
 void SelectView(InventoryView view){
  if(StoreViews(views.Saved,view.Name))ApplyView(view);
 }
 bool SaveView(string name){
  var next=views.Saved.Where(x=>!Fields.Equal(x.Name,name)).ToList();
  next.Add(Snapshot(name));return StoreViews(next,name);
 }
 void DeleteView(InventoryView view){
  bool reset=views.Active==view.Name;
  if(StoreViews(views.Saved.Where(v=>v!=view).ToList(),reset?null:views.Active)&&reset)ApplyView(original);
 }
 void ViewMenu(){
  var columns=new MenuItem{Header="Columns"};
  foreach(var c in grid.Columns.Where(c=>c!=rankColumn).OrderBy(c=>c.DisplayIndex)){
   var toggle=new MenuItem{Header=c.Header,IsCheckable=true,IsChecked=c.Visibility==Visibility.Visible,StaysOpenOnClick=true};
   toggle.Click+=(s,e)=>{
    if(!toggle.IsChecked&&!grid.Columns.Any(k=>k!=c&&k!=rankColumn&&k.Visibility==Visibility.Visible))toggle.IsChecked=true;
    c.Visibility=toggle.IsChecked?Visibility.Visible:Visibility.Collapsed;
   };
   columns.Items.Add(toggle);
  }
  var remove=new MenuItem{Header="Delete view",IsEnabled=views.Saved.Count>0};
  var entries=new List<MenuItem>{columns,Entry("Save view…",SaveViewDialog),remove};
  foreach(var view in new[]{original}.Concat(views.Saved.OrderBy(x=>x.Name))){
   var option=Entry(view.Name??"Default view",()=>SelectView(view));
   option.IsChecked=view.Name==views.Active;entries.Add(option);
   if(view!=original)remove.Items.Add(Entry(view.Name,()=>{
    if(MessageBox.Show(w,"Delete “"+view.Name+"”?","Delete view",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)DeleteView(view);
   }));
  }
  Menu(Get<Button>("Views"),entries);
 }
 void SaveViewDialog(){
  var panel=new StackPanel{Margin=new Thickness(18)};
  var dialog=new Window{Foreground=Theme.Brush("Ink"),Owner=w,Resources=w.Resources,Title="Save inventory view",WindowStartupLocation=WindowStartupLocation.CenterOwner,SizeToContent=SizeToContent.Height,Width=410,ResizeMode=ResizeMode.NoResize,Content=panel,FontSize=14,Background=Theme.Brush("Paper")};
  panel.Children.Add(Caption("View name"));
  var name=new TextBox{Text=views.Active??"",MaxLength=60,Padding=new Thickness(6),Margin=new Thickness(0,6,0,12)};
  panel.Children.Add(name);
  panel.Children.Add(new TextBlock{Text="Saves column order, widths, visibility and sorting. Filters stay separate.",TextWrapping=TextWrapping.Wrap});
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};
  var cancel=Btn("Cancel",()=>dialog.Close());buttons.Children.Add(cancel);
  var save=Btn("Save",()=>{
   string key=name.Text.Trim();
   if(views.Saved.Any(v=>Fields.Equal(v.Name,key))&&MessageBox.Show(Window.GetWindow(panel)??w,"Replace “"+key+"”?","Save view",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   if(SaveView(key))dialog.Close();
  });
  void Validate(){save.IsEnabled=!string.IsNullOrWhiteSpace(name.Text)&&!Fields.Equal(name.Text.Trim(),"Default view");}
  Validate();name.TextChanged+=(s,e)=>Validate();save.IsDefault=true;buttons.Children.Add(save);
  panel.Children.Add(buttons);panel.Loaded+=(s,e)=>{name.Focus();name.SelectAll();};OpenPane("view",()=>dialog,true);
 }
}
