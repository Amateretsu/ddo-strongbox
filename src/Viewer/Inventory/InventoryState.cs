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
  internal InventoryState(Cache cache,string catalogFile,string profile){
   db=cache;
   var r=db.Rows;
   ordered=r.OrderBy(x=>x.Name).ThenBy(x=>x.MinimumLevel).ToArray();
   foreach(var item in ordered)item.SearchName=NormalName(item.Name);
   IndexLoot(catalogFile);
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
  void IndexLoot(string catalogFile){
   QuestCatalog catalog;
   try{
    if(!File.Exists(catalogFile)){
     catalogStatus="No catalog. Run DDO-Strongbox-Catalog-Converter.exe, then click Refresh in Inventory.";
     return;
    }
    localCatalog=catalog=QuestCatalog.Read(catalogFile);
   }catch(Exception ex){
    catalogStatus="Could not load the local catalog. Run the converter again, then refresh.";
    db.Notes.Add(catalogStatus+" "+ex.Message);return;
   }
   var byName=db.Rows.ToLookup(x=>x.Name,StringComparer.OrdinalIgnoreCase);
   var ambiguous=new HashSet<Item>();
   foreach(var entry in catalog.Items){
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
   catalogStatus=$"Local catalog   /   {drops.Count:N0} items   /   All cached characters and banks";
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
