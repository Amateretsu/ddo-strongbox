// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

public sealed class QuestCatalog {
 public int Version {get;set;}
 public List<Entry> Items {get;set;}
 public Dictionary<string,string> Definitions {get;set;}
 public class Modifier {
  public string Key,Target,Bonus,Rank;
  public bool FromDefinition;
 }
 public class Entry {
  public List<Modifier> Effects {get;set;}
  public string Pack {get;set;}
  public string Quest {get;set;}
  public string Name {get;set;}
  public string Kind {get;set;}
  public int ML {get;set;}
  public string Source {get;set;}
  public string Icon {get;set;}
  public bool Other {get;set;}
 }
 public static string DefaultFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VaultTrove","catalog.json");
 public static string Images(string file)=>Path.Combine(Path.GetDirectoryName(file),"catalog-images");
 const int Limit=64*1024*1024;
 static JavaScriptSerializer Serializer()=>new JavaScriptSerializer{MaxJsonLength=Limit,RecursionLimit=12};
 public static QuestCatalog Read(string file){
  using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
  using(var reader=new StreamReader(stream)){
   if(stream.Length>Limit)throw new InvalidDataException("Catalog exceeds 64 MB.");
   var catalog=Serializer().Deserialize<QuestCatalog>(reader.ReadToEnd());
   if(catalog?.Version!=1||catalog.Items==null||catalog.Items.Count==0||
    catalog.Items.Any(i=>i==null||string.IsNullOrWhiteSpace(i.Name)||i.ML<0||i.Kind==null||
     i.Source==null||string.IsNullOrWhiteSpace(i.Quest)))
    throw new InvalidDataException("Unrecognized or incomplete DDO Strongbox catalog.");
   return catalog;
  }
 }
 public void Save(string file){
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(temp,Serializer().Serialize(this));
   Read(temp);
   if(File.Exists(file))File.Replace(temp,file,null);
   else File.Move(temp,file);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
