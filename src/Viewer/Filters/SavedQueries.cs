// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class View {
 Dictionary<string,Query> saved=new Dictionary<string,Query>(StringComparer.OrdinalIgnoreCase);
 string current;

 string QueriesFile=>Path.Combine(profileFolder,"queries.json");
 Query Copy(Query q)=>serializer.Deserialize<Query>(serializer.Serialize(q));
 bool blocked;
 string ReadQueries(){
  var valid=new Dictionary<string,Query>(StringComparer.OrdinalIgnoreCase);
  var invalid=new List<string>();
  try{
   var entries=LocalFiles.ReadOptionalJson<Dictionary<string,object>>(QueriesFile)??new Dictionary<string,object>();
   foreach(var pair in entries){
    try{
     if(string.IsNullOrWhiteSpace(pair.Key)||!(pair.Value is IDictionary<string,object> raw)||
        !raw.ContainsKey("Root"))throw new InvalidDataException();
     var q=serializer.ConvertToType<Query>(raw);
     if(q.Root?.Children==null)throw new InvalidDataException();
     q.World=q.World?.Replace(" \u00b7 "," / ");
     q.Root.Upgrade();
     if(!q.Root.WellFormed()||q.AccountKey!=null&&string.IsNullOrWhiteSpace(q.World))
      throw new InvalidDataException();
     valid.Add(pair.Key,q);
    }catch(Exception){invalid.Add(string.IsNullOrWhiteSpace(pair.Key)?"(unnamed)":pair.Key);}
   }
  }catch(Exception ex){
   blocked=true;
   return "Could not read saved queries. The file will be left unchanged.\n"+ex.Message;
  }
  saved=valid;
  blocked=invalid.Count>0;
  return blocked?"These queries could not be loaded: "+string.Join(", ",invalid)+
   ". Other queries can be used. Saving and deleting are disabled to preserve queries.json.":null;
 }
 void ReadSaved(){
  var warning=ReadQueries();
  if(warning!=null)MessageBox.Show(warning,"DDO Strongbox");
 }
 // Re-resolve labels after folder order changes. Never reuse an ordinal for an absent key.
 const string MissingAccount=" (unavailable)";
 static string AccountLabel(Cache cache,string label,string key){
  if(key==null||label==null)return label;
  return cache.Accounts.FirstOrDefault(pair=>pair.Value==key).Key??
   (label.EndsWith(MissingAccount,StringComparison.Ordinal)?label:label+MissingAccount);
 }
 static void ResolveAccounts(Query q,Cache cache){
  if(q.World!=null)q.World=AccountLabel(cache,q.World,q.AccountKey);
  // Presence rules hide their value until the operator changes. Keep confirmed
  // labels current, but never offer an unconfirmed number as a default.
  foreach(var r in q.Root.AccountRules()){
   if(r.AccountKey!=null)r.Value=AccountLabel(cache,r.Value,r.AccountKey);
   else if(r.NoValue)r.Value="";
  }
 }
 Query PrepareQuery(string name,Func<string,bool> confirm){
  var q=Copy(saved[name]);
  var rules=q.Root.AccountRules().Where(r=>!r.NoValue&&r.AccountKey==null).ToList();
  var legacy=rules.Select(r=>r.Value).ToList();
  if(q.World!=null&&q.AccountKey==null)legacy.Add(q.World);
  foreach(var label in legacy.Distinct(StringComparer.OrdinalIgnoreCase)){
   if(!db.Accounts.TryGetValue(label,out var key)){
    MessageBox.Show(w,"The saved account "+label+" is unavailable. Refresh when its cache is available.","Saved query");
    return null;
   }
   var owners=db.Rows.Where(x=>x.AccountKey==key&&x.Owner!=null).Select(x=>x.Owner).Distinct().OrderBy(x=>x).Take(5);
   if(!confirm("This older query uses "+label+". Account numbers can change. Use the current match?"+
      "\nCharacters: "+string.Join(", ",owners.DefaultIfEmpty("None cached"))+
      "\nSave the query to remember this account."))return null;
   if(Fields.Equal(q.World,label)&&q.AccountKey==null)q.AccountKey=key;
   foreach(var rule in rules.Where(r=>Fields.Equal(r.Value,label)))rule.AccountKey=key;
  }
  ResolveAccounts(q,db);
  return q;
 }
 void Store(string name,Query q){
  if(blocked)throw new IOException("Saved queries could not be loaded. Check "+QueriesFile);
  var next=new Dictionary<string,Query>(saved,StringComparer.OrdinalIgnoreCase);
  if(q==null)next.Remove(name);else next[name]=Copy(q);
  LocalFiles.WriteJson(QueriesFile,next);
  saved=next;
 }
 Popup savedMenu;
 void LoadQuery(string name,bool edit){
  if(savedMenu!=null)savedMenu.IsOpen=false;
  var next=PrepareQuery(name,message=>MessageBox.Show(w,message,"Confirm saved account",MessageBoxButton.YesNo,
   MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes);
  if(next==null)return;
  if(quickMode){quickMode=false;ArrangePanels();}
  if(edit)Fold(false);
  Apply(next,name);
  if(edit){
   Get<ScrollViewer>("Scroll").ScrollToHome();
   Get<Button>("Save").ToolTip="Save your changes to "+name+" or enter a new name to save a copy.";
  }
 }
 void DeleteQuery(string name){
  savedMenu.IsOpen=false;
  if(MessageBox.Show(w,"Delete saved query “"+name+"”?","DDO Strongbox",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  try{
   Store(name,null);
   if(Fields.Equal(current,name)){current=null;Get<TextBlock>("Current").Text="";}
  }catch(Exception ex){MessageBox.Show(w,ex.Message,"Could not delete");}
 }
 DockPanel QueryRow(string name){
  var row=new DockPanel{Background=Brushes.Transparent,Margin=new Thickness(0,2,0,2)};
  var actions=new StackPanel{Orientation=Orientation.Horizontal,Opacity=0,IsHitTestVisible=false};
  DockPanel.SetDock(actions,Dock.Right);
  var edit=Btn("Edit",()=>LoadQuery(name,true),"Open the query in the filter builder");
  var remove=Btn("Delete",()=>DeleteQuery(name),"Delete this saved query");
  remove.IsEnabled=!blocked;
  actions.Children.Add(edit);actions.Children.Add(remove);
  row.Children.Add(actions);
  var load=Btn(name,()=>LoadQuery(name,false),name);
  load.Content=new TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis,Width=211};
  row.Children.Add(load);
  void Reveal(bool show){actions.Opacity=show?1:0;actions.IsHitTestVisible=show;}
  row.MouseEnter+=(s,e)=>Reveal(true);
  row.MouseLeave+=(s,e)=>Reveal(row.IsKeyboardFocusWithin);
  row.IsKeyboardFocusWithinChanged+=(s,e)=>Reveal(row.IsKeyboardFocusWithin||row.IsMouseOver);
  return row;
 }
 void Saved(){
  if(db==null)return;
  if(savedMenu!=null&&savedMenu.IsOpen){savedMenu.IsOpen=false;return;}
  var choices=new StackPanel();
  foreach(var name in saved.Keys.OrderBy(n=>n))choices.Children.Add(QueryRow(name));
  if(saved.Count==0)choices.Children.Add(Caption("No queries saved yet"));
  var scroller=new ScrollViewer{Content=choices,MaxHeight=355,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  var border=new Border{Resources=w.Resources,Child=scroller,Background=Theme.Brush("Card"),BorderBrush=Theme.Brush("Line"),BorderThickness=new Thickness(1),Padding=new Thickness(7),Width=425};
  savedMenu=new Popup{PlacementTarget=Get<Button>("Saved"),Placement=PlacementMode.Bottom,StaysOpen=false,Child=border};
  border.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){savedMenu.IsOpen=false;e.Handled=true;}};
  savedMenu.IsOpen=true;
 }

 void Save(){
  if(db==null)return;
  if(blocked){MessageBox.Show(w,"Check queries.json before saving. The original file is protected.","DDO Strongbox");return;}
  if(!query.Root.Valid(lists,library)){MessageBox.Show(w,"Complete each rule before saving.","DDO Strongbox");return;}
  var panel=new StackPanel{Margin=new Thickness(20)};
  var dialog=new Window{Foreground=Theme.Brush("Ink"),Owner=w,Resources=w.Resources,Title="Save query",WindowStartupLocation=WindowStartupLocation.CenterOwner,SizeToContent=SizeToContent.Height,Width=440,ResizeMode=ResizeMode.NoResize,Content=panel,FontSize=14,Background=Theme.Brush("Paper")};
  panel.Children.Add(Caption("Query name"));
  var input=new TextBox{Text=current??"",MaxLength=80,Padding=new Thickness(6),Margin=new Thickness(0,8,0,8)};
  panel.Children.Add(input);
  panel.Children.Add(new TextBlock{Text="Includes server, character, storage and augment settings. The quick name search is temporary. Use a new name to save a copy.",TextWrapping=TextWrapping.Wrap});
  var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};
  var ok=Btn("Save",()=>{if(input.Text.Trim()!="")Commit();});ok.IsDefault=true;
  bar.Children.Add(Btn("Cancel",()=>dialog.Close()));bar.Children.Add(ok);panel.Children.Add(bar);
  panel.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};
  OpenPane("query",()=>dialog,true);
  void Commit(){
  string name=input.Text.Trim();
  if(saved.ContainsKey(name)&&MessageBox.Show(Window.GetWindow(panel)??w,"Replace saved query “"+name+"”?","DDO Strongbox",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  try{Store(name,query);current=name;Get<TextBlock>("Current").Text=name;dialog.Close();}
  catch(Exception ex){MessageBox.Show(w,ex.Message,"Could not save");}
  }
 }
}
