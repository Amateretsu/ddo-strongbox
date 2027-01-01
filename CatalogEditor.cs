// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class View {
 EffectCatalog library;
 QuestCatalog localCatalog;
 Action refreshEditor;
 void RefreshEffects(){
  library=new EffectCatalog(Path.GetDirectoryName(path));
  library.Build(db.Rows,localCatalog);
  if(library.Error!=null)db.Notes.Add(library.Error);
  lists["Effect"]=library.Names;
  refreshEditor?.Invoke();
 }
 Window CatalogWindow(){
  var host=new DockPanel{Margin=new Thickness(18)};
  var win=new Window{Title="DDO Strongbox — Effect Catalog",Owner=w,Width=1010,Height=700,
   MinWidth=650,MinHeight=480,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   FontSize=14,Background=Theme.Brush("Paper"),Foreground=Theme.Brush("Ink"),Content=host};
  void Top(UIElement element){DockPanel.SetDock(element,Dock.Top);host.Children.Add(element);}
  Top(new TextBlock{Text="Effect Catalog",FontSize=23,FontWeight=FontWeights.SemiBold,Foreground=Theme.Brush("Accent")});
  var summary=Caption("");summary.Margin=new Thickness(0,5,0,12);summary.TextWrapping=TextWrapping.Wrap;Top(summary);
  var bar=new WrapPanel();
  var find=new TextBox{Width=225,Padding=new Thickness(6,4,6,4),Margin=Gap};
  System.Windows.Automation.AutomationProperties.SetName(find,"Find effect or alias");
  var subset=new ComboBox{Width=180,ItemsSource=new[]{"All effects","Unmapped","Local overrides","Owned","Not owned","Trove discoveries","V2 catalog"},SelectedIndex=0,Margin=Gap};
  bar.Children.Add(Caption("Find"));bar.Children.Add(find);bar.Children.Add(subset);
  bar.Children.Add(Btn("Clear",()=>{find.Clear();subset.SelectedIndex=0;}));Top(bar);
  var count=Caption("");Top(count);
  var edit=new StackPanel();
  var card=new Border{Background=Theme.Brush("Card"),Child=edit,Padding=new Thickness(13),Margin=new Thickness(0,10,0,0),CornerRadius=new CornerRadius(7)};
  DockPanel.SetDock(card,Dock.Bottom);host.Children.Add(card);
  var heading=Caption("");heading.TextWrapping=TextWrapping.Wrap;edit.Children.Add(heading);
  var row=new WrapPanel();edit.Children.Add(row);
  var target=new ContentControl();
  var type=new ComboBox{Width=174,Margin=Gap,ItemsSource=new[]{"Automatic"}.Concat(Bonus.Types.Skip(1)).ToArray()};
  row.Children.Add(Caption("Merge into"));row.Children.Add(target);
  row.Children.Add(Caption("Default bonus"));row.Children.Add(type);
  var help=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Theme.Brush("Muted"),Margin=new Thickness(0,1,0,9),
   Text="Merging groups names for search and sorting. Explicit bonus types stay intact. Unmapped includes effects with no known type. Changes apply immediately to this Windows profile."};
  edit.Children.Add(help);
  var actions=new WrapPanel();edit.Children.Add(actions);
  var list=Table("Effect or alias|Name|235","Owned|Owned|78","Bonus types|Types|185","Sources|Origin|160","Search as|Canonical|230");
  host.Children.Add(list);
  string wanted=null;
  var status=Caption("");status.TextWrapping=TextWrapping.Wrap;
  EffectCatalog.Record Selected()=>list.SelectedItem as EffectCatalog.Record;
  void Commit(bool reset){
   var selected=Selected();if(selected==null)return;
   try{
    string alias=reset||Fields.Equal(selected.Name,wanted)?null:wanted;
    library.Change(selected.Name,alias,reset||type.SelectedIndex<=0?null:(string)type.SelectedItem);
    library.Build(db.Rows,localCatalog);
    lists["Effect"]=library.Names;
    Draw();reloadQuest?.Invoke();Update();
    status.Text=reset?"Restored automatic mapping":"Saved locally";
   }catch(Exception ex){MessageBox.Show(Window.GetWindow(host)??w,ex.Message,"Effect catalog");}
  }
  Button save=null,resetButton=null;save=Btn("Save mapping",()=>Commit(false));
  resetButton=Btn("Reset mapping",()=>Commit(true));
  actions.Children.Add(save);actions.Children.Add(resetButton);actions.Children.Add(status);
  void PickRow(){
   var entry=Selected();card.Visibility=entry==null?Visibility.Collapsed:Visibility.Visible;
   status.Text="";
   if(entry==null)return;
   library.Edits.TryGetValue(entry.Name,out var change);
   wanted=change?.Alias??entry.Name;
   heading.Text=entry.Name+"   /   "+entry.Origin;
   var options=new[]{entry.Name}.Concat(library.Names).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   target.Content=new EffectPicker(options,wanted,v=>{wanted=v;status.Text="";},w.Resources);
   type.SelectedIndex=0;
   if(change?.Type!=null)type.SelectedItem=change.Type;
   resetButton.IsEnabled=entry.Local&&library.Error==null;save.IsEnabled=library.Error==null;
  }
  void Update(){
   var before=Selected()?.Name;
   var rows=library.Records;
   string q=find.Text.Trim();
   bool Has(string name)=>name.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
   bool Include(EffectCatalog.Record r){
    switch(subset.SelectedIndex){
     case 1:return r.Unmapped;
     case 2:return r.Local;
     case 3:return r.Owned>0;
     case 4:return r.Owned==0;
     case 5:return r.Origin.Contains("Trove");
     case 6:return r.Origin.Contains("V2");
     default:return true;
    }
   }
   var records=rows.Where(r=>Include(r)&&(Has(r.Name)||Has(r.Canonical)))
    .OrderBy(r=>Fields.Equal(r.Name,q)?0:r.Name.StartsWith(q,StringComparison.OrdinalIgnoreCase)?1:2).ToList();
   summary.Text=library.Error??($"{library.Names.Length:N0} searchable effects   /   {rows.Count(r=>r.Unmapped):N0} unmapped labels   /   {library.Edits.Count} local overrides"+
    (localCatalog?.Definitions==null?"   /   Run the updated converter to add V2 effects.":""));
   count.Text=$"{records.Count:N0} labels   /   Owned counts include hidden items and socketed augments.";
   list.ItemsSource=records;
   list.SelectedItem=records.FirstOrDefault(r=>r.Name==before)??records.FirstOrDefault();
   if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
   PickRow();
  }
  list.SelectionChanged+=(s,e)=>PickRow();
  find.TextChanged+=(s,e)=>Update();subset.SelectionChanged+=(s,e)=>Update();
  win.Closed+=(s,e)=>refreshEditor=null;
  refreshEditor=Update;Update();
  host.Loaded+=(s,e)=>find.Focus();
  return win;
 }
}
