// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class View {
 InventoryState inventoryState=new InventoryState();
 Cache db=>inventoryState.db;
 EffectCatalog library=>inventoryState.library;
 QuestCatalog localCatalog=>inventoryState.localCatalog;
 List<Drop> drops=>inventoryState.drops;
 string catalogStatus=>inventoryState.catalogStatus;
 DateTime cacheRead=>inventoryState.cacheRead;
 Dictionary<string,string[]> lists=>inventoryState.lists;

 bool refreshing;
 async Task Refresh(){
  if(refreshing)return;
  refreshing=true;
  w.IsEnabled=false;
  Get<TextBlock>("Status").Text="Reading Trove…";
  try{
   var next=await ReadInventory(QuestCatalog.DefaultFile,profileFolder,prefs.CatalogSource);
   CommitInventory(next);
  }catch(Exception e){
   Get<Button>("Notes").IsEnabled=db!=null;
   Get<TextBlock>("Status").Text=db==null?"Could not refresh":"Refresh failed. Showing "+cacheRead.ToString("HH:mm")+" inventory.";
   MessageBox.Show(w,e.Message,"DDO Strongbox");
  }finally{refreshing=false;w.IsEnabled=true;}
 }
 static Task<InventoryState> ReadInventory(string catalogFile,string profile,string source=BuiltIn)=>Task.Run(()=>
  new InventoryState(new Cache(),catalogFile,profile,source:source));

 void Load(Cache cache,string catalogFile=null){
  CommitInventory(new InventoryState(cache,catalogFile??QuestCatalog.DefaultFile,profileFolder,source:prefs.CatalogSource));
 }
 void CommitInventory(InventoryState next){
  var cache=next.db;
  if(db?.Rows.Count>0&&cache.Rows.Count==0&&cache.ReadErrors)
   throw new InvalidDataException("No usable records were read. The previous inventory is still displayed.\n"+
    string.Join("\n",cache.Notes.Take(5)));
  var previous=inventoryState;
  var previousQuery=query;
  var updated=Copy(query);
  ResolveAccounts(updated,cache);
  var low=minML?.Value;var high=maxML?.Value;
  try{
   Present(next,updated);
  }catch{
   inventoryState=previous;query=previousQuery;
   EffectCatalog.Activate(library);
   if(db!=null)Present(previous,previousQuery,low,high);
   else{grid.ItemsSource=null;Get<Button>("Notes").IsEnabled=false;}
   throw;
  }finally{busy=false;adjusting=false;}
 }
 void Present(InventoryState state,Query activeQuery,double? low=null,double? high=null){
  busy=true;inventoryState=state;
  EffectCatalog.Activate(library);
  imageCache.Clear();
  Get<Button>("Notes").IsEnabled=true;
  ExclusionCounts(db.Rows);
  bool setup=db.NeedsSetup;
  Get<TextBlock>("TroveSetup").Visibility=setup?Visibility.Visible:Visibility.Collapsed;
  Get<TextBlock>("Status").Text=setup?"No Trove inventory yet.":string.Join(", ",db.Rows.Select(x=>x.World.Split('/')[0].Trim()).Distinct())+"    /    "+db.CharacterCount+" characters    /    Read "+cacheRead.ToString("HH:mm");
  Dividers(Get<TextBlock>("Status"),true);
  Get<Button>("Notes").Content=db.Notes.Count==0?"Cache info":"⚠  "+db.Notes.Count;
  SetupQuick();
  if(low.HasValue&&high.HasValue){
   adjusting=true;minML.Value=low.Value;maxML.Value=high.Value;adjusting=false;QuickLabels();
  }
  Apply(activeQuery,current);
  ReloadComparisons();refreshEditor?.Invoke();reloadCoverage?.Invoke();
  reloadCollector?.Invoke();
  refreshCatalogStatus?.Invoke();
 }
}
