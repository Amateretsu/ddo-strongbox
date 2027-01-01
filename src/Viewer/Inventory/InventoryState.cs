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
  internal InventoryState(Cache cache,string catalogFile,string profile,string appDirectory=null,Func<Stream> preload=null,string source=BuiltIn){
   db=cache;
   var r=db.Rows;
   ordered=r.OrderBy(x=>x.Name).ThenBy(x=>x.MinimumLevel).ToArray();
   foreach(var item in ordered)item.SearchName=NormalName(item.Name);
   if(catalogFile==QuestCatalog.DefaultFile&&appDirectory==null){
    appDirectory=AppDomain.CurrentDomain.BaseDirectory;
    preload=()=>typeof(View).Assembly.GetManifestResourceStream("Strongbox.Catalog.json");
   }
   IndexLoot(catalogFile,appDirectory,preload,source);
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
  void IndexLoot(string catalogFile,string appDirectory,Func<Stream> preload,string source){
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
   // Promote the user's choice, retaining the default order for recovery.
   foreach(var choice in CatalogChoices.OrderByDescending(c=>c==source)){
    if(choice==BuiltIn){
     TryLoad("Preloaded",()=>{
      var stream=preload?.Invoke();
      return stream==null?null:QuestCatalog.Read(stream);
     });
    }else if(choice==Converted){
     if(source==Converted||File.Exists(catalogFile))TryLoad("Local",()=>QuestCatalog.Read(catalogFile));
    }else if(appDirectory!=null){
     string folder=Path.Combine(appDirectory,"DDOBuilderV2");
     if(!Directory.Exists(folder)&&File.Exists(Path.Combine(appDirectory,"DDOBuilder.exe")))
      folder=appDirectory;
     if(source==Automatic||Directory.Exists(folder))TryLoad("DDOBuilderV2",()=>BuilderCatalog.ConvertFolder(folder,null));
    }
    if(localCatalog!=null)break;
   }
   if(localCatalog==null){
    catalogStatus=(failed?"Could not load catalog. ":"No catalog. ")+
     "Run DDO-Strongbox-Catalog-Converter.exe, then click Refresh in Inventory.";
    return;
   }
   var version=origin=="Preloaded"?Release.Version:"format v"+localCatalog.Version;
   int count=localCatalog.Items.Count;
   catalogStatus=$"{origin} catalog   /   {version}   /   {count:N0} {(count==1?"item":"items")}   /   All cached characters and banks";
   if(failed)catalogStatus+="   /   Check Cache Coverage for import warnings";
   MatchDrops();
  }
  void MatchDrops(){
   var byName=db.Rows.ToLookup(x=>x.Name,StringComparer.OrdinalIgnoreCase);
   var locations=new Dictionary<string,QuestCatalog.Location>(StringComparer.OrdinalIgnoreCase);
   if(localCatalog.Locations!=null)
    foreach(var location in localCatalog.Locations)locations[location.Label]=location;
   // Older converted files only identify quests through primary item records.
   foreach(var entry in localCatalog.Items)
    if(!entry.Other&&!locations.ContainsKey(entry.Quest))
     locations[entry.Quest]=new QuestCatalog.Location{Label=entry.Quest,Pack=entry.Pack};
   void AddDrop(Drop drop){
    drops.Add(drop);
    foreach(var item in drop.Exact){
     if(drop.Quest!="Unknown source")item.Quests.Add(drop.GroupName);
     if(drop.Pack!=null)item.Packs.Add(drop.Pack);
    }
   }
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
    }
    d.ItemKey=NormalName(d.Name);d.QuestKey=NormalName(d.Quest);
    var review=ReviewCopies(d.Exact,out _);
    d.Review=review==ReviewKind.TradeOff?"Trade-off":review==ReviewKind.Compare?"Compare":"";
    AddDrop(d);
    if(entry.AdditionalQuests==null&&entry.Source.IndexOf(';')<0)continue;
    var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase){entry.Quest};
    // Reviewed references use complete location labels. Never parse narrative
    // text as a quest name or infer a pack from the primary source.
    if(entry.AdditionalQuests!=null){
     foreach(var label in entry.AdditionalQuests)
      if(label!=null&&locations.TryGetValue(label,out var target)&&seen.Add(target.Label))
       AddDrop(d.At(target));
    }
    foreach(var part in entry.Source.Split(';').Skip(1)){
     var location=BuilderCatalog.Match(locations,part.Trim());
     if(location==null||!seen.Add(location.Label))continue;
     AddDrop(d.At(location));
    }
   }
  }
 }

 public class Drop : QuestCatalog.Entry {
  internal bool Secondary;
  internal Drop At(QuestCatalog.Location location){
   var copy=(Drop)MemberwiseClone();
   copy.Secondary=true;copy.Other=false;
   copy.Quest=location.Label;copy.QuestKey=NormalName(location.Label);
   copy.Pack=string.IsNullOrWhiteSpace(location.Pack)?null:location.Pack;
   return copy;
  }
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
