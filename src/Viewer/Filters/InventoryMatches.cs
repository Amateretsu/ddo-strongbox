// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;

public class ExceptionKey {
 public string Name {get;set;}
 public int? ML {get;set;}
 public string Rank=>ML.HasValue?"ML "+ML:"ML not recorded";
 public bool Matches(Item x)=>Fields.Equal(Name,x.Name)&&ML==x.MinimumLevel;
 internal static bool Exempt(List<ExceptionKey> exceptions,Item item){
  foreach(var key in exceptions)if(key.Matches(item))return true;
  return false;
 }
}

internal sealed class QuickSelection {
 readonly HashSet<string> slots;
 readonly HashSet<Exclusion> categories;
 readonly double? low,high;
 internal QuickSelection(HashSet<string> slots,HashSet<Exclusion> categories,double? low,double? high){
  this.slots=slots;this.categories=categories;this.low=low;this.high=high;
 }
 internal bool Accept(Item item){
  if(low.HasValue&&(!item.MinimumLevel.HasValue||item.MinimumLevel<low||item.MinimumLevel>high))return false;
  return slots.Count+categories.Count==0||categories.Contains(item.Category)||item.EquipsTo.Any(slots.Contains);
 }
}

internal sealed class InventoryMatches {
 internal readonly List<Item> Visible=new List<Item>();
 internal readonly List<Item> Hidden=new List<Item>();
 internal int FilteredCount {get;private set;}

 // Inputs are borrowed for this synchronous pass. Final rank sorting belongs to the caller.
 internal static InventoryMatches Collect(Item[] ordered,string term,HashSet<Exclusion> hidden,
  List<ExceptionKey> exceptions,Query query,EffectCatalog catalog,QuickSelection quick){
  var result=new InventoryMatches();
  List<Item> exact=null;
  foreach(var x in ordered){
   if(!(quick!=null?query.InScope(x)&&quick.Accept(x):query.Accept(x,catalog)))continue;
   bool excluded=hidden.Contains(x.Category)&&!ExceptionKey.Exempt(exceptions,x);
   if(!excluded)result.FilteredCount++;
   if(term.Length!=0&&x.SearchName.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
   if(excluded){result.Hidden.Add(x);continue;}
   if(term.Length!=0&&Fields.Equal(x.SearchName,term)){
    if(exact==null)exact=new List<Item>();
    exact.Add(x);
   }else result.Visible.Add(x);
  }
  if(exact!=null)result.Visible.InsertRange(0,exact);
  return result;
 }
}
