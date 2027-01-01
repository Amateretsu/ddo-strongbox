// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public class Fields {
 public static string[] Names={"Character","Storage","Tab","Bag","Expansion / pack","Quest / source","Minimum level","Effect","Set bonus","Mythic boost","Reaper bonus","Equipment slot","Item type","Item name","Binding","Augment","Socket","Quantity","Server / account"};
 // Retain the original fields for reading legacy saved queries only.
 public static readonly string[] Builder=Names.Except(new[]{"Tab","Bag","Storage","Quantity","Server / account"}).ToArray();
 public static IEnumerable<string> Values(Item x,string field){
  switch(field){
   case "Character":return new[]{x.Owner};
   case "Storage":return new[]{x.Location};
   case "Expansion / pack":return x.Packs;
   case "Quest / source":return x.Quests;
   case "Tab":return new[]{x.TabName};
   case "Bag":return new[]{x.BagName};
   case "Set bonus":return x.Sets;
   case "Reaper bonus":return x.Names.Where(Item.IsReaper);
   case "Equipment slot":return x.EquipsTo;
   case "Item type":return new[]{x.ItemType,x.ItemSubType};
   case "Item name":return new[]{x.Name};
   case "Binding":return new[]{x.Binding?.Replace("BoundTo","Bound to ")};
   case "Socket":return x.AugmentSlots.Select(s=>s.Name);
   case "Augment":return x.Gems;
   case "Server / account":return new[]{x.World};
   default:return new string[0];
  }
 }
 public static bool Equal(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
 public static bool Compare(int n,string op,int target){
  switch(op){
   case "at least":return n>=target;
   case "at most":return n<=target;
   case "above":return n>target;
   case "below":return n<target;
   case "is":return n==target;
   case "is not":return n!=target;
   default:return false;
  }
 }
}

