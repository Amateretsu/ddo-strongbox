// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Security.Cryptography;
using Location=QuestCatalog.Location;

internal static class BuilderCatalog {
 internal static string Locate(string root){
  foreach(string part in new[]{"","DataFiles",Path.Combine("Output","DataFiles")}){
   string folder=Path.Combine(root,part);
   if(File.Exists(Path.Combine(folder,"Quests.xml"))&&Directory.Exists(Path.Combine(folder,"Items")))return folder;
  }
  throw new InvalidDataException("Select a DDOBuilderV2 folder containing DataFiles, or DataFiles itself. Expected Quests.xml and Items.");
 }
 static XmlElement ReadRoot(string file,string root){
  var options=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=32000000};
  var doc=new XmlDocument{XmlResolver=null};
  using(var input=XmlReader.Create(file,options))doc.Load(input);
  if(doc.DocumentElement?.Name!=root)throw new InvalidDataException("Expected <"+root+">.");
  return doc.DocumentElement;
 }
 static string Field(XmlElement e,string key)=>(e[key]?.InnerText??"").Trim();
 static string Required(XmlElement e,string key){
  var text=Field(e,key);
  if(text.Length==0)throw new InvalidDataException("Missing "+key+" in "+e.Name+".");
  return text;
 }
 static string Kind(XmlElement item){
  foreach(string key in new[]{"Weapon","Armor"}){
   string value=Field(item,key);
   if(value.Length>0)return value;
  }
  var slot=item.SelectSingleNode("EquipmentSlot/*")?.Name;
  return slot=="Helmet"?"Helm":slot??"";
 }

 static Dictionary<string,Location> ReadLocations(string file){
  var result=new Dictionary<string,Location>(StringComparer.OrdinalIgnoreCase);
  foreach(XmlElement q in ReadRoot(file,"Quests").SelectNodes("Quest")){
   string pack=Field(q,"AdventurePack");
   foreach(var name in new[]{Required(q,"Name"),Field(q,"EpicName")}){
    if(name.Length==0)continue;
    if(result.TryGetValue(name,out var prior)&&prior.Pack!=pack)
     throw new InvalidDataException("Conflicting pack assignments for "+name+".");
    result[name]=new Location{Label=name,Pack=pack};
   }
  }
  if(result.Count==0)throw new InvalidDataException("Quests.xml contains no quests.");
  return result;
 }
 // Only the full structured name or a comma-delimited leading name qualifies.
 internal static Location Match(Dictionary<string,Location> locations,string source){
  string part=source;
  while(part.Length>0){
   if(locations.TryGetValue(part,out var found))return found;
   int separator=part.LastIndexOf(',');
   if(separator<0)break;
   part=part.Substring(0,separator).TrimEnd();
  }
  return null;
 }

 // XML icon values are lookup keys only. Never use input data as a file path.
 static Dictionary<string,string> ImageIndex(string folder){
  var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  if(Directory.Exists(folder)){
   foreach(var file in Directory.EnumerateFiles(folder,"*.png",SearchOption.AllDirectories)){
    var key=Path.GetFileNameWithoutExtension(file);
    files[key]=files.ContainsKey(key)?null:file;
   }
  }
  return files;
 }
 static string CopyImage(string file,string target){
  if(file==null||new FileInfo(file).Length>4194304)return null;
  var bytes=File.ReadAllBytes(file);
  if(bytes.Length<24)return null;
  // Some .png files are JPEGs. Preserve true PNG data and normalize mislabeled images.
  if(bytes[0]==255&&bytes[1]==216){
   try{
    using(var input=new MemoryStream(bytes))
    using(var output=new MemoryStream())
    using(var image=System.Drawing.Image.FromStream(input,false,true)){
     if(image.Width>2048||image.Height>2048)return null;
     image.Save(output,System.Drawing.Imaging.ImageFormat.Png);
     bytes=output.ToArray();
    }
   }catch(ArgumentException){return null;}
  }
  if(bytes[0]!=137||bytes[1]!=80||bytes[2]!=78||bytes[3]!=71)return null;
  string key;
  using(var sha=SHA256.Create())key=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
  var dest=Path.Combine(target,key+".png");
  if(File.Exists(dest)&&File.ReadAllBytes(dest).SequenceEqual(bytes))return key;
  LocalFiles.WriteBytes(dest,bytes);
  return key;
 }
 // V2's per-item BonusType can override a generic definition. Never parse DisplayText or Description1.
 static Dictionary<string,string> Definitions(string folder){
  string file=Path.Combine(folder,"ItemBuffs.xml");
  var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  if(!File.Exists(file))return result;
  foreach(XmlElement buff in ReadRoot(file,"Buffs").SelectNodes("Buff")){
   string key=Field(buff,"Type");
   if(key.Length==0)continue;
   var types=buff.SelectNodes("Effect").Cast<XmlElement>().Select(e=>Field(e,"Bonus"))
    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   string type=types.Length==1?types[0]:"";
   if(type=="Not Set"||type=="Stacking"||buff["Ignore"]!=null||buff["Requirements"]!=null)type="";
   if(result.TryGetValue(key,out var previous)&&!string.Equals(previous,type,StringComparison.OrdinalIgnoreCase))type="";
   result[key]=type;
  }
  return result;
 }
 static List<QuestCatalog.Modifier> Modifiers(XmlElement item,Dictionary<string,string> definitions){
  var result=new List<QuestCatalog.Modifier>();
  foreach(XmlElement buff in item.SelectNodes("Buff")){
   string key=Field(buff,"Type"),kind=Field(buff,"BonusType");
   if(key.Length==0||key=="BuffNotFound"||buff["Requirements"]!=null)continue;
   bool fromDefinition=false;
   if(buff["BonusType"]==null&&definitions.TryGetValue(key,out var known)&&known.Length>0){
    kind=known;fromDefinition=true;
   }
   if(kind=="Not Set"||kind=="Stacking")kind="";
   result.Add(new QuestCatalog.Modifier{Key=key,Target=Field(buff,"Item"),Bonus=kind,
    Rank=Field(buff,"Value1"),FromDefinition=fromDefinition});
  }
  return result;
 }

 internal static QuestCatalog ConvertFolder(string root,string output){
  string folder=Locate(root);
  var locations=ReadLocations(Path.Combine(folder,"Quests.xml"));
  var packs=locations.Values.Where(x=>x.Pack.Length>0).Select(x=>x.Pack)
   .Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(x=>x,StringComparer.OrdinalIgnoreCase);
  // In-memory viewer imports do not scan, decode or copy artwork.
  var images=output==null?null:ImageIndex(Path.Combine(folder,"ItemImages"));
  var copied=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var catalog=new QuestCatalog{Version=1,Definitions=Definitions(folder),Items=new List<QuestCatalog.Entry>(),Locations=locations.Values.ToList()};
  foreach(string file in Directory.EnumerateFiles(Path.Combine(folder,"Items"),"*.item").OrderBy(f=>f,StringComparer.OrdinalIgnoreCase)){
   try{
    foreach(XmlElement item in ReadRoot(file,"Items").SelectNodes("Item")){
     var name=Required(item,"Name");
     if(!int.TryParse(Required(item,"MinLevel"),out int level)||level<0)
      throw new InvalidDataException("Invalid MinLevel for "+name);
     string source=Field(item,"DropLocation");
     var primary=source.Split(';')[0].Trim();
     var match=Match(locations,primary);
     string label=primary.Split(',')[0].Trim();
     string pack=match?.Pack;
     if(match==null)packs.TryGetValue(label,out pack);
     string icon=Field(item,"Icon");
     if(images!=null&&!copied.ContainsKey(icon)){
      images.TryGetValue(icon,out string filePath);
      copied[icon]=CopyImage(filePath,QuestCatalog.Images(output));
     }
     catalog.Items.Add(new QuestCatalog.Entry{
      Effects=Modifiers(item,catalog.Definitions),Icon=images==null?null:copied[icon],Name=name,ML=level,Kind=Kind(item),Source=source,Other=match==null,
      Pack=string.IsNullOrWhiteSpace(pack)?null:pack,
      Quest=match?.Label??(label.Length==0?"Unknown source":label)
     });
    }
   }catch(Exception ex){throw new InvalidDataException(Path.GetFileName(file)+": "+ex.Message,ex);}
  }
  if(catalog.Items.Count==0)throw new InvalidDataException("No item records were found in DataFiles\\Items.");
  return catalog;
 }
}
