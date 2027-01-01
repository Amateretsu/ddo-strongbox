// SPDX-License-Identifier: MPL-2.0
// Run with powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

static class InventoryTests {
 internal static string Scenario="Setup";
 internal static readonly Dictionary<string,int> Counts=new Dictionary<string,int>();
 internal static string Failure;
 [STAThread] public static int Main(string[] args){
  bool partialOnly=args.SequenceEqual(new[]{"--partial-reads"});
  if(args.Length!=0&&!partialOnly)return 2;
  var root=Path.Combine(Path.GetTempPath(),"StrongboxTests-"+Guid.NewGuid().ToString("N"));
  try{
   Directory.CreateDirectory(root);
   Cache.Root=Path.Combine(root,"Trove");
   if(!partialOnly){View.CheckSnapshotLimits();View.CheckFieldChanges();View.CheckMatches(root);}
   new Application();
   if(partialOnly)View.RunPartialReads(root);
   else View.RunInventoryTests(root);
  }catch(Exception error){
   Failure=Failure??error.GetType().Name;
   Console.Error.WriteLine("FAIL "+Scenario+": "+error);
  }
  try{if(Directory.Exists(root))Directory.Delete(root,true);}
  catch(Exception error){
   Console.Error.WriteLine("Cleanup failed: "+error);
   if(Failure==null){Scenario="Cleanup";Failure=error.GetType().Name;}
  }
  int exitCode=Failure==null?0:1;
  int passed=Counts.Values.Sum();
  var report=new{scenario=Scenario,passed,groups=Counts,failure=Failure,exitCode};
  string output=partialOnly?"partial-results.json":"regression-results.json";
  File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,output),
   new JavaScriptSerializer().Serialize(report));
  if(exitCode==0)Console.WriteLine($"All {passed} regression checks passed.");
  return exitCode;
 }
}