public class Query {
 public string World {get;set;}
 public string AccountKey {get;set;}
 public string Owner {get;set;}
 public string Place {get;set;}
 public bool Gems {get;set;}=true;
 public Rule Root {get;set;}=Rule.Group(false);
 internal void SelectAccount(string label,Cache cache){
  if(World==label)return;
  World=label;
  AccountKey=cache.KeyForLabel(label);
 }
 internal void ResolveAccounts(Cache cache){
  World=cache.LabelForKey(World,AccountKey);
  foreach(var rule in Root.AccountRules())rule.ResolveAccount(cache);
 }
 IEnumerable<Rule> LegacyRules()=>Root.AccountRules().Where(r=>!r.NoValue&&r.AccountKey==null);
 internal string[] LegacyLabels(){
  var labels=LegacyRules().Select(r=>r.Value).ToList();
  if(World!=null&&AccountKey==null)labels.Add(World);
  return labels.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 }
 internal void ConfirmAccount(string label,string key){
  if(Fields.Equal(World,label)&&AccountKey==null)AccountKey=key;
  foreach(var rule in LegacyRules().Where(r=>Fields.Equal(r.Value,label)))rule.AccountKey=key;
 }
 public bool InScope(Item x)=> (AccountKey!=null?AccountKey==x.AccountKey:World==null||World==x.World)&&(Owner==null||Owner==x.Owner)&&(Place==null||Place==x.Location);
 internal bool Accept(Item x,EffectCatalog catalog)=>InScope(x)&&Root.Accept(x,Gems,catalog);
}
public class Rule {
 public List<Rule> Children {get;set;}
 public bool Any {get;set;}
 public string Field {get;set;}
 public string Op {get;set;}
 public string Value {get;set;}
 public string BonusType {get;set;}
 public string AccountKey {get;set;}
 internal void SelectValue(string value,Cache cache){
  Value=value;
  if(Field=="Server / account")AccountKey=cache.KeyForLabel(value);
 }
 internal void ResolveAccount(Cache cache){
  // Presence operators hide their values. Never restore an unconfirmed ordinal.
  if(AccountKey!=null)Value=cache.LabelForKey(Value,AccountKey);
  else if(NoValue)Value="";
 }
 public IEnumerable<Rule> AccountRules(){
  if(Children==null){
   if(Field=="Server / account")yield return this;
  }else foreach(var child in Children)foreach(var r in child.AccountRules())yield return r;
 }
 public bool WellFormed(){
  if(Children!=null)return Field==null&&Children.All(c=>c!=null&&c.WellFormed());
  if(!Fields.Names.Contains(Field)||!Ops().Contains(Op)||Effect&&!Bonus.Types.Contains(BonusType))return false;
  if(NoValue)return true;
  if(string.IsNullOrWhiteSpace(Value))return false;
  if(Numeric)return int.TryParse(Value,out int n)&&n>=0;
  return !NeedsRank||int.TryParse(Amount,out int a)&&a>=0;
 }
 public void Upgrade(){
  if(Children!=null){foreach(var c in Children)c.Upgrade();return;}
  if(Field=="Equipment slot"&&Fields.Equal(Value,"Armor"))Value="Chest";
  if(Field=="Server / account")Value=Value?.Replace(" \u00b7 "," / ");
  if(Effect||Field=="Augment"||Field=="Set bonus"||Field=="Socket"||Field=="Reaper bonus")Value=GameText.Label(Value);
  if(!Effect||BonusType!=null)return;
  string old=Value??"";
  var b=Bonus.Read(old,Regex.IsMatch(old,@"^(Diamond|Topaz|Ruby|Sapphire) of "));
  Value=b.Label;BonusType=b.Type;
 }
 public string Amount {get;set;}
 public static Rule Group(bool any,params Rule[] children)=>new Rule{Any=any,Children=children.ToList()};
 internal void ChangeField(string field){
  Field=field;
  AccountKey=null;
  BonusType="All";
  Value="";
  Amount=null;
  Op=Ops()[0];
 }
 public static Rule Make(string f,string v="",string op=null,string num=null,string type="All"){
  var r=new Rule{Field=f,Value=v,Amount=num,BonusType=type};r.Op=op??r.Ops()[0];return r;
 }
 [ScriptIgnore] public bool Numeric=>Field=="Minimum level"||Field=="Quantity"||Field=="Mythic boost";
 [ScriptIgnore] public bool Effect=>Field=="Effect";
 [ScriptIgnore] public bool NoValue=>Op=="is present"||Op=="is missing"||Op=="+1 / +2"||Op=="+3 / +4";
 [ScriptIgnore] public bool NeedsRank=>Effect&&!NoValue&&Op!="any rank"&&Op!="absent";
 public string[] Ops(){
  string[] presence={"is present","is missing"};
  string[] comparison={"is","at least","at most","above","below"};
  if(Effect)return new[]{"any rank","absent","is","is not","below","at most","above","at least"};
  if(Field=="Mythic boost")return new[]{"+1 / +2","+3 / +4"}.Concat(comparison).Concat(presence).ToArray();
  if(Numeric)return comparison.Concat(new[]{"is not"}).Concat(presence).ToArray();
  return new[]{"is","is not"}.Concat(presence).ToArray();
 }
 [ScriptIgnore] public bool Active{
  get{
   if(Children==null)return true;
   foreach(var child in Children)if(child.Active)return true;
   return false;
  }
 }
 internal bool Valid(Dictionary<string,string[]> lists,EffectCatalog catalog){
  if(Children!=null)return Children.All(c=>c.Valid(lists,catalog));
  if(!Fields.Names.Contains(Field)||!Ops().Contains(Op))return false;
  if(Effect&&!Bonus.Types.Contains(BonusType))return false;
  if(NoValue)return true;
  if(Numeric)return int.TryParse(Value,out int n)&&n>=0;
  return lists[Field].Any(s=>Fields.Equal(s,Effect?catalog.Canonical(Value):Value))&&(!NeedsRank||(int.TryParse(Amount,out int a)&&a>=0));
 }
 internal bool Match(Bonus b,EffectCatalog catalog)=>Fields.Equal(catalog.Canonical(Value),b.Label)&&(BonusType=="All"||b.Type==BonusType)&&(!NeedsRank||b.Value.HasValue&&Fields.Compare(b.Value.Value,Op,int.Parse(Amount)));
 public IEnumerable<Rule> PositiveEffects(){
  if(Children==null){if(Effect&&Op!="absent")yield return this;yield break;}
  foreach(var c in Children)foreach(var e in c.PositiveEffects())yield return e;
 }
 bool MatchesAny(Bonus[] bonuses,EffectCatalog catalog){
  foreach(var b in bonuses)if(Match(b,catalog))return true;
  return false;
 }
 internal bool Accept(Item x,bool gems,EffectCatalog catalog){
  if(Children!=null){
   bool anyActive=false;
   foreach(var r in Children){
    if(!r.Active)continue;
    anyActive=true;
    if(r.Accept(x,gems,catalog)==Any)return Any;
   }
   return !anyActive||!Any;
  }
  if(Effect){

   bool found=MatchesAny(x.Built,catalog)||(gems&&MatchesAny(x.Slotted,catalog));
   return Op=="absent"?!found:found;
  }
  if(Numeric){
   if(Field=="Mythic boost"){
    if(Op=="+1 / +2")return x.Boosts.Any(n=>n==1||n==2);
    if(Op=="+3 / +4")return x.Boosts.Any(n=>n==3||n==4);
    if(NoValue)return (x.Boosts.Length>0)==(Op=="is present");
    return x.Boosts.Any(n=>Fields.Compare(n,Op,int.Parse(Value)));
   }
   int? number=Field=="Minimum level"?x.MinimumLevel:x.Quantity;
   if(NoValue)return number.HasValue==(Op=="is present");
   return number.HasValue&&Fields.Compare(number.Value,Op,int.Parse(Value));
  }
  var values=Fields.Values(x,Field).Where(s=>!string.IsNullOrEmpty(s));
  if(NoValue)return values.Any()==(Op=="is present");
  if(Field=="Expansion / pack"&&!values.Any())return false;
  bool match=Field=="Server / account"&&AccountKey!=null?AccountKey==x.AccountKey:values.Any(s=>Fields.Equal(s,Value));
  return Op=="is not"?!match:match;
 }
}
