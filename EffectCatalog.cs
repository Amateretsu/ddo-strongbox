// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Preserve the original names for display and reversible, per-user edits.
internal sealed class EffectCatalog {
 internal class Override {
  public string Name {get;set;}
  public string Alias {get;set;}
  public string Type {get;set;}
 }
 internal class Record {
  public string Name {get;set;}
  public string Canonical {get;set;}
  public string Types {get;set;}
  public string Origin {get;set;}
  public int Owned {get;set;}
  public bool Unmapped,Local;
 }
 static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
 internal readonly Dictionary<string,Override> Edits=new Dictionary<string,Override>(CI);
 internal readonly List<Record> Records=new List<Record>();
 internal string[] Names;
 internal string Error;
 readonly string file;
 static Dictionary<string,string> aliases=new Dictionary<string,string>(CI);
 internal static string Canonical(string name)=>name!=null&&aliases.TryGetValue(name,out var value)?value:name;
 internal static HashSet<string> AliasMatches(string term)=>new HashSet<string>(
  aliases.Where(pair=>pair.Key.Replace('’','\'').IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).Select(pair=>pair.Value),CI);
 static Dictionary<string,string> Resolve(Dictionary<string,Override> edits){
  var result=new Dictionary<string,string>(CI);
  foreach(var key in edits.Keys){
   string name=key;
   var seen=new HashSet<string>(CI);
   while(edits.TryGetValue(name,out var change)&&!string.IsNullOrEmpty(change.Alias)){
    if(!seen.Add(name))throw new InvalidDataException("This merge would create a circular alias.");
    name=change.Alias;
   }
   result[key]=name;
  }
  return result;
 }
 internal EffectCatalog(string folder){
  file=Path.Combine(folder,"effect-overrides.json");
  try{
   if(File.Exists(file)){
    foreach(var entry in new JavaScriptSerializer().Deserialize<Override[]>(File.ReadAllText(file))){
     if(string.IsNullOrWhiteSpace(entry.Name)||(!string.IsNullOrEmpty(entry.Type)&&!Bonus.Types.Skip(1).Contains(entry.Type)))
      throw new InvalidDataException("Invalid mapping.");
     Edits.Add(entry.Name,entry);
    }
    Resolve(Edits);
   }
  }catch(Exception ex){Edits.Clear();Error="Unable to read effect-overrides.json. File preserved. "+ex.Message;}
 }
 internal void Change(string name,string alias,string type){
  if(Error!=null)throw new InvalidDataException(Error);
  var next=new Dictionary<string,Override>(Edits,CI);
  if(string.IsNullOrEmpty(type)&&string.IsNullOrEmpty(alias))next.Remove(name);
  else next[name]=new Override{Name=name,Alias=alias,Type=type};
  Resolve(next);
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(next.Values.OrderBy(x=>x.Name).ToArray()));
   if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
  Edits.Clear();foreach(var pair in next)Edits.Add(pair.Key,pair.Value);
 }
 static readonly Regex SplitWords=new Regex(@"(?<=[a-zA-Z])(?=[0-9]+$)|(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])");
 static string Title(string key,string target){
  if(string.IsNullOrWhiteSpace(key))return null;
  switch(key){
   case "FortitudeSave":return "Fortitude";
   case "ReflexSave":return "Reflex";
   case "WillSave":return "Will";
   case "SpellSave":return "Spell Saves";
   case "ArmorPiercing":return "Armor-Piercing";
   case "NaturalArmor":return "Natural Armor Bonus";
   case "Crown of Summer:":return "Crown of Summer";
   case "AbilityBonus":case "SkillBonus":return target;
   case "SchoolFocusNumber":return string.IsNullOrEmpty(target)?null:target+" Focus";
   case "Absorption":case "EnergyResistance":
    if(string.IsNullOrEmpty(target))return null;
    if(target=="Lawful")target="Law";
    if(key=="Absorption"&&target=="Electric")target="Electricity";
    return target+(key=="Absorption"?" Absorption":" Resistance");
   case "WeaponEnchantment":case "ShieldEnchantment":case "ArmorEnchantment":return "Weapon / armor bonus";
   case "WizardryNumber":return "Wizardry";
   case "ParryingNumber":return "Parrying";
   case "SpellFocusNumber":return "Spell Focus";
   case "Exceptional Nimble Skills":case "Insightful Nimble Skills":case "Quality Nimble Skills":return key+" Bonus";
   default:return SplitWords.Replace(GameText.Label(key)," ");
  }
 }
 readonly Dictionary<string,Bonus> templates=new Dictionary<string,Bonus>(CI);
 Bonus FromV2(string key,string target,string type,string rank){
  string title=Title(key,target);
  if(string.IsNullOrWhiteSpace(title))return null;
  if(!templates.TryGetValue(title,out var parsed))templates[title]=parsed=Bonus.Read(title);
  string kind=Bonus.Types.FirstOrDefault(t=>CI.Equals(t,type)&&t!="All"&&t!="Unknown");
  var b=new Bonus{Label=parsed.Label,Type=parsed.Explicit?parsed.Type:kind??parsed.Type,
   Source=title,V2=true,Explicit=parsed.Explicit};
  if(int.TryParse(rank,out int n)&&n>=0)b.Value=n;
  return b;
 }
 string LocalType(string label){
  if(Edits.TryGetValue(label,out var own)&&!string.IsNullOrEmpty(own.Type))return own.Type;
  return Edits.TryGetValue(Canonical(label),out var target)?target.Type:null;
 }
 Bonus Normalize(Bonus raw){
  string name=Canonical(raw.Label);
  var type=raw.Type;
  if(!raw.Explicit){
   var local=LocalType(raw.Label);
   if(!string.IsNullOrEmpty(local))type=local;
   else if(type=="Unknown"&&Bonus.Defaults.TryGetValue(name,out var verified))type=verified;
  }
  return new Bonus{Label=name,Type=type,LocalDefault=!raw.Explicit&&!string.IsNullOrEmpty(LocalType(raw.Label)),Source=raw.Source,Value=raw.Value,V2=raw.V2,Explicit=raw.Explicit};
 }
 internal void Build(List<Item> items,QuestCatalog data){
  aliases=Resolve(Edits);
  Records.Clear();
  var roots=new HashSet<string>(Bonus.Defaults.Keys,CI);
  var discovered=new HashSet<string>(CI);
  var imported=new HashSet<string>(CI);
  var owned=new Dictionary<string,int>(CI);
  var observed=new Dictionary<string,HashSet<string>>(CI);
  void Track(Bonus b){
   if(!observed.TryGetValue(b.Label,out var values))observed[b.Label]=values=new HashSet<string>(CI);
   values.Add(b.Type);
  }
  var definitionTypes=new Dictionary<string,HashSet<string>>(CI);
  foreach(var def in data?.Definitions??new Dictionary<string,string>()){
   var b=FromV2(def.Key,null,def.Value,null);
   if(b==null)continue;
   imported.Add(b.Label);
   var mapped=Normalize(b);
   if(!definitionTypes.TryGetValue(mapped.Label,out var kinds))definitionTypes[mapped.Label]=kinds=new HashSet<string>(CI);
   kinds.Add(mapped.Type);
  }
  var byItem=new Dictionary<string,List<Bonus>>(CI);
  string Key(string name,int ml)=>ml+"|"+name;
  if(data!=null)foreach(var entry in data.Items){
   if(entry.Effects==null)continue;
   var key=Key(entry.Name,entry.ML);
   if(!byItem.TryGetValue(key,out var effects))byItem[key]=effects=new List<Bonus>();
   foreach(var effect in entry.Effects){
    if(effect==null)continue;
    var b=FromV2(effect.Key,effect.Target,effect.Bonus,effect.Rank);
    if(b==null)continue;
    imported.Add(b.Label);
    var mapped=Normalize(b);effects.Add(mapped);Track(mapped);
   }
  }
  foreach(var item in items){
   if(item.OriginalBuilt==null){item.OriginalBuilt=item.Built;item.OriginalSlots=item.Slotted;}
   foreach(var entry in item.OriginalBuilt.Concat(item.OriginalSlots))discovered.Add(entry.Label);
   var built=item.OriginalBuilt.Select(Normalize).ToList();
   item.Slotted=item.OriginalSlots.Select(Normalize).ToArray();
   if(item.MinimumLevel.HasValue&&byItem.TryGetValue(Key(item.Name,item.MinimumLevel.Value),out var candidates)){
    foreach(var family in candidates.GroupBy(b=>b.Label,CI)){
     var trove=built.Where(b=>CI.Equals(b.Label,family.Key)).ToArray();
     if(trove.Length>0){
      foreach(var b in trove.Where(b=>b.Type=="Unknown"&&!b.LocalDefault)){
       var kinds=family.Where(c=>!b.Value.HasValue||!c.Value.HasValue||b.Value==c.Value)
        .Select(c=>c.Type).Distinct(CI).ToArray();
       if(kinds.Length==1&&kinds[0]!="Unknown"){b.Type=kinds[0];b.V2Type=true;}
      }
      continue;
     }
     // Do not treat different occurrences of a type or rank as separate confirmations.
     foreach(var group in family.GroupBy(b=>b.Value)){
      var inferred=group.First();
      if(group.Select(b=>b.Type).Distinct(CI).Count()>1)
       inferred=new Bonus{Label=inferred.Label,Type="Unknown",Source=inferred.Source,Value=group.Key,V2=true};
      built.Add(inferred);
     }
    }
   }
   item.Built=built.ToArray();
   var labels=new HashSet<string>(CI);
   foreach(var b in built.Concat(item.Slotted)){
    Track(b);
    if(labels.Add(b.Label)){owned.TryGetValue(b.Label,out int count);owned[b.Label]=count+1;}
   }
  }
  var all=new HashSet<string>(roots,CI);
  all.UnionWith(discovered);all.UnionWith(imported);all.UnionWith(Edits.Keys);all.UnionWith(aliases.Values);
  foreach(string label in all.OrderBy(s=>s,CI)){
   string canonical=Canonical(label);
   var types=observed.TryGetValue(canonical,out var set)?new HashSet<string>(set,CI):new HashSet<string>(CI);
   if(types.Count==0){
    Bonus.Defaults.TryGetValue(canonical,out var verified);
    if(definitionTypes.TryGetValue(canonical,out var kinds))types.UnionWith(kinds);
    else types.Add(LocalType(label)??verified??"Unknown");
   }
   owned.TryGetValue(canonical,out int count);
   Records.Add(new Record{Name=label,Canonical=canonical,Owned=count,Local=Edits.ContainsKey(label),
    Types=string.Join(", ",types.OrderBy(t=>t)),Unmapped=types.Contains("Unknown"),
    Origin=string.Join(" / ",new[]{roots.Contains(label)?"DDO Strongbox":null,discovered.Contains(label)?"Trove":null,imported.Contains(label)?"V2":null,Edits.ContainsKey(label)?"Local":null}.Where(s=>s!=null))});
  }
  Names=Records.Select(r=>r.Canonical).Distinct(CI).OrderBy(n=>n,CI).ToArray();
 }
}
