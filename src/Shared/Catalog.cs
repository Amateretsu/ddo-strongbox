// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

public sealed class QuestCatalog {
 public int Version {get;set;}
 public List<Entry> Items {get;set;}
 public List<Location> Locations {get;set;}
 public sealed class Location {
  public string Label {get;set;}
  public string Pack {get;set;}
 }
 public Dictionary<string,string> Definitions {get;set;}
 public class Modifier {
  public string Key,Target,Bonus,Rank;
  public bool FromDefinition;
 }
 public class Entry {
  public List<Modifier> Effects {get;set;}
  public string Pack {get;set;}
  public string Quest {get;set;}
  public string[] AdditionalQuests {get;set;}
  public string Name {get;set;}
  public string Kind {get;set;}
  public int ML {get;set;}=-1; // Missing levels must fail validation. Zero is valid.
  public string Source {get;set;}
  public string Icon {get;set;}
  public bool Other {get;set;}
 }
 public static string DefaultFile=>Path.Combine(LocalFiles.ProfileFolder,"catalog.json");
 public static string Images(string file)=>Path.Combine(Path.GetDirectoryName(file),"catalog-images");
 const int Limit=64*1024*1024;
 static JavaScriptSerializer Serializer()=>new JavaScriptSerializer{MaxJsonLength=Limit,RecursionLimit=12};
 public static QuestCatalog Read(string file)=>Read(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete));
 internal static QuestCatalog Read(Stream stream){
  using(var reader=new StreamReader(stream)){
   if(stream.Length>Limit)throw new InvalidDataException("Catalog exceeds 64 MB.");
   var catalog=Serializer().Deserialize<QuestCatalog>(reader.ReadToEnd());
   if(catalog?.Version!=1||catalog.Items==null||catalog.Items.Count==0||
    catalog.Locations?.Any(l=>string.IsNullOrWhiteSpace(l?.Label))==true||
    catalog.Items.Any(i=>i==null||string.IsNullOrWhiteSpace(i.Name)||i.ML<0||i.Kind==null||
     i.Source==null||string.IsNullOrWhiteSpace(i.Quest)))
    throw new InvalidDataException("Unrecognized or incomplete DDO Strongbox catalog.");
   return catalog;
  }
 }
 public void Save(string file){
  LocalFiles.WriteText(file,Serializer().Serialize(this),temp=>Read(temp));
 }
}
