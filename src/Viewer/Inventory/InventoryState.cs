// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

partial class View {
 // Build all derived data without publishing aliases or touching live controls.
 sealed class InventoryState {
  internal Cache db;
  internal EffectCatalog library;
  internal QuestCatalog localCatalog;
  internal List<Drop> drops=new List<Drop>();
  internal string catalogStatus;
  internal DateTime cacheRead;
  internal Dictionary<string,string[]> lists=new Dictionary<string,string[]>();
  internal Item[] ordered;
  internal InventoryState(){}
  internal InventoryState(Cache cache,string catalogFile,string profile,string appDirectory=null,Func<Stream> preload=null){
   db=cache;
   var r=db.Rows;
   ordered=r.OrderBy(x=>x.Name).ThenBy(x=>x.MinimumLevel).ToArray();
   foreach(var item in ordered)item.SearchName=NormalName(item.Name);
   if(catalogFile==QuestCatalog.DefaultFile&&appDirectory==null){
    appDirectory=AppDomain.CurrentDomain.BaseDirectory;
    preload=()=>typeof(View).Assembly.GetManifestResourceStream("Strongbox.Catalog.json");
   }
   IndexLoot(catalogFile,appDirectory,preload);
   library=new EffectCatalog(profile);
   library.Build(r,localCatalog);
   if(library.Error!=null)db.Notes.Add(library.Error);
   lists["Effect"]=library.Names;
   foreach(string key in Fields.Names){
    if(key=="Effect")continue;
    var options=r.SelectMany(x=>Fields.Values(x,key));
    if(key=="Expansion / pack")options=drops.Select(d=>d.Pack);
    if(key=="Quest / source")options=drops.Where(d=>d.Quest!="Unknown source").Select(d=>d.GroupName);
    lists[key]=options.Where(t=>!string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t=>t,StringComparer.OrdinalIgnoreCase).ToArray();
   }
   cacheRead=DateTime.Now;
  }
  void IndexLoot(string catalogFile,string appDirectory,Func<Stream> preload){
   string origin=null;
   bool failed=false;
   void TryLoad(string label,Func<QuestCatalog> load){
    try{
     localCatalog=load();
     if(localCatalog!=null)origin=label;
    }catch(Exception ex){
     failed=true;
     db.Notes.Add("Could not load "+label+" catalog. "+ex.Message);
    }
   }
   if(preload!=null)TryLoad("Preloaded",()=>{
    var stream=preload();
    return stream==null?null:QuestCatalog.Read(stream);
   });
   if(localCatalog==null&&File.Exists(catalogFile))
    TryLoad("Local",()=>QuestCatalog.Read(catalogFile));
   if(localCatalog==null&&appDirectory!=null){
    string folder=Path.Combine(appDirectory,"DDOBuilderV2");
    if(!Directory.Exists(folder)&&File.Exists(Path.Combine(appDirectory,"DDOBuilder.exe")))
     folder=appDirectory;
    if(Directory.Exists(folder))TryLoad("DDOBuilderV2",()=>BuilderCatalog.ConvertFolder(folder,null));
   }
   if(localCatalog==null){
    catalogStatus=(failed?"Could not load catalog. ":"No catalog. ")+
     "Run DDO-Strongbox-Catalog-Converter.exe, then click Refresh in Inventory.";
    return;
   }
   var byName=db.Rows.ToLookup(x=>x.Name,StringComparer.OrdinalIgnoreCase);
   var ambiguous=new HashSet<Item>();
   foreach(var entry in localCatalog.Items){
    var d=new Drop{Name=entry.Name,Icon=entry.Icon,Kind=entry.Kind,Source=entry.Source,Pack=entry.Pack,Quest=entry.Quest,ML=entry.ML,Other=entry.Other};
    var items=byName[d.Name];
    d.Exact=items.Where(x=>x.MinimumLevel==d.ML).OrderByDescending(Power).ThenByDescending(x=>x.Reaper.Length).ToList();
    d.Possible=items.Where(x=>!x.MinimumLevel.HasValue).ToList();
    foreach(var x in d.Exact){
     if(d.Icon!=null&&!ambiguous.Contains(x)){
      if(x.LocalIcon!=null&&x.LocalIcon!=d.Icon){x.LocalIcon=null;ambiguous.Add(x);}
      else x.LocalIcon=d.Icon;
     }
     if(d.Quest!="Unknown source")x.Quests.Add(d.GroupName);
     if(d.Pack!=null)x.Packs.Add(d.Pack);
    }
    d.ItemKey=NormalName(d.Name);d.QuestKey=NormalName(d.Quest);
    var review=ReviewCopies(d.Exact,out _);
    d.Review=review==ReviewKind.TradeOff?"Trade-off":review==ReviewKind.Compare?"Compare":"";
    drops.Add(d);
   }
   catalogStatus=$"{origin} catalog   /   {drops.Count:N0} items   /   All cached characters and banks";
   if(failed)catalogStatus+="   /   Check Cache Coverage for import warnings";
  }
 }

 public class Drop : QuestCatalog.Entry {
  internal string ItemKey,QuestKey;
  public string GroupName=>Other?"Other / "+Quest:Quest;
  public string PackLabel=>Pack??"Unassigned";
  public List<Item> Exact,Possible;
  public string Status=>Exact.Count>0?Exact.Count+" cached"+(Possible.Count>0?" + ?":""):Possible.Count>0?"Possible":"Not cached";
  public string Best=>Exact.Any(x=>Power(x)>0)?"+"+Exact.Max(Power):"";
  public string Reaper=>string.Join(" / ",Exact.Where(x=>x.Reaper!="").GroupBy(x=>x.ReaperKey).Select(g=>g.First().Reaper));
  public string Review {get;set;}
 }
}