partial class View {
 static void Scenario(string name){InventoryTests.Scenario=name;}
 static void Check(bool ok,string message){
  if(!ok){
   InventoryTests.Failure=InventoryTests.Failure??message;
   throw new Exception(message);
  }
  string group=InventoryTests.Scenario;
  InventoryTests.Counts.TryGetValue(group,out int passed);
  InventoryTests.Counts[group]=passed+1;
  Console.WriteLine("PASS "+message);
 }
 sealed class GrowingSnapshot:MemoryStream {
  internal GrowingSnapshot(byte[] bytes):base(bytes){}
  public override long Length=>1;
 }
 internal static void CheckSnapshotLimits(){
  Scenario("Snapshot bytes");
  const int limit=128;
  var utf8=new System.Text.UTF8Encoding(true);
  var prefix=utf8.GetPreamble().Concat(utf8.GetBytes("{\"Name\":\"\u2605\"}")).ToArray();
  byte[] Padded(int n)=>prefix.Concat(Enumerable.Repeat((byte)32,n-prefix.Length)).ToArray();
  foreach(var n in new[]{limit-1,limit}){
   using(var input=new MemoryStream(Padded(n))){
    var json=Cache.ReadSnapshot(input,limit);
    Check(json.Trim()=="{\"Name\":\"\u2605\"}"&&input.Position==n,"UTF-8 snapshot including BOM accepted at "+n+" bytes");
   }
  }
  bool Refused(Stream input){
   try{Cache.ReadSnapshot(input,limit);return false;}catch(InvalidDataException){return true;}
  }
  using(var input=new MemoryStream(Padded(limit+1)))
   Check(Refused(input)&&input.Position==0,"Known oversized file rejected before the first byte");
  using(var input=new GrowingSnapshot(Padded(limit*3)))
   Check(Refused(input)&&input.Position==limit+1,"Growing input stops at one lookahead byte");
 }
 internal static void CheckFieldChanges(){
  Scenario("Rule field changes");
  foreach(string field in Fields.Names){
   var leaf=Rule.Make("Effect","Strength","at least","5","Insightful");
   leaf.AccountKey="previous";
   leaf.ChangeField(field);
   string expected=field=="Effect"?"any rank":field=="Mythic boost"?"+1 / +2":"is";
   Check(leaf.Field==field&&leaf.AccountKey==null&&leaf.BonusType=="All"&&leaf.Value==""&&
    leaf.Amount==null&&leaf.Op==expected&&leaf.Children==null,"Reset leaf for "+field+" with "+expected);
  }
 }
 static void CheckLocalFiles(string root){
  string file=Path.Combine(root,"nested","settings.json");
  Check(LocalFiles.ReadOptionalJson<Dictionary<string,string>>(file)==null,"Missing profile directory uses defaults");
  LocalFiles.WriteJson(file,new Dictionary<string,string>{{"name","Belt \u2014 \u2605"}});
  Check(LocalFiles.ReadOptionalJson<Dictionary<string,string>>(file)["name"]=="Belt \u2014 \u2605",
   "Shared JSON writer creates directories and round-trips Unicode");
  var previous=File.ReadAllBytes(file);
  bool Clean()=>!Directory.EnumerateFiles(Path.GetDirectoryName(file),"*.tmp").Any();
  bool failed=false;
  try{
   LocalFiles.WriteText(file,"pending",temp=>{
    if(File.ReadAllText(temp)!="pending")throw new Exception("Incomplete staged write");
    throw new InvalidDataException("Reject fixture");
   });
  }catch(InvalidDataException){failed=true;}
  Check(failed&&previous.SequenceEqual(File.ReadAllBytes(file))&&Clean(),"Rejected write preserves original and removes temporary file");
  failed=false;
  using(File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
   try{LocalFiles.WriteText(file,"locked");}catch(IOException){failed=true;}
  }
  Check(failed&&previous.SequenceEqual(File.ReadAllBytes(file))&&Clean(),"Locked destination survives failed replacement");
  LocalFiles.WriteBytes(file,new byte[]{0xff,0xff,0xff});
  failed=false;
  try{LocalFiles.ReadOptionalText(file);}catch(System.Text.DecoderFallbackException){failed=true;}
  Check(failed,"Unreadable UTF-8 is not silently repaired");
  LocalFiles.WriteText(file,"null");
  failed=false;
  try{LocalFiles.ReadOptionalJson<Dictionary<string,string>>(file);}catch(InvalidDataException){failed=true;}
  Check(failed,"JSON null is distinguished from missing profile");
  var valid=new QuestCatalog{Version=1,Items=new List<QuestCatalog.Entry>{
   new QuestCatalog.Entry{Name="Fixture",Kind="Test",ML=1,Quest="Fixture",Source="Fixture"}}};
  valid.Save(file);
  previous=File.ReadAllBytes(file);
  valid.Items.Clear();
  failed=false;
  try{valid.Save(file);}catch(InvalidDataException){failed=true;}
  Check(failed&&previous.SequenceEqual(File.ReadAllBytes(file))&&Clean(),"Catalog validated before replacing prior file");
  var overrides=Path.Combine(root,"effect-overrides.json");
  File.WriteAllText(overrides,"[");
  var library=new EffectCatalog(root);
  failed=false;
  try{library.Change("Strength",null,"Quality");}catch(InvalidDataException){failed=true;}
  Check(failed&&File.ReadAllText(overrides)=="[","Damaged overrides stay protected");
 }
 internal static void RunInventoryTests(string root){
  Scenario("Inventory");
  void Write(string account,string file,string body){
   var dir=Directory.CreateDirectory(Path.Combine(Cache.Root,"Test",account));
   File.WriteAllText(Path.Combine(dir.FullName,file+".json"),
    "{\"SchemaVersion\":4,\"Server\":\"Test\",\"Name\":\"Alex\","+body+"}");
  }
  Write("A","Alex-inventory",@"""Inventory"":[
   {""Name"":""Single"",""TreasureType"":""Named""},
   {""Name"":""Empty"",""TreasureType"":""Named"",""Quantity"":0},
   {""Name"":""Stack"",""TreasureType"":""Named"",""Quantity"":12},
   {""Name"":""Unspecified"",""TreasureType"":""Random""}]");
  Write("A","account",@"""SharedBank"":{""Items"":{""1"":{""Name"":""Bank"",""TreasureType"":""Named"",""Quantity"":null}}}");
  var qty=new Cache().Rows.ToDictionary(x=>x.Name);
  Check(qty["Single"].Quantity==1&&qty["Bank"].Quantity==1&&Rule.Make("Quantity","1").Accept(qty["Single"],false,new EffectCatalog(root)),
   "Named loot defaults to one in inventory, banks and filters");
  Check(qty["Empty"].Quantity==0&&qty["Stack"].Quantity==12&&qty["Unspecified"].Quantity==null,
   "Explicit counts and unknown random loot quantities are preserved");
  Write("A","Alex-inventory",@"""Inventory"":[
   {""Name"":""Gem"",""Container"":""Inventory"",""TabName"":""Gear"",""BagName"":""Gem Bag""},
   {""Name"":""Cloak"",""Container"":""Equipped"",""TabName"":""Gear""}]");
  Write("A","account",@"""SharedBank"":{""Items"":{""1"":{""Name"":""Ring"",""TabName"":""Gear"",""Container"":""Inventory""}}}");
  var places=new Cache().Rows;
  foreach(var item in places)Console.WriteLine(item.Name+" / "+item.Place);
  Check(places.Single(x=>x.Name=="Gem").Place=="Inventory  /  Gem Bag"&&
   places.Single(x=>x.Name=="Cloak").Place=="Equipped"&&
   places.Single(x=>x.Name=="Ring").Place=="Shared bank  /  Gear",
   "Inventory and equipped items omit stale tabs while bags and shared bank tabs remain");
  const string ring=@"{""Name"":""Ring"",""MinimumLevel"":5,""Container"":""Inventory""}";
  Write("A","Alex-inventory",@"""Inventory"":["+ring+@",null,42,{""Effects"":[null],""Name"":""Bad""},
   {""Name"":""Bad"",""MinimumLevel"":""invalid""},{""Name"":""Bad"",""AugmentSlots"":[null]},
   {""Name"":""Boots"",""AugmentSlots"":[{""Effect"":{""Name"":""Diamond of Strength +2""}}]}]");
  Write("A","Alex-bank",@"""PersonalBank"":{""Items"":{""1"":null,""2"":{""Name"":""Belt""}}},
    ""ReincarnationBank"":{""Items"":{""3"":{""Name"":""Gloves""}}}");
  Write("A","account",@"""SharedBank"":{""Items"":{""1"":{""Name"":""Bad"",""Quantity"":""x""},""2"":{""Name"":""Cloak""}}}");
  Write("B","Alex-inventory",@"""Inventory"":["+ring+"]");
  Write("B","Alex-bank",@"""PersonalBank"":null");
  Write("B","account",@"""CraftingBank"":null");
  var cache=new Cache();
  foreach(var n in cache.Notes)Console.WriteLine(n);
  Check(cache.Rows.Count==6&&cache.Rows.Single(x=>x.Name=="Boots").Slotted.Single().Value==2,
   "Malformed inventory records isolated, later socketed gear retained");
  Check(cache.Rows.Any(x=>x.Location=="Shared bank"&&x.Name=="Cloak")&&
   cache.Rows.Any(x=>x.Location=="Personal bank"&&x.Name=="Belt")&&cache.Rows.Any(x=>x.Name=="Gloves"),
   "Malformed bank records isolated across storage types");
  Check(cache.Notes.Count==3&&cache.Notes.Any(n=>n.Contains("skipped 5"))&&
   cache.Notes.Count(n=>n.Contains("skipped 1"))==2,"Coverage reports exact skip counts");
  Check(cache.CharacterCount==2,"Same name across accounts counted twice, banks deduplicated");
  Item Make(params string[] names){
   var x=new Item{Name="Ring",MinimumLevel=5,Effects=names.Select(n=>new Effect{Name=n}).ToList()};
   x.Prepare("Test / 2","Alex","Personal bank");return x;
  }
  const string a="Reaper Enchantment: A",b="Reaper Enchantment: B",boost="Mythic Weapon Boost +2";
  var pair=new List<Item>{Make(a,b),Make(boost,b,a)};
  Check(Flag(pair)=="Highest Mythic +2"&&new Drop{Exact=pair}.Reaper==a+" / "+b,
   "Order-independent comparison and quest summary preserve display order");
  Check(Flag(new List<Item>{Make(a),Make(boost,b)}).Contains("Trade-off"),"Genuine trade-off");
  Check(Flag(new List<Item>{Make(a),Make(b)}).Contains("Different"),"Different effects at equal Mythic");
  Check(ReviewCopies(new List<Item>{Make(a),Make(boost,b),Make(boost,a)},out int highest)==ReviewKind.Compare&&highest==2,
   "Lower copy matching a top Reaper effect requires comparison only");
  Check(ReviewCopies(new List<Item>{Make(a),Make(boost,b)},out _)==ReviewKind.TradeOff&&
   ReviewCopies(pair,out _)==ReviewKind.None,"Quest flags independent of summary wording");
  var view=new View{profileFolder=root};
  view.InitLayout(true);
  view.w.Width=900;view.w.Height=600;view.w.Opacity=0;view.w.ShowActivated=false;view.w.ShowInTaskbar=false;
  view.w.Show();
  try{
   Scenario("Comparisons");view.CheckComparisons(cache,root);
   Scenario("Refresh");view.CheckReliability(root);
   Scenario("Feature setup");
   view.CheckFeatures(Path.Combine(root,"Feature tests"));
   Scenario("Local files");CheckLocalFiles(Path.Combine(root,"File tests"));
   RunPartialReads(root);
  }
  finally{view.w.Close();}
 }
 internal static void RunPartialReads(string root){
  Scenario("Partial reads");
  string original=Cache.Root;
  var view=new View{profileFolder=Directory.CreateDirectory(Path.Combine(root,"Partial profile")).FullName};
  try{
   Cache.Root=Path.Combine(root,"Partial Trove");
   view.InitLayout(true);
   view.CheckPartialReads();
  }finally{
   Cache.Root=original;
   view.w.Close();
  }
 }
 void CheckPartialReads(){
  string Folder(string account)=>Directory.CreateDirectory(Path.Combine(Cache.Root,"World",account)).FullName;
  string Inventory(string account)=>Path.Combine(Folder(account),"Alex-inventory.json");
  const string header=@"{""SchemaVersion"":4,""Server"":""World"",""Name"":""Alex""";
  void Write(string account,string name){
   var items=name==null?"":@"{""Container"":""Inventory"",""Name"":"""+name+@"""}";
   File.WriteAllText(Inventory(account),header+@", ""Inventory"":["+items+"]}");
  }
  void Reload()=>Load(new Cache(),Path.Combine(profileFolder,"optional.json"));
  void ExpectRows(string step,params string[] expected){
   var actual=grid.Items.Cast<Item>().Select(x=>x.Name).OrderBy(n=>n).ToArray();
   Check(actual.SequenceEqual(expected),step+" expected ["+string.Join(", ",expected)+"] actual ["+string.Join(", ",actual)+"]");
  }
  bool Warning()=>Get<Button>("Notes").IsEnabled&&Get<Button>("Notes").Content.ToString().Contains("\u26a0")&&
   db.Notes.Any(n=>n.Contains("Alex-inventory.json"));

  File.WriteAllText(Inventory("A"),"{");
  Reload();
  Check(db.ReadErrors&&grid.Items.Count==0&&Warning(),"First unreadable snapshot exposes the failed file without inventing rows");
  Write("A","Old");
  Reload();
  Check(!db.ReadErrors&&db.Notes.Any(n=>n.Contains("Missing account file")),"A missing account note is distinct from a parse failure");
  foreach(string account in new[]{"A","B"}){
   File.WriteAllText(Path.Combine(Folder(account),"account.json"),header+"}");
   File.WriteAllText(Path.Combine(Folder(account),"Alex-bank.json"),header+"}");
  }
  Write("B","Ring");
  Reload();
  ExpectRows("Two accounts named Alex","Old","Ring");
  // A valid document, one byte beyond the per-file budget. Never write to a real Trove folder.
  var large=Inventory("B");
  Write("B","Oversized");
  using(var stream=new FileStream(large,FileMode.Append,FileAccess.Write)){
   var spaces=Enumerable.Repeat((byte)32,8192).ToArray();
   while(stream.Length<16*1024*1024+1)stream.Write(spaces,0,(int)Math.Min(spaces.Length,16*1024*1024+1-stream.Length));
  }
  string Hash(){
   using(var stream=File.OpenRead(large))
   using(var hash=System.Security.Cryptography.SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(stream));
  }
  var digest=Hash();
  Reload();
  Check(db.ReadErrors&&Warning()&&db.Notes.Any(n=>n.Contains("16 MiB"))&&db.Rows.Single().Name=="Old",
   "An oversized valid file is skipped with a size warning while usable rows survive");
  Apply(new Query{Owner="Alex"},null);
  var populated=db;
  Write("A",null);
  bool oversizedRejected=false;
  try{Reload();}catch(InvalidDataException){oversizedRejected=true;}
  Check(oversizedRejected&&db==populated&&grid.Items.Count==1&&query.Owner=="Alex"&&Hash()==digest,
   "Total oversize failure preserves input bytes, prior rows and scope");
  Apply(new Query(),null);
  Write("A","Old");
  Write("B","Ring");
  Reload();
  Check(!db.ReadErrors&&db.Rows.Count==2&&!Warning(),"Repair removes the size warning without duplicating rows");
  var target=db.Rows.Single(x=>x.Name=="Ring");
  var nested=Rule.Make("Server / account",target.World);
  nested.AccountKey=target.AccountKey;
  Store("Scope",new Query{World=target.World,AccountKey=target.AccountKey});
  Store("Nested",new Query{Root=Rule.Group(false,Rule.Group(true,nested))});
  Check(ReadQueries()==null,"Both account queries reload from the temporary profile");

  // Insert a folder so A takes B's former ordinal while B's inventory is unreadable.
  File.WriteAllText(Path.Combine(Folder("0"),"account.json"),header+"}");
  Write("A","Fresh");
  File.WriteAllText(Inventory("B"),"{");
  Reload();
  ExpectRows("Publish only fresh readable records","Fresh");
  Check(db.Rows.Single().World==target.World&&db.ReadErrors&&Warning(),"Reused account number and partial-read warning are visible");
  foreach(string name in new[]{"Scope","Nested"}){
   Apply(PrepareQuery(name,m=>throw new Exception("Unexpected legacy prompt")),name);
   ExpectRows(name+" rejects the other Alex");
  }
  Apply(new Query(),null);
  Write("B","Repaired");
  Reload();
  ExpectRows("Repair publishes each source once","Fresh","Repaired");
  Check(!db.ReadErrors&&db.Notes.Count==0&&Get<Button>("Notes").Content.ToString()=="Cache info","Repair clears the prior warning");
  foreach(string name in new[]{"Scope","Nested"}){
   Apply(PrepareQuery(name,m=>throw new Exception("Unexpected legacy prompt")),name);
   ExpectRows(name+" reconnects to original account","Repaired");
  }
  File.WriteAllText(Inventory("A"),"{");
  File.WriteAllText(Inventory("B"),"{");
  bool rejected=false;
  try{Reload();}catch(InvalidDataException ex){rejected=ex.Message.Contains("Alex-inventory.json");}
  Check(rejected&&db.Rows.Count==2&&current=="Nested","No usable rows preserves the prior snapshot and active filter");
  ExpectRows("Filtered results survive a failed refresh","Repaired");
  Apply(new Query(),null);
  Write("A",null);Write("B",null);
  Reload();
  Check(!db.ReadErrors&&db.Rows.Count==0&&grid.Items.Count==0&&Get<TextBlock>("Count").Text.StartsWith("0 of 0"),
   "Valid empty inputs clear rows and counts");
 }
 static IEnumerable<T> Controls<T>(DependencyObject parent) where T:DependencyObject{
  foreach(var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>()){
   if(child is T found)yield return found;
   foreach(var match in Controls<T>(child))yield return match;
  }
 }
 Cache EmptyCache(bool corrupt){
  string previous=Cache.Root;
  try{
   Cache.Root=Path.Combine(profileFolder,corrupt?"corrupt":"empty");
   var dir=Directory.CreateDirectory(Path.Combine(Cache.Root,"Server","Folder"));
   File.WriteAllText(Path.Combine(dir.FullName,"account.json"),corrupt?"{":@"{""SchemaVersion"":4,""Server"":""Server""}");
   return new Cache();
  }finally{Cache.Root=previous;}
 }
 void CheckReliability(string root){
  string file=Path.Combine(root,"catalog.json");
  string invalid=Path.Combine(root,"incomplete.json");
  var entry=new QuestCatalog.Entry{Name="Ring",Source="Quest",Quest="Quest",Kind="Ring",ML=0};
  var catalog=new QuestCatalog{Version=1,Items=new List<QuestCatalog.Entry>{entry}};
  catalog.Save(invalid);
  Check(QuestCatalog.Read(invalid).Items.Single().ML==0,"Explicit zero ML remains valid");
  File.WriteAllText(invalid,@"{""Version"":1,""Items"":[{""Name"":""Ring"",""Source"":""Quest"",""Quest"":""Quest"",""Kind"":""Ring""}]}");
  bool rejected=false;
  try{QuestCatalog.Read(invalid);}catch(InvalidDataException){rejected=true;}
  Check(rejected,"Catalog with missing ML is rejected");
  Load(new Cache(),invalid);
  Check(db.Rows.Count==6&&localCatalog==null&&drops.Count==0&&db.Notes.Any(n=>n.Contains("catalog")),
   "Invalid optional catalog leaves inventory usable");

  var original=inventoryState;
  bool unreadable=false;
  try{Load(EmptyCache(true),file);}catch(InvalidDataException){unreadable=true;}
  Check(unreadable&&inventoryState==original&&db.Rows.Count==6,"Unreadable cache cannot replace good inventory with empty results");
  Load(EmptyCache(false),file);
  Check(db.Rows.Count==0&&grid.Items.Count==0,"Valid empty snapshot clears old inventory");
  string savedRoot=Cache.Root;
  try{
   Cache.Root=Path.Combine(root,"Not installed");
   bool missingRoot=false;
   try{Load(new Cache(),file);}catch(IOException){missingRoot=true;}
   Check(!missingRoot&&db.Rows.Count==0&&drops.Count==1&&!Directory.Exists(Cache.Root)&&
    Get<TextBlock>("Status").Text.Contains("Trove"),"Missing Trove opens for catalog browsing without creating folders");
   Check(catalogStatus.Contains("1 item ")&&!catalogStatus.Contains("1 items"),"Single-item catalog uses a singular count");
   Check(Get<TextBlock>("TroveSetup").Visibility==Visibility.Visible&&
    Controls<TextBlock>(Get<StackPanel>("ItemInfo")).Any(t=>t.Text=="No Trove inventory yet."),
    "First-run details explain the empty cache instead of suggesting filter changes");
   Get<Button>("Loot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Check(active?.Key=="quest","First run allows Quest Search");
   active.Float.Close();
   Get<Button>("Collector").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Check(active?.Key=="collector","First run allows Collector");
   active.Float.Close();
   Cache.Root=savedRoot;
   Load(new Cache(),file);
   var before=inventoryState;
   Check(Get<TextBlock>("TroveSetup").Visibility==Visibility.Collapsed,"Setup guidance clears when inventory arrives");
   Cache.Root=Path.Combine(root,"Not installed");
   bool retained=false;
   try{Load(new Cache(),file);}catch(InvalidDataException){retained=true;}
   Check(retained&&inventoryState==before&&db.Rows.Count==6,"Disappearing Trove preserves the last successful inventory");
  }finally{Cache.Root=savedRoot;}
  Load(new Cache(),file);
  original=inventoryState;
  var broken=new Cache();broken.Rows.Add(null);
  bool failed=false;
  try{Load(broken,file);}catch(NullReferenceException){failed=true;}
  Check(failed&&inventoryState==original&&!busy,"Preparation failure preserves active state");
  var overrides=Path.Combine(root,"effect-overrides.json");
  File.WriteAllText(overrides,@"[{""Name"":""Strength"",""Alias"":""Wisdom""}]");
  reloadCoverage=()=>{reloadCoverage=null;throw new IOException("Simulated presentation failure");};
  failed=false;
  try{Load(new Cache(),file);}catch(IOException){failed=true;}
  Check(failed&&inventoryState==original&&!busy&&!adjusting&&library.Canonical("Strength")=="Strength"&&
   grid.Items.Cast<Item>().All(x=>db.Rows.Contains(x)),"Presentation failure restores inventory, aliases and filters");
  Load(new Cache(),file);
  Check(inventoryState!=original&&library.Canonical("Strength")=="Wisdom"&&drops.Count==1,
   "Successful retry publishes new data and aliases together");
  refreshing=true;
  Check(Refresh().IsCompleted&&w.IsEnabled,"Concurrent refresh is ignored");
  refreshing=false;

  Scenario("Saved queries and identity");
  var legacy=new Query{World="Test \u00b7 2",Root=Rule.Group(false,Rule.Group(true,Rule.Make("Server / account","Test / 2")))};
  var examples=new Dictionary<string,object>{{"Old",legacy},{"Bad",null},{"Missing",new{}},
   {"Broken tree",new Query{Root=Rule.Group(false,new Rule[]{null})}},
   {"Bad rank",new Query{Root=Rule.Group(false,Rule.Make("Effect","Strength","above","oops"))}},
   {"Absent item",new Query{Root=Rule.Group(false,Rule.Make("Item name","Not cached"))}}};
  var text=serializer.Serialize(examples);
  File.WriteAllText(QueriesFile,text);
  string warning=ReadQueries();
  Check(blocked&&saved.Count==2&&saved.ContainsKey("Absent item")&&saved.ContainsKey("Old")&&warning.Contains("Bad rank"),
   "Invalid queries isolated, uncached rule values retained");
  bool protectedFile=false;
  try{Store("Old",null);}catch(IOException){protectedFile=true;}
  Check(protectedFile&&File.ReadAllText(QueriesFile)==text,"Mixed query file protected against edits");
  File.WriteAllText(QueriesFile,"{");
  var damaged=File.ReadAllBytes(QueriesFile);
  Check(ReadQueries()!=null&&blocked&&File.ReadAllText(QueriesFile)=="{","Unreadable queries protected");
  bool refused=false;
  try{Store("New",new Query());}catch(IOException){refused=true;}
  Check(refused&&damaged.SequenceEqual(File.ReadAllBytes(QueriesFile)),"Rejected save preserves damaged query bytes");
  File.WriteAllText(QueriesFile,serializer.Serialize(new Dictionary<string,Query>{{"Old",legacy}}));
  var legacyBytes=File.ReadAllBytes(QueriesFile);
  Check(ReadQueries()==null&&!blocked&&PrepareQuery("Old",m=>false)==null,"Declining legacy match cancels load");
  Check(legacyBytes.SequenceEqual(File.ReadAllBytes(QueriesFile)),"Declining legacy confirmation preserves the file");
  int prompts=0;
  var confirmed=PrepareQuery("Old",m=>{prompts++;return true;});
  Check(prompts==1&&confirmed.AccountKey==db.KeyForLabel("Test / 2")&&saved["Old"].AccountKey==null&&
   confirmed.Root.AccountRules().Single().AccountKey==confirmed.AccountKey,"Confirm once per account without changing saved query");
  Store("Old",confirmed);
  Check(!Directory.EnumerateFiles(root,"queries.json*.tmp").Any(),"Repaired query file accepts edits without staging residue");
  Check(ReadQueries()==null&&PrepareQuery("Old",m=>false)!=null,"Saved confirmation survives reload");
  Rule NestedAccount()=>query.Root.Children.Single().Children.Single();
  ComboBox OperatorBox()=>Controls<ComboBox>(last[NestedAccount()]).Single(b=>b.Items.Contains("is present"));
  ComboBox AccountBox()=>Controls<ComboBox>(last[NestedAccount()]).Single(b=>b.IsEditable);
  foreach(var presence in new[]{"is present","is missing"}){
   var dormant=Copy(legacy);dormant.World=null;
   dormant.Root.Children.Single().Children.Single().Op=presence;
   Store("Dormant",dormant);
   Check(ReadQueries()==null,"Read nested "+presence+" account query");
   Apply(PrepareQuery("Dormant",m=>throw new Exception("Presence needs no confirmation")),"Dormant");
   OperatorBox().SelectedItem=presence=="is present"?"is":"is not";
   Check(string.IsNullOrEmpty(AccountBox().Text)&&!query.Root.Valid(lists,library)&&grid.Items.Count==0&&
    saved["Dormant"].Root.Children.Single().Children.Single().Value=="Test / 2",
    "Editing "+presence+" requires a fresh account selection and leaves the saved number alone");
   var choice=AccountBox();choice.ApplyTemplate();choice.SelectedItem="Test / 2";
   Check(NestedAccount().AccountKey==confirmed.AccountKey&&grid.Items.Count==(presence=="is present"?1:5),
    "Explicit selection after "+presence+" captures the account and filters the grid");
   Store("Dormant",query);
   Check(ReadQueries()==null&&PrepareQuery("Dormant",m=>false).Root.AccountRules().Single().AccountKey==confirmed.AccountKey,
    "Reselected account survives save and reload after "+presence);
  }
  var beforeReorder=db;
  var nestedOnly=Copy(confirmed);nestedOnly.World=null;nestedOnly.AccountKey=null;
  Apply(nestedOnly,null);
  OperatorBox().SelectedItem="is missing";
  Store("Hidden account",query);
  var dir=Directory.CreateDirectory(Path.Combine(Cache.Root,"Test","0"));
  File.WriteAllText(Path.Combine(dir.FullName,"account.json"),@"{""SchemaVersion"":4,""Server"":""Test""}");
  Load(new Cache(),file);
  OperatorBox().SelectedItem="is";
  Check(AccountBox().Text=="Test / 3"&&grid.Items.Count==1&&((Item)grid.Items[0]).AccountKey==confirmed.AccountKey,
   "Reactivated account rule displays the same renumbered account it matches");
  Check(ReadQueries()==null,"Read saved presence rule after renumbering");
  Apply(PrepareQuery("Hidden account",m=>false),null);
  OperatorBox().SelectedItem="is not";
  Check(AccountBox().Text=="Test / 3"&&grid.Items.Count==5&&grid.Items.Cast<Item>().All(x=>x.AccountKey!=confirmed.AccountKey),
   "Reloaded account exclusion follows the confirmed account");
  Load(beforeReorder,file);
  Apply(confirmed,"Old");
  Load(new Cache(),file);
  Check(query.World=="Test / 3"&&query.Root.AccountRules().Single().Value=="Test / 3"&&
   db.Rows.Single(x=>query.Accept(x,library)).AccountKey==confirmed.AccountKey&&grid.Items.Count==1,
   "Active scope and nested rule follow the account after ordinal changes");
  var restored=PrepareQuery("Old",m=>false);
  Check(restored.World=="Test / 3"&&db.Rows.Single(x=>restored.Accept(x,library)).World=="Test / 3","Saved scope follows reordered account");
  var accountFolder=Path.Combine(Cache.Root,"Test","B");
  var aside=Path.Combine(root,"Account offline");
  Directory.Move(accountFolder,aside);
  Cache missing;
  try{missing=new Cache();}finally{Directory.Move(aside,accountFolder);}
  Load(missing,file);
  Load(missing,file);
  Check(query.World=="Test / 3"+Cache.MissingAccount,"Repeated refresh marks an absent account only once");
  Check(query.World.EndsWith(Cache.MissingAccount)&&!db.Rows.Any(query.InScope)&&grid.Items.Count==0,
   "Missing account cannot fall through to reused number");
  OperatorBox().SelectedItem="is present";
  OperatorBox().SelectedItem="is";
  Check(AccountBox().Text=="Test / 3"+Cache.MissingAccount&&NestedAccount().AccountKey==confirmed.AccountKey&&
   !query.Root.Valid(lists,library)&&grid.Items.Count==0,"Reactivated missing account stays unavailable");
  Load(new Cache(),file);
  Check(query.World=="Test / 3"&&grid.Items.Count==1&&AccountBox().Text=="Test / 3","Returning account reconnects");
  Apply(new Query(),null);
  Box("World").SelectedItem="Test / 2";
  Check(query.AccountKey==db.KeyForLabel("Test / 2"),"New dropdown selection captures stable identity");
  Box("World").SelectedIndex=0;
  Check(query.AccountKey==null,"All accounts clears identity");

  Scenario("Layout and settings");
  Check(ReadLayout()==Right&&!protectLayout,"Missing layout uses default");
  SaveLayout(Left);SaveLayout(Right);
  Check(ReadLayout()==Right&&Directory.GetFiles(root,"layout.txt*.tmp").Length==0,"Layout replace leaves no temporary file");
  using(File.Open(LayoutPath,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
   Check(ReadLayout()==Right&&protectLayout,"Locked layout uses fallback and blocks writes");
  }
  protectLayout=false;
  File.WriteAllText(LayoutPath,"unknown layout");
  Check(ReadLayout()==Right&&protectLayout,"Unrecognized layout is protected");
  Box("LayoutMode").SelectedItem=Left;
  Check(File.ReadAllText(LayoutPath)=="unknown layout","Layout changes preserve unreadable file");
  foreach(var theme in new[]{"Dark","Light"}){
   prefs.Appearance=theme;Appearance();
   foreach(var c in switches.Values)c.IsChecked=true;
   RememberCategories();
   OpenSettings();
   var settings=active;
   if(theme=="Light"){
    settings.Float.ShowActivated=false;settings.Float.ShowInTaskbar=false;settings.Float.Opacity=0;
    settings.Float.Width=650;Detach(settings);settings.Float.UpdateLayout();
   }else w.UpdateLayout();
   CheckBox Category(Exclusion key)=>Controls<CheckBox>(settingsPage).Single(c=>Equals(c.Content,labels[key]));
   var source=Controls<ComboBox>(settingsPage).SingleOrDefault(c=>c.Items.Contains("Built-in database"));
   Check(source!=null&&source.Items.Contains("Locally converted database")&&source.Items.Contains("Automatic local import"),
    theme+" settings offer three catalog sources");
   Check(source.SelectedIndex==(theme=="Dark"?0:1),theme+" catalog choice survives reopening Settings");
   source.SelectedIndex=theme=="Dark"?1:0;
   Category(Exclusion.Gem).IsChecked=false;
   switches[Exclusion.Augment].IsChecked=false;
   RememberCategories();
   Check(Category(Exclusion.Augment).IsChecked==false&&Category(Exclusion.Gem).IsChecked==false,
    theme+" settings merge dropdown and pending edits");
   Controls<Button>(settingsPage).Single(b=>Equals(b.Content,"Save settings")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   var stored=serializer.Deserialize<Preferences>(File.ReadAllText(SettingsPath));
   Check(stored.CatalogSource==(theme=="Dark"?Converted:BuiltIn),theme+" persists catalog choice on disk");
   Check(stored.VisibleCategories.Contains("Augment")&&stored.VisibleCategories.Contains("Gem")&&syncCategories==null,
    theme+" settings persist both changes and unsubscribe");
  }
 }
 void CheckComparisons(Cache cache,string root){
  string file=Path.Combine(root,"catalog.json");
  new QuestCatalog{Version=1,Items=new List<QuestCatalog.Entry>{
   new QuestCatalog.Entry{Name="Ring",ML=5,Source="Quest",Quest="Quest",Kind="Ring"}
  }}.Save(file);
  Load(cache,file);
  grid.SelectedItem=cache.Rows.First(x=>x.Name=="Ring");Compare();
  var pane=active;
  var host=(DockPanel)pane.Content;
  var table=host.Children.OfType<DataGrid>().Single();
  bool Account(DataGrid g)=>g.Columns.OfType<DataGridTextColumn>().Any(c=>
   (string)c.Header=="Server / account"&&((Binding)c.Binding).Path.Path=="World"&&c.Visibility==Visibility.Visible);
  Check(Account(table)&&table.Items.Count==2,"Copy comparison shows account and both records");
  table.SelectedItem=cache.Rows.First(x=>x.World=="Test / 1"&&x.Name=="Ring");
  var fresh=new Cache();
  fresh.Rows.RemoveAll(x=>x.World=="Test / 2");
  Load(fresh,file);
  Check(table.Items.Count==1&&fresh.Rows.Contains(table.SelectedItem as Item),"Docked refresh retains unique selection");
  OpenPane("quest",LootWindow);
  var questPane=active;
  var body=(DockPanel)((Border)questPane.Content).Child;
  var owned=body.Children.OfType<Grid>().Single().Children.OfType<DockPanel>().Single().Children.OfType<DataGrid>().Single();
  var picker=body.Children.OfType<WrapPanel>().Single().Children.OfType<EffectPicker>().Last();
  picker.Choices.ItemsSource=new[]{"Quest"};picker.Choices.SelectedIndex=0;picker.Commit();
  Check(Account(owned)&&owned.Items.Count==1,"Quest owned copies include account");
  Load(new Cache(),file);
  Check(owned.Items.Cast<Item>().Select(x=>x.World).Distinct().Count()==2,"Quest refresh lists both accounts");
  var before=table.ItemsSource;
  library.Build(db.Rows,localCatalog);
  ReloadComparisons();
  Check(table.ItemsSource!=before&&table.Items.Count==2&&owned.Items.Count==2,"Effect rebuild rebinds both comparison tables");
  foreach(var p in new[]{pane,questPane}){
   SelectPane(p);
   var g=p==pane?table:owned;
   p.Float.Opacity=0;p.Float.ShowActivated=false;p.Float.ShowInTaskbar=false;
   p.Float.Width=p==pane?650:800;
   foreach(var modeName in new[]{"Dark","Light"}){
    prefs.Appearance=modeName;Appearance();w.UpdateLayout();
    Check(g.ActualHeight>50&&g.ActualWidth>300&&g.ActualWidth<=900,p.Key+" "+modeName+" narrow dock");
    Detach(p);p.Float.UpdateLayout();
    Check(g.ActualHeight>50&&g.ActualWidth>300&&g.ActualWidth<=p.Float.Width,p.Key+" "+modeName+" pop-out");
    if(p==questPane){
     Load(fresh,file);
     Check(owned.Items.Count==1&&((Item)owned.Items[0]).World=="Test / 1","Detached quest refresh updates account rows");
    }
    if(p==pane){
     var empty=EmptyCache(false);Load(empty,file);
     Check(table.Items.Count==0&&host.Children.OfType<TextBlock>().Any(t=>t.Text=="No cached match"),"Removed copies clear detached table and summary");
     Load(new Cache(),file);
     Check(table.Items.Count==2,"Detached comparison repopulates");
    }
    DockPane(p);
   }
   p.Float.Close();
  }
  Check(reloadCopies==null&&reloadQuest==null,"Closed panes unsubscribe");
 }
}
