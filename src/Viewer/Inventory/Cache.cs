// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;

// Decode only Trove's presentation codes. A literal comparison such as "<1k" is text.
internal static class GameText {
 static readonly Regex Colors=new Regex(@"<\s*(?:rgb\s*=\s*#?[a-f0-9]{6,8}|/\s*rgb)\s*>",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex Spacing=new Regex(@"[^\S\n]+");
 static readonly Regex Breaks=new Regex(@" *\n *");
 static readonly Regex Paragraphs=new Regex(@"\n{3,}");
 internal static string Description(string value){
  if(string.IsNullOrWhiteSpace(value))return "";
  var text=Colors.Replace(value,"").Replace(@"\r\n","\n").Replace(@"\n","\n").Replace(@"\r","\n")
   .Replace("\r\n","\n").Replace('\r','\n').Replace(@"\q","\"").Replace(@"\t"," ");
  return Paragraphs.Replace(Breaks.Replace(Spacing.Replace(text," "),"\n"),"\n\n").Trim();
 }
 internal static string Label(string value){
  if(value==null||value.IndexOfAny(new[]{'<','\\','\n','\r'})<0)return value;
  return Description(value).Replace("\n\n"," ").Replace('\n',' ');
 }
}

public class Effect {
 internal void NormalizeLabel(){
  Name=GameText.Label(Name);
  if(SubEffects!=null)foreach(var child in SubEffects)child?.NormalizeLabel();
 }
 public string Description {get;set;}
 public string Name {get;set;}
 public List<Effect> SubEffects {get;set;}
}
public class Socket {
 public string Name {get;set;}
 public Effect Effect {get;set;}
}
public class Item {
 public int? SortRank {get;set;}
 internal string SearchName;
 internal Bonus RankMatch;
 internal List<Bonus> RankTies;
 public string RankDisplay {get;set;}
 public string Description {get;set;}
 public int? RechargesPerDay {get;set;}
 public Exclusion Category {get;private set;}
 public string TreasureType {get;set;}
 public PhysicalInfo PhysicalDetails {get;set;}
 public BindInfo BindingDetails {get;set;}
 public SpellInfo Clicky {get;set;}
 public long? Hardness {get;set;}
 public string[] SetBonus1Description {get;set;}
 public string[] SetBonus2Description {get;set;}
 public string Name {get;set;}
 public string Container {get;set;}
 public string TabName {get;set;}
 public string BagName {get;set;}
 public string LastSeenUtc {get;set;}
 public int? MinimumLevel {get;set;}
 public int? Quantity {get;set;}
 public string ItemType {get;set;}
 public string ItemSubType {get;set;}
 public string Binding {get;set;}
 public string[] EquipsTo {get;set;}
 public string SetBonus1Name {get;set;}
 public string SetBonus2Name {get;set;}
 public List<Effect> Effects {get;set;}
 public List<Socket> AugmentSlots {get;set;}
 public string Owner {get;set;}
 public string Location {get;set;}
 public string World {get;set;}
 internal string AccountKey;
 public string[] Sets {get;set;}
 public string[] Names {get;set;}
 public string[] Gems {get;set;}
 internal Bonus[] OriginalBuilt,OriginalSlots;
 public Bonus[] Built,Slotted; public HashSet<string> Quests=new HashSet<string>();
 public int[] Boosts {get;set;}
 public HashSet<string> Packs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 [System.Web.Script.Serialization.ScriptIgnore] public string LocalIcon {get;set;}
 public string PackNames=>string.Join(" / ",Packs.OrderBy(n=>n));
 public string Certainty => MinimumLevel.HasValue?"Confirmed":"Possible"; public string Type => ItemSubType ?? ItemType;
 public string Slot => string.Join(", ",EquipsTo);
 public string Set => string.Join("  /  ",Sets);
 public string Mythic => string.Join(", ",Boosts.Select(n=>"+"+n));
 internal static bool IsReaper(string name)=>name.StartsWith("Reaper ",StringComparison.Ordinal)&&Regex.IsMatch(name,@"^Reaper(?: \w+)? Enchantment(?:: .+)?$");
 public string Reaper {get;private set;}
 internal string ReaperKey {get;private set;}
 public string Place => string.Join("  /  ",new[]{Location,TabName,BagName}.Where(s=>!string.IsNullOrEmpty(s)));
 public string Summary => string.Join("   /   ", (Built??Array.Empty<Bonus>()).Where(b=>b.V2).Select(b=>b.Display).Concat(Names));
 internal void Prepare(string world,string owner,string location,Bonus.Parser bonuses=null){
   World=world; Owner=owner; Location=location;
   if(!Quantity.HasValue&&Fields.Equal(TreasureType,"Named"))Quantity=1;
   // Trove can retain the previous bank tab after a withdrawal.
   if(location=="Inventory"||location=="Equipped")TabName=null;
   EquipsTo=(EquipsTo??new string[0]).Select(slot=>Fields.Equal(slot,"Armor")?"Chest":slot).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   SetBonus1Name=GameText.Label(SetBonus1Name);SetBonus2Name=GameText.Label(SetBonus2Name);
   if(Effects!=null)foreach(var effect in Effects)effect?.NormalizeLabel();
   if(AugmentSlots!=null)foreach(var socket in AugmentSlots){
    socket.Name=GameText.Label(socket.Name);socket.Effect?.NormalizeLabel();
   }
   if(Clicky!=null)Clicky.SpellName=GameText.Label(Clicky.SpellName);
   Sets=new[]{SetBonus1Name,SetBonus2Name}.Where(n=>!string.IsNullOrWhiteSpace(n)).ToArray();
   Names=(Effects??new List<Effect>()).Select(e=>e.Name).Where(n=>!string.IsNullOrEmpty(n)).ToArray();
   var reaper=Names.Where(IsReaper).ToArray();
   Reaper=string.Join(" / ",reaper);
   ReaperKey=string.Join("\n",reaper.OrderBy(n=>n,StringComparer.Ordinal));
   Category=InventoryCategories.Classify(this);
   Built=Names.SelectMany(n=>Bonus.Parse(n,false,this,bonuses)).ToArray();
   AugmentSlots=AugmentSlots??new List<Socket>();
   Gems=AugmentSlots.Where(s=>s.Effect!=null).SelectMany(s=>new[]{s.Effect}.Concat(s.Effect.SubEffects??new List<Effect>())).Select(e=>e.Name).Where(n=>!string.IsNullOrEmpty(n)).ToArray();
   Slotted=Gems.SelectMany(n=>Bonus.Parse(n,true,this,bonuses)).ToArray();
   Boosts=Names.Where(n=>n.StartsWith("Mythic ",StringComparison.Ordinal)).Select(n=>Regex.Match(n,@"^Mythic .+ Boost \+([1-4])$")).Where(m=>m.Success).Select(m=>int.Parse(m.Groups[1].Value)).ToArray();
 }

}
public class Bank {
 public Dictionary<string,object> Items {get;set;}
 public int? LastReportedTotalItems {get;set;}
}
public class Snapshot {
 public string Name {get;set;}
 public string Server {get;set;}
 public int SchemaVersion {get;set;}
 public List<object> Inventory {get;set;}
 public Bank PersonalBank {get;set;}
 public Bank ReincarnationBank {get;set;}
 public Bank SharedBank {get;set;}
 public Bank CraftingBank {get;set;}
}
class Cache {
 public List<Item> Rows=new List<Item>();
 public List<string> Notes=new List<string>();
 public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@"AppData\Local\DungeonHelperData\plugins\Trove");
 // Keep folder names out of profile files. The displayed ordinal is only a label.
 internal const string MissingAccount=" (unavailable)";
 internal string KeyForLabel(string label)=>label!=null&&Accounts.TryGetValue(label,out var key)?key:null;
 internal string LabelForKey(string label,string key){
  if(key==null||label==null)return label;
  return Accounts.FirstOrDefault(pair=>pair.Value==key).Key??
   (label.EndsWith(MissingAccount,StringComparison.Ordinal)?label:label+MissingAccount);
 }
 internal IEnumerable<string> PreviewOwners(string key)=>Rows.Where(x=>x.AccountKey==key&&x.Owner!=null)
  .Select(x=>x.Owner).Distinct().OrderBy(x=>x).Take(5);
 readonly Dictionary<string,string> Accounts=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static string AccountKey(string server,string folder){
  var identity=Path.GetFileName(server)+"\\"+Path.GetFileName(folder);
  using(var sha=System.Security.Cryptography.SHA256.Create())
   return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(identity.ToUpperInvariant()))).Replace("-","");
 }
 internal bool ReadErrors {get;private set;}
 internal bool MissingRoot {get;private set;}
 internal bool NeedsSetup=>MissingRoot||(!ReadErrors&&Rows.Count==0);
 public int CharacterCount=>Rows.Where(x=>x.Owner!=null).Select(x=>new{x.World,x.Owner}).Distinct().Count();
 Bonus.Parser bonuses=new Bonus.Parser();
 // Limit raw bytes, including a BOM. Recheck while reading in case the file grows.
 internal const int SnapshotBytes=16*1024*1024;
 sealed class SnapshotInput:Stream {
  readonly Stream source;
  int remaining;
  internal SnapshotInput(Stream source,int limit){
   this.source=source;
   remaining=limit;
   if(source.Length>limit)throw Oversized();
  }
  static InvalidDataException Oversized()=>new InvalidDataException(
   $"Trove snapshot exceeds the {SnapshotBytes/(1024*1024)} MiB per-file limit.");
  public override int Read(byte[] buffer,int offset,int count){
   if(count==0)return 0;
   if(remaining==0){
    if(source.ReadByte()!=-1)throw Oversized();
    return 0;
   }
   int read=source.Read(buffer,offset,Math.Min(count,remaining));
   remaining-=read;
   return read;
  }
  public override bool CanRead=>true;
  public override bool CanSeek=>false;
  public override bool CanWrite=>false;
  public override long Length=>throw new NotSupportedException();
  public override long Position {get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
  public override void Flush(){}
  public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
  public override void SetLength(long value)=>throw new NotSupportedException();
  public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
 }
 internal static string ReadSnapshot(Stream input,int limit){
  using(var reader=new StreamReader(new SnapshotInput(input,limit)))return reader.ReadToEnd();
 }
 readonly JavaScriptSerializer parser=new JavaScriptSerializer{MaxJsonLength=SnapshotBytes};
 // Convert records separately so a bad field cannot discard the rest of a snapshot.
 void AddRecords(IEnumerable<object> records,string owner,string location,string world){
   int skipped=0;
   foreach(var record in records){
    try{
     if(!(record is IDictionary<string,object>)){skipped++;continue;}
     var x=parser.ConvertToType<Item>(record);
     if(string.IsNullOrWhiteSpace(x?.Name)||x.Effects?.Contains(null)==true||
        x.AugmentSlots?.Any(a=>a==null||a.Effect?.SubEffects?.Contains(null)==true)==true){
      skipped++;continue;
     }
     x.AccountKey=Accounts[world];
     x.Prepare(world,owner,location??x.Container,bonuses);
     Rows.Add(x);
    }catch(Exception ex) when(ex is ArgumentException||ex is InvalidOperationException||
      ex.GetBaseException() is FormatException||ex.GetBaseException() is OverflowException||ex is InvalidCastException){
     skipped++;
    }
   }
   if(skipped>0){
    ReadErrors=true;
    string noun=skipped==1?"record":"records";
    Notes.Add($"{world} / {owner??"Shared"} / {location??"Inventory"} skipped {skipped} malformed item {noun}.");
   }
 }
 void AddBank(Bank bank,string owner,string location,string world){
   if(bank==null)return;
   var data=bank.Items??new Dictionary<string,object>();
   if(location!="Crafting storage"&&bank.LastReportedTotalItems.HasValue&&bank.LastReportedTotalItems!=data.Count)
     Notes.Add($"{owner??world} / {location} has {data.Count} cached records and {bank.LastReportedTotalItems} last reported.");
   AddRecords(data.Values,owner,location,world);
 }
 public Cache(){
   string[] servers;
   try{servers=Directory.GetDirectories(Root);}
   catch(DirectoryNotFoundException){
    MissingRoot=ReadErrors=true;
    Notes.Add("Trove folder missing at "+Root);
    return;
   }
   foreach(string server in servers){
    int id=0;
    foreach(string folder in Directory.GetDirectories(server).OrderBy(s=>s)){
     var files=Directory.GetFiles(folder,"*.json").Where(f=>Path.GetFileName(f)=="account.json"||f.EndsWith("-inventory.json")||f.EndsWith("-bank.json")).ToArray();
     if(files.Length==0)continue;
     id++;
     var key=AccountKey(server,folder);
     var inv=new HashSet<string>();var banks=new HashSet<string>();
     if(!File.Exists(Path.Combine(folder,"account.json")))Notes.Add("Missing account file for "+Path.GetFileName(server));
     foreach(string f in files){
      try{
       string json;
       using(var input=File.OpenRead(f))json=ReadSnapshot(input,SnapshotBytes);
       var s=parser.Deserialize<Snapshot>(json);
       if(s.SchemaVersion!=4)throw new IOException("Expected Trove schema 4.");
       var world=s.Server+" / "+id;
       if(Accounts.TryGetValue(world,out var existing)&&existing!=key)throw new IOException("Conflicting account label.");
       Accounts[world]=key;
       if(f.EndsWith("-inventory.json")){
        inv.Add(s.Name);
        AddRecords(s.Inventory,s.Name,null,world);
       }else if(f.EndsWith("-bank.json")){
        banks.Add(s.Name);
        AddBank(s.PersonalBank,s.Name,"Personal bank",world);
        AddBank(s.ReincarnationBank,s.Name,"Reincarnation bank",world);
       }else{
        AddBank(s.SharedBank,null,"Shared bank",world);
        AddBank(s.CraftingBank,null,"Crafting storage",world);
       }
      }catch(Exception ex){ReadErrors=true;Notes.Add(Path.GetFileName(f)+" could not be fully read. "+ex.Message);}
     }
     foreach(var n in inv.Except(banks))Notes.Add(n+" has no bank file.");
     foreach(var n in banks.Except(inv))Notes.Add(n+" has no inventory file.");
    }
   }
   bonuses=null;
   if(Rows.Count==0)Notes.Add("No saved items found in "+Root);
 }
}
