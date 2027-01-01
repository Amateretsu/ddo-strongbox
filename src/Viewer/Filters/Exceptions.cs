// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

partial class View {
 public class ExceptionKey {
  public string Name {get;set;}
  public int? ML {get;set;}
  public string Rank=>ML.HasValue?"ML "+ML:"ML not recorded";
  public bool Matches(Item x)=>Fields.Equal(Name,x.Name)&&ML==x.MinimumLevel;
 }
 List<ExceptionKey> exceptions=new List<ExceptionKey>();
 string ExceptionsFile=>Path.Combine(Path.GetDirectoryName(path),"always-show.json");
 bool exceptionError;
 void ReadExceptions(){
  try{
   exceptions=File.Exists(ExceptionsFile)?serializer.Deserialize<List<ExceptionKey>>(File.ReadAllText(ExceptionsFile)):new List<ExceptionKey>();
   if(exceptions==null||exceptions.Any(k=>k==null||string.IsNullOrEmpty(k.Name)))throw new InvalidDataException("Missing item name");
  }catch(Exception error){
   exceptions=new List<ExceptionKey>();exceptionError=true;
   MessageBox.Show(w,"Could not read Always Show exceptions. Your file will stay unchanged.\n"+error.Message,"DDO Strongbox");
  }
 }
 bool Exempt(Item x)=>exceptions.Any(k=>k.Matches(x));
 bool ChangeException(ExceptionKey key,bool add){
  try{
   if(exceptionError)throw new IOException("Check "+ExceptionsFile+" before editing exceptions.");
   var next=exceptions.Where(k=>!Fields.Equal(k.Name,key.Name)||k.ML!=key.ML).ToList();
   if(add)next.Add(key);
   Directory.CreateDirectory(Path.GetDirectoryName(ExceptionsFile));
   var temp=ExceptionsFile+"."+Guid.NewGuid()+".tmp";
   File.WriteAllText(temp,serializer.Serialize(next));
   if(File.Exists(ExceptionsFile))File.Replace(temp,ExceptionsFile,null);else File.Move(temp,ExceptionsFile);
   exceptions=next;
   ExclusionCounts(db.Rows);Filter();reloadExceptions?.Invoke();
   return true;
  }catch(Exception error){MessageBox.Show(w,error.Message,"Could not save Always Show");return false;}
 }
 void RowMenu(DataGrid table,Func<object,MenuItem> action){
  table.LoadingRow+=(sender,args)=>{
   var row=args.Row;
   var entry=action(row.Item);
   row.ContextMenu=null;
   if(entry==null)return;
   var menu=new ContextMenu{Resources=w.Resources,Background=Theme.Brush("Card"),Foreground=Theme.Brush("Ink")};
   menu.Items.Add(entry);
   menu.Opened+=(s,e)=>table.SelectedItem=row.Item;
   row.ContextMenu=menu;
  };
  table.UnloadingRow+=(sender,args)=>args.Row.ContextMenu=null;
 }
 MenuItem ExceptionAction(Item x,bool add,Action after=null){
  var key=new ExceptionKey{Name=x.Name,ML=x.MinimumLevel};
  var command=Entry(add?"Always Show":"Remove Always Show",()=>{
   if(ChangeException(key,add))after?.Invoke();
  });
  command.ToolTip="All copies of "+x.Name+" / "+key.Rank;
  return command;
 }
 void ManageExceptions(Window owner,Action after){
  if(panes.Any(i=>i.Key=="exceptions")){SelectPane(panes.First(i=>i.Key=="exceptions"));return;}
  var body=new DockPanel{Margin=new Thickness(16)};
  var win=new Window{Foreground=Theme.Brush("Ink"),Owner=owner,Resources=w.Resources,Title="Always Show",Width=620,Height=415,Background=Theme.Brush("Paper"),Content=body,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var info=new TextBlock{Text="These exceptions apply to current and future copies with the same name and minimum level. Search and filter rules still apply.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)};
  DockPanel.SetDock(info,Dock.Top);body.Children.Add(info);
  var list=Table("Item|Name|388","Minimum level|Rank|158");
  var remove=Btn("Remove exception",()=>{
   if(list.SelectedItem is ExceptionKey key&&ChangeException(key,false)){
    after();if(exceptions.Count==0)win.Close();else {list.ItemsSource=exceptions.OrderBy(k=>k.Name).ToList();list.SelectedIndex=0;}
   }
  });
  remove.Margin=new Thickness(0,8,0,0);DockPanel.SetDock(remove,Dock.Bottom);body.Children.Add(remove);
  list.ItemsSource=exceptions.OrderBy(k=>k.Name).ToList();list.SelectedIndex=0;body.Children.Add(list);
  reloadExceptions=()=>{list.ItemsSource=exceptions.OrderBy(k=>k.Name).ToList();list.SelectedIndex=0;};
  OpenPane("exceptions",()=>win);
 }
}
