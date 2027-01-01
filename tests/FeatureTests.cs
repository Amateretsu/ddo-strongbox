// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class View {
 static Item Gear(string name,int? ml,params string[] effects){
  var item=new Item{Name=name,MinimumLevel=ml,Effects=effects.Select(n=>new Effect{Name=n}).ToList()};
  item.Prepare("Server / 1","Tester","Inventory");
  return item;
 }
 void CheckFeatures(string root){
  Directory.CreateDirectory(root);
  profileFolder=root;
  Load(EmptyCache(false),Path.Combine(root,"optional.json"));
  Apply(new Query(),null);
  Scenario("Rules");CheckRules();
  Scenario("Rule boundaries");CheckRuleBoundaries();
  Scenario("Rule field editing");CheckFieldEditing(root);
  CheckContracts();
  Scenario("Filtering");CheckFiltering(root);
  Scenario("Views");CheckViews();
  Scenario("Converter");CheckConversion(root);
  Scenario("Mappings");CheckMappings(root);
  Scenario("Search and ranking");CheckPerformancePaths(root);
  Scenario("Collector");CheckCollection(root);
  CheckCollectionWeapons(root);
 }
 void CheckCollectionWeapons(string root){
  var file=Path.Combine(root,"weapons.json");
  var generic=new[]{
   "Ferrocrystal Greataxe","Legendary Ferrocrystal Great Axe","Barovian's Greatsword",
   "Morninglord’s Sceptre","Nightmother's Dwarven Waraxe","MACABRE REPEATING HEAVY CROSSBOW",
   "Legendary Shining Reliquary Burning Sceptre","Defiled Reliquary Dart","Epic Sworn Silver Rapier",
   "Ethereal Longbow","Legendary Syranian Quarterstaff","Flamesalt Handwraps","Legendary Duergarcraft Kama",
   "Calamitous Maul"
  };
  var keep=new[]{
   "Ferrocrystal Shield","Morninglord's Raiment","Ethereal Ring","Duergarcraft Plate",
   "Ferrocrystal Greataxe of Winter","Carnifex","Green Steel Greataxe","Attuned Bone Greataxe",
   "Legendary Cataclysmic Greataxe","+1 Starter Great Axe"
  };
  var entries=generic.Concat(keep).Select(name=>new QuestCatalog.Entry{
   Name=name,ML=10,Pack="Sample",Quest="Chest",Source="Chest",Kind="Gear"
  }).ToList();
  entries.Add(new QuestCatalog.Entry{Name="Macabre Dagger",ML=10,Quest="Vendor",Source="Vendor",Kind="Dagger"});
  new QuestCatalog{Version=1,Items=entries}.Save(file);
  var cache=EmptyCache(false);
  cache.Rows.AddRange(new[]{Gear(generic[0],10),Gear("Carnifex",10)});
  Load(cache,file);
  var packs=CollectionPack.Build(drops);
  Check(packs.Count==1&&packs[0].Total==keep.Length&&packs[0].Collected==1&&packs[0].Percent==10,
   "Collector excludes owned and missing standard weapons before counting and omits weapon-only packs");
  var pack=packs.Single();
  Check(pack.Groups(false)["Chest"].Select(d=>d.Name).OrderBy(n=>n).SequenceEqual(keep.OrderBy(n=>n))&&
   pack.Groups(true)["Chest"].Count==keep.Length-1,
   "Both Collector lists retain unique gear, shields, armor, crafting bases, raid and starter weapons");
  Check(drops.Count==entries.Count&&drops.Single(d=>d.Name==generic[0]).Exact.Count==1&&db.Rows.Count==2,
   "Collector filtering leaves Quest Search drops and cached inventory intact");
  CommitInventory(new InventoryState(cache,file,root,root,()=>File.OpenRead(file)));
  Get<Button>("Collector").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Check(Controls<TextBlock>(active.Content).Any(t=>t.Text.Contains("Preloaded catalog"))&&
   Controls<TextBlock>(active.Content).Any(t=>t.Text.Contains("1 / 10 collected")),
   "Collector identifies the preloaded catalog while counting only eligible gear");
  active.Float.Close();
 }
 void CheckCollection(string root){
  var file=Path.Combine(root,"collection.json");
  QuestCatalog.Entry Entry(string name,int ml,string source,string pack="Vale")=>
   new QuestCatalog.Entry{Name=name,ML=ml,Quest=source,Source=source,Pack=pack,Kind="Gear"};
  var other=Entry("Gem",0,"Vendor",null);
  other.Other=true;
  new QuestCatalog{Version=1,Items=new List<QuestCatalog.Entry>{
   Entry("Ring",5,"A"),Entry("Ring",5,"B"),Entry("Ring",29,"A"),
   Entry("RING",29,"A"),Entry("Ring",29,"B"),Entry("Boots",5,"B"),other
  }}.Save(file);
  var cache=EmptyCache(false);
  cache.Rows.AddRange(new[]{Gear("ring",5),Gear("Ring",5),Gear("Ring",null),Gear("Gem",0)});
  Load(cache,file);
  var packs=CollectionPack.Build(drops);
  var vale=packs.Single(p=>p.Name=="Vale");
  Check(vale.Total==3&&vale.Collected==1&&vale.Percent==33,
   "Collector counts exact copies once per name and ML across sources");
  var missing=vale.Groups(true);
  Check(missing.Count==2&&missing["A"].Single().Status=="Possible"&&
   missing["B"].Count==2&&missing["B"].First().Status=="Not cached",
   "Collector keeps shared missing drops under each source and removes duplicate rows");
  Check(vale.Groups(false)["A"].Count==2&&vale.Percent==33,
   "Showing collected drops preserves progress");
  var unknown=packs.Single(p=>p.Name=="Unassigned");
  Check(unknown.Percent==100&&unknown.Groups(true).Count==0&&unknown.Groups(false).ContainsKey("Other / Vendor"),
   "Collector recognizes explicit ML zero and unassigned other sources");
  var launch=Get<Button>("Collector");
  Check(launch!=null&&launch.ActualWidth>60,"Collector is available on the narrow Inventory toolbar");
  launch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var pane=active;
  var list=Controls<ListBox>(pane.Content).Single();
  var search=Controls<TextBox>(pane.Content).Single();
  var toggle=Controls<CheckBox>(pane.Content).Single();
  bool Shows(string text)=>Controls<TextBlock>(pane.Content).Any(t=>t.IsVisible&&t.Text.Contains(text));
  search.Text="vAL";
  w.UpdateLayout();
  Check(pane.Label=="Collector"&&list.Items.Count==1&&toggle.IsChecked==true&&
   Controls<Expander>(pane.Content).Count()==2&&Shows("33%"),
   "Collector finds a pack and opens missing sources by default");
  Controls<Expander>(pane.Content).First().IsExpanded=false;
  search.Text="vale";
  Check(!Controls<Expander>(pane.Content).First().IsExpanded,
   "Narrowing a search within the selected pack preserves collapsed quests");
  toggle.IsChecked=false;
  Check(Controls<ItemsControl>(pane.Content).Where(i=>!(i is ListBox)).Sum(i=>i.Items.Count)==5&&Shows("33%"),
   "Collector shows all source rows without changing the meter");
  search.Text="absent";
  Check(Shows("No matching packs")&&!Controls<Expander>(pane.Content).Any(),"Collector clears stale groups on unmatched search");
  search.Clear();list.SelectedIndex=1;toggle.IsChecked=true;
  pane.Float.Opacity=0;pane.Float.ShowActivated=false;pane.Float.ShowInTaskbar=false;
  Detach(pane);
  Load(EmptyCache(false),file);pane.Float.UpdateLayout();
  Check(Shows("Vale")&&Shows("0 / 3 collected")&&list.SelectedIndex==1,"Detached Collector refresh keeps pack and updates ownership");
  list.SelectedIndex=0;
  Load(cache,file);
  Check(Shows("Pack complete")&&Shows("100%"),"Collector explains a completed pack");
  Load(cache,Path.Combine(root,"missing.json"));
  Check(Shows("No catalog")&&list.Items.Count==0,"Collector explains missing catalog and clears old progress");
  File.WriteAllText(file,"[");
  Load(cache,file);
  Check(Shows("Could not load")&&list.Items.Count==0,"Collector handles invalid catalog");
  DockPane(pane);pane.Float.Close();
  Check(!panes.Contains(pane)&&reloadCollector==null,"Collector closes and unsubscribes after docking");
 }
 void CheckPerformancePaths(string root){
  var parser=new Bonus.Parser();
  var known=Gear("Crown of Leaves",5,"Profane Well Rounded");
  var unknown=Gear("Other",5,"Profane Well Rounded");
  foreach(var item in new[]{known,unknown})item.Prepare("World","Tester","Inventory",parser);
  Check(known.Built.All(b=>b.Value==1)&&unknown.Built.All(b=>b.Value==null),
   "Cached bonus parsing keeps item-specific ranks separate");
  Check(parser.ParseLabel("Diamond of Strength +2",false).Label=="Diamond of Strength"&&
   parser.ParseLabel("Diamond of Strength +2",true).Label=="Strength","Socket and gear templates stay independent");
  var worker=ReadInventory(Path.Combine(root,"catalog.json"),root).GetAwaiter().GetResult();
  Check(worker.db!=db&&worker.drops.Count==5&&worker.ordered.Length==worker.db.Rows.Count,
   "Background preparation leaves active snapshot untouched");
  var fresh=EmptyCache(false);
  var exact=Gear("Rider’s Ring",8,"Insightful Strength +4");
  exact.AugmentSlots.Add(new Socket{Effect=new Effect{Name="Diamond of Strength +4"}});
  exact.Prepare("Server / 1","Tester","Inventory");
  var partial=Gear("A Rider’s Ring",3,"Strength +4");
  var present=Gear("Ring",3,"Strength");
  var absent=Gear("Band",3);
  fresh.Rows.AddRange(new[]{partial,exact,present,absent});
  Load(fresh,Path.Combine(root,"optional.json"));
  Quick.Text="rider";
  var previous=grid.ItemsSource;
  Quick.Text="Rider's";
  Check(grid.ItemsSource==previous&&grid.Items.Count==2,"Equivalent name searches reuse grid rows");
  Quick.Text=" Rider's Ring ";
  Check(grid.Items[0]==exact&&grid.Items[1]==partial,"Exact normalized name precedes partial matches");
  SetSort("Strength","Any",true);
  Check(grid.Items[0]==exact&&RankTip(exact).Contains("Socketed augment")&&RankTip(exact).Contains("Insightful"),
   "Tied ranks preserve exact name order and both tooltip sources");
  Quick.Clear();
  Check(grid.Items[2]==present&&grid.Items[3]==absent&&RankTip(absent)==null,
   "Unranked matches precede absent effects");
  query.Gems=false;Filter();
  Check(!RankTip(exact).Contains("Socketed augment")&&exact.RankTies==null,"Socket toggle clears stale rank ties");
  SetSort(null,null,true);
 }
 void CheckFieldEditing(string root){
  var cache=EmptyCache(false);
  var ring=Gear("Ring",9,"Insightful Strength +5","Mythic Weapon Boost +2");
  var belt=Gear("Belt",4);
  const string world="Server / 1";
  string key=cache.KeyForLabel(world);
  ring.AccountKey=belt.AccountKey=key;
  cache.Rows.AddRange(new[]{ring,belt});
  Load(cache,Path.Combine(root,"optional.json"));
  Check(ReadQueries()==null,"Start with an isolated query file");

  ComboBox Picker(Rule r,string option)=>Controls<ComboBox>(last[r]).Single(b=>b.Items.Contains(option));
  bool Blank(Rule r,string field,string op)=>r.Field==field&&r.AccountKey==null&&r.BonusType=="All"&&
   r.Value==""&&r.Amount==null&&r.Op==op;
  foreach(var layout in new[]{Stacked,Left}){
   Box("LayoutMode").SelectedItem=layout;
   var effect=Rule.Make("Effect","Strength","at least","5","Insightful");
   Apply(new Query{Root=Rule.Group(false,effect)},null);
   Check(grid.Items.Cast<Item>().SequenceEqual(new[]{ring})&&Controls<TextBox>(last[effect]).Single().Text=="5",
    layout+" ranked effect shows only Ring");
   Picker(effect,"Minimum level").SelectedItem="Minimum level";
   Check(Blank(effect,"Minimum level","is")&&Controls<TextBox>(last[effect]).Single().Text==""&&
    !query.Root.Valid(lists,library)&&grid.Items.Count==0&&Get<TextBlock>("RuleCount").Text=="Incomplete rules",
    layout+" numeric switch clears the rank and shows incomplete results");
   Picker(effect,"Effect").SelectedItem="Effect";
   Check(Blank(effect,"Effect","any rank")&&Equals(Picker(effect,"Present").SelectedItem,"Present")&&
    !Controls<TextBox>(last[effect]).Any()&&grid.Items.Count==0,layout+" Effect returns to Present without a rank");
   Picker(effect,"Mythic boost").SelectedItem="Mythic boost";
   Check(Blank(effect,"Mythic boost","+1 / +2")&&!Controls<TextBox>(last[effect]).Any()&&
    grid.Items.Cast<Item>().SequenceEqual(new[]{ring}),layout+" Mythic preset hides value and matches Ring");
   Picker(effect,"Item name").SelectedItem="Item name";
   Check(Blank(effect,"Item name","is")&&Controls<ComboBox>(last[effect]).Single(b=>b.IsEditable).Text==""&&
    grid.Items.Count==0,layout+" switching to text requires a new value");
  }

  var account=Rule.Make("Server / account",world);
  account.AccountKey=key;
  var nested=Rule.Group(true,account,Rule.Make("Minimum level","9","above"));
  Store("Original",new Query{World=world,AccountKey=key,Root=Rule.Group(false,nested)});
  var bytes=File.ReadAllBytes(QueriesFile);
  Check(ReadQueries()==null,"Read a saved nested account rule");
  Apply(PrepareQuery("Original",m=>false),"Original");
  var group=query.Root.Children.Single();
  var leaf=group.Children[0];
  Draw();
  Check(Equals(Picker(leaf,"Server / account").SelectedItem,"Server / account")&&leaf.AccountKey==key&&
   leaf.Value==world&&grid.Items.Count==2,"Redraw retains legacy account choice and identity");
  Picker(leaf,"is present").SelectedItem="is present";
  Check(leaf.AccountKey==key&&leaf.Value==world,"Operator-only change keeps hidden account data");
  Picker(leaf,"Minimum level").SelectedItem="Minimum level";
  Check(Blank(leaf,"Minimum level","is")&&!query.Root.Valid(lists,library)&&grid.Items.Count==0&&
   bytes.SequenceEqual(File.ReadAllBytes(QueriesFile)),"Incomplete numeric edit leaves saved bytes unchanged");
  Apply(PrepareQuery("Original",m=>false),"Original");
  group=query.Root.Children.Single();
  leaf=group.Children[0];
  var sibling=group.Children[1];
  Picker(leaf,"Item name").SelectedItem="Item name";
  Check(Blank(leaf,"Item name","is")&&group.Any&&group.Children.SequenceEqual(new[]{leaf,sibling})&&
   query.AccountKey==key&&query.World==world&&saved["Original"].Root.AccountRules().Single().AccountKey==key,
   "Field change clears only the leaf identity and preserves scope, siblings and original");
  var editor=Controls<ComboBox>(last[leaf]).Single(b=>b.IsEditable);
  editor.ApplyTemplate();editor.SelectedItem="Belt";
  Check(query.Root.Valid(lists,library)&&grid.Items.Cast<Item>().SequenceEqual(new[]{belt}),"Completed edit matches Belt");
  var expected=serializer.Serialize(query);
  Store("Edited",query);
  Check(ReadQueries()==null,"Reopen both saved queries");
  Apply(PrepareQuery("Edited",m=>false),"Edited");
  Check(serializer.Serialize(query)==expected&&grid.Items.Cast<Item>().SequenceEqual(new[]{belt})&&
   saved["Original"].Root.AccountRules().Single().AccountKey==key,"Edited query round-trips without changing the original");
  Apply(new Query(),null);
 }
 void CheckRuleBoundaries(){
  var levels=new[]{Gear("Below",8),Gear("Exact",9),Gear("Above",10),Gear("Unknown",null)};
  var ceiling=Rule.Make("Minimum level","9","at most");
  Check(levels.Where(x=>ceiling.Accept(x,true,library)).Select(x=>x.Name).SequenceEqual(new[]{"Below","Exact"}),
   "Upper bound includes equality and excludes unknown levels");

  // The same account label now belongs to another copy of the same item.
  var moved=Gear("Ring",9);
  moved.World="Server / 2";moved.AccountKey="original";
  var reused=Gear("Ring",9);
  reused.AccountKey="other";
  var scoped=new Query{World="Server / 1",AccountKey="original"};
  Check(scoped.Accept(moved,library)&&!scoped.Accept(reused,library),"Stable account key wins over a reused display label");
  var other=Gear("Ring",9);
  other.Owner="Other";
  var owner=new Query{Owner="Tester"};
  Check(owner.Accept(reused,library)&&!owner.Accept(other,library),"Owner excludes other characters with identical gear");

  var either=Rule.Group(true,Rule.Group(false),Rule.Make("Item name","Exact"));
  Check(either.Accept(levels[1],true,library)&&!either.Accept(levels[0],true,library),
   "Empty subgroup cannot satisfy Match any");

  var lower=Rule.Make("Mythic boost","","+1 / +2");
  Check(lower.Accept(Gear("Lower",9,"Mythic Weapon Boost +2"),true,library)&&
   !lower.Accept(Gear("Higher",9,"Mythic Weapon Boost +3"),true,library),"Lower Mythic band excludes +3");

  var outside=Rule.Make("Expansion / pack","Vale","is not");
  var mapped=Gear("Mapped",9);
  mapped.Packs.Add("Sharn");
  Check(outside.Accept(mapped,true,library),"Negative pack filter accepts a known different pack");
 }
 void CheckRules(){
  var strength=Bonus.Read("Insightful Strength +4");
  Check(strength.Explicit&&strength.Type=="Insightful"&&strength.Label=="Strength"&&strength.Value==4,
   "Explicit type and rank parsed separately");
  var percent=Bonus.Read("Fortification +125%");
  Check(percent.Label=="Fortification"&&percent.Value==125&&percent.Type=="Enhancement","Percentage preserves displayed rank");
  var inline=Bonus.Read("Jump: +3 Exceptional Bonus");
  Check(inline.Label=="Jump"&&inline.Value==3&&inline.Explicit&&inline.Type=="Exceptional","Inline bonus recognized");
  Check(Bonus.Read("Unlisted Trait").Type=="Unknown","Unmapped effect stays unknown");
  var item=Gear("Band",9,"Insightful Strength +4","Quality Strength +4","Dexterity +6");
  item.Description="Wisdom +99";
  item.AugmentSlots.Add(new Socket{Effect=new Effect{Name="Diamond of Constitution +5",
   SubEffects=new List<Effect>{new Effect{Name="Quality Intelligence +1"}}}});
  item.Prepare("Server / 1","Tester","Inventory");
  Check(Nested().Accept(item,true,library)&&!Nested().Accept(Gear("Band",8,"Insightful Strength +4"),true,library),
   "Nested Match any stays constrained by parent Match all");
  Check(Nested().Accept(Gear("Band",9,"Insightful Dexterity +1"),true,library)&&!Nested().Accept(Gear("Band",9,"Dexterity +1"),true,library),
   "Second branch accepts only the requested type");
  Check(Rule.Make("Effect","Strength","at least","4","Quality").Accept(item,true,library)&&
   !Rule.Make("Effect","Strength","above","4").Accept(item,true,library),"Inclusive and exclusive numeric thresholds");
  Check(Rule.Make("Effect","Wisdom","absent").Accept(item,true,library),"Flavor text cannot satisfy an effect rule");
  var gem=Rule.Make("Effect","Constitution","is","5");
  Check(gem.Accept(item,true,library)&&!gem.Accept(item,false,library),"Socketed gem follows augment switch");
  Check(Rule.Make("Effect","Intelligence",type:"Quality").Accept(item,true,library),"Structured augment subeffect searchable");
  Check(Rule.Make("Effect","Constitution","absent").Accept(item,false,library)&&!Rule.Make("Effect","Constitution","absent").Accept(item,true,library),
   "Absence respects socket scope");
  var rounded=Gear("Sample",15,"Profane Well Rounded +2");
  Check(rounded.Built.Count(b=>b.Type=="Profane"&&b.Value==2)==7&&Rule.Make("Effect","Charisma").Accept(rounded,true,library),
   "All-ability effect includes six individual abilities");
  Check(Gear("Sample",15,"Profane Well Rounded").Built.All(b=>!b.Value.HasValue),"No rank guessed from ML alone");
  Check(!Rule.Make("Minimum level","5","below").Accept(Gear("Unknown",null),true,library),"Unknown level cannot pass numeric comparison");
  var threshold=Rule.Group(false,Rule.Make("Minimum level","9","at least"),
   Rule.Group(true,Rule.Make("Effect","Strength"),Rule.Make("Effect","Dexterity")));
  var candidates=new[]{Gear("Exact",9,"Strength +2"),Gear("Above",10,"Dexterity +1"),
   Gear("Unknown",null,"Strength +2"),Gear("Below",8,"Dexterity +1"),Gear("Sibling",9,"Wisdom +3")};
  var matches=candidates.Where(x=>threshold.Accept(x,true,library)).Select(x=>x.Name).ToArray();
  Check(matches.SequenceEqual(new[]{"Exact","Above"}),"Nested threshold expected [Exact, Above] actual ["+string.Join(", ",matches)+"]");
  Check(!Rule.Make("Expansion / pack","Pack","is not").Accept(item,true,library),"Unassigned pack excluded from negative pack comparison");
  var old=Rule.Make("Equipment slot","Armor");old.Upgrade();
  Check(old.Value=="Chest","Legacy Armor query upgrades to Chest");
  var low=Gear("Low",9,"Strength +2");
  var none=Gear("None",9);
  sortEffect="Strength";sortBonus="Any";highFirst=true;
  var rows=OrderResults(new List<Item>{none,low,item});
  Check(rows.First()==item&&item.SortRank==4&&item.RankDisplay.Contains("Quality")&&item.RankDisplay.Contains("Insightful"),
   "Highest rank displays all tied bonus types");
  highFirst=false;
  Check(OrderResults(rows).SequenceEqual(new[]{low,item,none}),"Ascending effect sort keeps absent effects last");
  sortEffect=sortBonus=null;
 }
 void CheckContracts(){
  Scenario("Validation policies");
  var options=Fields.Names.ToDictionary(n=>n,n=>new[]{"Known"});
  foreach(var field in Fields.Names){
   var leaf=Rule.Make(field);
   leaf.Value=leaf.Numeric?"0":"Known";
   Check(leaf.WellFormed()&&leaf.Valid(options,library),"Saved and active defaults for "+field);
  }
  var missing=Rule.Make("Character","Away");
  Check(missing.WellFormed()&&!missing.Valid(options,library),"Absent choice remains readable but cannot run");
  options["Character"]=new[]{"Away"};
  Check(missing.Valid(options,library),"Returning choice restores validity");
  foreach(var value in new[]{"-1","2147483648","","bad"}){
   var level=Rule.Make("Minimum level",value);
   var rank=Rule.Make("Effect","Known","above",value);
   Check(!level.WellFormed()&&!level.Valid(options,library)&&!rank.WellFormed()&&!rank.Valid(options,library),
    "Reject invalid numeric threshold and rank ["+value+"]");
  }
  foreach(var bad in new[]{Rule.Make("Future"),Rule.Make("Character","Known","future"),
   Rule.Make("Effect","Known",type:"future")}){
   Check(!bad.WellFormed()&&!bad.Valid(options,library),"Invalid rule rejected by both policies for "+bad.Field);
  }
  var group=Rule.Group(false,Rule.Make("Quantity",op:"is missing"),Rule.Group(true,Rule.Make("Effect","Known","absent")));
  Check(group.WellFormed()&&group.Valid(options,library),"Presence and absent effect need no numeric input");
  var old=Copy(new Query{Root=Rule.Group(false,Rule.Make("Equipment slot","Armor"))});
  old.Root.Upgrade();options["Equipment slot"]=new[]{"Chest"};
  Check(old.Root.WellFormed()&&old.Root.Valid(options,library),"Legacy slot upgrades before validation");

 }
 internal static void CheckMatches(string root){
  Scenario("Match collection");
  var library=new EffectCatalog(root);
  var exceptions=new List<ExceptionKey>();
  var exact=Gear("Ring",5);
  var partial=Gear("Amber Ring",5);
  var other=Gear("Band",5);
  var hidden=Gear("Hidden Ring",5);
  hidden.ItemType="Augment";hidden.Prepare("Server / 1","Tester","Inventory");
  var outside=Gear("Outside Ring",5);outside.Prepare("Server / 1","Tester","Equipped");
  var rows=new[]{partial,other,hidden,outside,exact};
  foreach(var item in rows)item.SearchName=item.Name;
  var excluded=new HashSet<Exclusion>{Exclusion.Augment};
  var query=new Query{Place="Inventory"};
  var hits=InventoryMatches.Collect(rows,"ring",excluded,exceptions,query,library,null);
  Check(hits.Visible.SequenceEqual(new[]{exact,partial})&&hits.Hidden.SequenceEqual(new[]{hidden})&&hits.FilteredCount==3,
   "Exact matches lead and the denominator includes eligible non-name matches");
  var exception=new ExceptionKey{Name=hidden.Name,ML=5};
  exceptions.Add(exception);
  hits=InventoryMatches.Collect(rows,"ring",excluded,exceptions,query,library,null);
  Check(hits.Visible.SequenceEqual(new[]{exact,partial,hidden})&&hits.Hidden.Count==0&&hits.FilteredCount==4,
   "An exemption moves the hidden item and updates the denominator");
  exceptions.Clear();
  exact.EquipsTo=new[]{"Finger"};
  var quick=new QuickSelection(new HashSet<string>{"Finger"},new HashSet<Exclusion>{Exclusion.Augment},5,5);
  hits=InventoryMatches.Collect(rows,"",excluded,exceptions,query,library,quick);
  Check(hits.Visible.SequenceEqual(new[]{exact})&&hits.Hidden.SequenceEqual(new[]{hidden})&&hits.FilteredCount==1,
   "Quick filters combine slots and categories at the inclusive level boundary");
  var range=new QuickSelection(new HashSet<string>(),new HashSet<Exclusion>(),5,5);
  Check(range.Accept(exact)&&!range.Accept(Gear("Unknown",null))&&!range.Accept(Gear("Low",4))&&!range.Accept(Gear("High",6)),
   "A restricted range excludes absent and out-of-range levels");
  hits=InventoryMatches.Collect(Array.Empty<Item>(),"",excluded,exceptions,query,library,null);
  Check(hits.Visible.Count==0&&hits.Hidden.Count==0&&hits.FilteredCount==0,"Empty input clears all match counts");
 }
 void CheckFiltering(string root){
  var gear=Gear("Vest",5);
  gear.EquipsTo=new[]{"Armor"};
  gear.AugmentSlots.Add(new Socket{Effect=new Effect{Name="Diamond of Strength +2"}});
  gear.Prepare("Server / 1","Tester","Inventory");
  var crafted=Gear("Craft",8,"Cannith Crafting - Prefix Slot");
  crafted.ItemType="Armor";crafted.TreasureType="Random";crafted.EquipsTo=new[]{"Armor"};
  crafted.Prepare("Server / 1","Tester","Inventory");
  Check(crafted.Category==Exclusion.None&&crafted.Slot=="Chest","Crafted gear exempt from random loot exclusion");
  var random=Gear("Random",5);random.ItemType="Armor";random.TreasureType="Random";
  random.Prepare("Server / 1","Tester","Inventory");
  Check(random.Category==Exclusion.Random,"Random unbound gear classified separately");
  Item Loose(int ml){
   var x=Gear("Stone",ml);x.ItemType="Augment";x.Prepare("Server / 1",null,"Shared bank");return x;
  }
  var cache=EmptyCache(false);
  cache.Rows.AddRange(new[]{gear,crafted,random,Loose(5),Loose(5),Loose(8),Gear("Unknown",null)});
  foreach(var pair in switches)pair.Value.IsChecked=pair.Key==Exclusion.Augment||pair.Key==Exclusion.Random;
  Load(cache,Path.Combine(root,"optional.json"));
  Check(grid.Items.Count==3&&hiddenRows.Count==4,"Hidden category counts and inventory agree");
  var advanced=new Query{Root=Rule.Group(false,Rule.Make("Effect","Strength"))};
  Apply(advanced,null);
  Check(grid.Items.Count==1&&grid.Items[0]==gear,"Hiding loose augments preserves socketed gear matches");
  quickCategories.Add(Exclusion.Augment);ChooseMode(true);
  Check(grid.Items.Count==0&&hiddenRows.Count==3,"Explicit Quick type respects hidden categories");
  var key=new ExceptionKey{Name="Stone",ML=5};
  Check(ChangeException(key,true)&&grid.Items.Count==2&&hiddenRows.Count==1,"Always Show restores every exact copy only");
  exceptions.Clear();ReadExceptions();
  Check(Exempt(Loose(5))&&!Exempt(Loose(8))&&!Exempt(Gear("Other",5)),"Persisted exception covers future copies by name and level");
  Quick.Text="Vest";
  Check(grid.Items.Count==0,"Name search still narrows Always Show results");
  Quick.Clear();
  Check(ChangeException(key,false)&&grid.Items.Count==0,"Removing exception restores exclusion");
  quickSlots.Add("Chest");minML.Value=5;maxML.Value=5;Filter();
  Check(grid.Items.Count==1&&grid.Items[0]==gear&&hiddenRows.Count==2,"Quick slot and category union respects exact ML range");
  ClearQuick();minML.Value=5;Filter();
  Check(grid.Items.Count==2&&!grid.Items.Cast<Item>().Any(x=>x.MinimumLevel==null),"Restricted ML range excludes unknown levels");
  ChooseMode(false);
  Check(grid.Items.Count==1&&grid.Items[0]==gear,"Advanced query survives Quick mode");
  ClearQuick();Apply(new Query(),null);
 }
 void CheckViews(){
  var ml=grid.Columns.Single(c=>ColumnKey(c)=="MinimumLevel");
  var owner=grid.Columns.Single(c=>ColumnKey(c)=="Owner");
  ml.DisplayIndex=0;ml.Width=92;owner.Visibility=Visibility.Collapsed;
  grid.Items.SortDescriptions.Add(new SortDescription("MinimumLevel",ListSortDirection.Descending));
  Check(SaveView("Levels"),"Save column view");
  ApplyView(original);ReadViews();
  Check(ml.DisplayIndex==0&&ml.Width.Value==92&&owner.Visibility==Visibility.Collapsed,
   "Column order, width and visibility survive disk round trip");
  Check(grid.Items.SortDescriptions.Single().PropertyName=="MinimumLevel"&&ml.SortDirection==ListSortDirection.Descending,
   "Saved column sort and direction restored");
  SetSort("Strength","Any",false);
  Check(SaveView("Ranked"),"Save effect view");
  ApplyView(original);ReadViews();
  Check(sortEffect=="Strength"&&sortBonus=="Any"&&rankColumn.Visibility==Visibility.Visible&&
   rankColumn.SortDirection==ListSortDirection.Ascending,"Saved effect sort restores rank column and direction");
  var legacy=views.Saved.First();
  legacy.Columns.Insert(0,new ColumnState{Id="RemovedColumn",Width=50,Visible=true});
  legacy.Sorts.Add(new SortDescription("RemovedColumn",ListSortDirection.Ascending));
  ApplyView(legacy);
  Check(ml.DisplayIndex==0&&grid.Items.SortDescriptions.Count==1&&rankColumn.Visibility==Visibility.Collapsed,
   "Retired column and sort ignored in older view");
  ApplyView(original);
 }
 static int ConvertFixture(string folder,string output)=>ConvertFixture(folder,output,out _);
 static int ConvertFixture(string folder,string output,out string diagnostic){
  var exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DDO-Strongbox-Catalog-Converter.exe");
  var start=new ProcessStartInfo(exe,$"--convert \"{folder}\" \"{output}\""){
   UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true
  };
  using(var process=Process.Start(start)){
   var stderr=process.StandardError.ReadToEndAsync();
   if(!process.WaitForExit(30000)){process.Kill();throw new TimeoutException("Converter timed out");}
   diagnostic=stderr.GetAwaiter().GetResult();
   return process.ExitCode;
  }
 }
 void CheckConversion(string root){
  string folder=Path.Combine(root,"Builder"),data=Path.Combine(folder,"DataFiles");
  Directory.CreateDirectory(Path.Combine(data,"Items"));
  var file=Path.Combine(data,"Items","gear.item");
  var output=Path.Combine(root,"catalog.json");
  File.WriteAllText(Path.Combine(data,"Quests.xml"),@"<Quests>
   <Quest><Name>Vault</Name><AdventurePack>Short</AdventurePack></Quest>
   <Quest><Name>Vault, Lower</Name><AdventurePack>Long</AdventurePack></Quest>
   </Quests>");
  File.WriteAllText(Path.Combine(data,"ItemBuffs.xml"),
   "<Buffs><Buff><Type>SamplePower</Type><Effect><Bonus>Equipment</Bonus></Effect></Buff></Buffs>");
  const string xml=@"<Items>
   <Item><Name>Ring</Name><MinLevel>5</MinLevel><DropLocation>Vault, Lower, Chest</DropLocation>
    <Buff><Type>SamplePower</Type><Value1>3</Value1></Buff>
    <Buff><Type>AbilityBonus</Type><Item>Strength</Item><BonusType>Quality</BonusType><Value1>2</Value1></Buff>
    <Buff><Type>Conditional</Type><Requirements/></Buff>
    <Description1>Wisdom +99</Description1></Item>
   <Item><Name>Ring</Name><MinLevel>8</MinLevel><DropLocation>Vault</DropLocation></Item>
   <Item><Name>Belt</Name><MinLevel>1</MinLevel><DropLocation>Long, Vendor</DropLocation></Item>
   <Item><Name>Boots</Name><MinLevel>0</MinLevel><DropLocation>Vaulted</DropLocation></Item>
   <Item><Name>Unknown</Name><MinLevel>3</MinLevel></Item>
   </Items>";
  File.WriteAllText(file,xml);
  Check(ConvertFixture(folder,output)==0&&File.ReadAllText(file)==xml,"Compiled converter accepts paths with spaces and preserves source");
  var catalog=QuestCatalog.Read(output);
  var first=catalog.Items.Single(x=>x.Name=="Ring"&&x.ML==5);
  Check(catalog.Items.Count==5&&first.Quest=="Vault, Lower"&&first.Pack=="Long"&&!first.Other,
   "Longest complete quest label wins and all records survive");
  Check(catalog.Items.Any(x=>x.Name=="Belt"&&x.Other&&x.Pack=="Long")&&
   catalog.Items.Any(x=>x.Name=="Boots"&&x.Other&&x.Pack==null)&&catalog.Items.Any(x=>x.Quest=="Unknown source"),
   "Exact pack fallback, unmatched prefix and empty location kept distinct");
  Check(first.Effects.Count==2&&first.Effects.Any(e=>e.FromDefinition&&e.Bonus=="Equipment")&&
   first.Effects.Any(e=>!e.FromDefinition&&e.Bonus=="Quality"),"Definitions and explicit bonuses imported without conditional or description text");
  var cache=EmptyCache(false);
  Item exact=Gear("Ring",5,"Sample Power +3"),
      variant=Gear("Ring",8),possible=Gear("Ring",null);
  cache.Rows.AddRange(new[]{exact,variant,possible});
  Load(cache,output);
  var drop=drops.Single(d=>d.Name=="Ring"&&d.ML==5);
  Check(drop.Exact.Single()==exact&&drop.Possible.Single()==possible&&possible.Packs.Count==0&&
   exact.Packs.SetEquals(new[]{"Long"})&&variant.Packs.SetEquals(new[]{"Short"}),"Exact ML assigns packs while missing ML remains possible");
  Check(exact.Built.Any(b=>b.Label=="Sample Power"&&b.Type=="Equipment"&&b.V2Type&&!b.V2),
   "Unambiguous catalog evidence fills unknown type with provenance");
  Check(exact.Built.Any(b=>b.Label=="Strength"&&b.Value==2&&b.V2)&&variant.Built.Length==0&&possible.Built.Length==0,
   "Supplemental effects stay on exact name and ML");
  var prior=File.ReadAllBytes(output);
  var converter=System.Reflection.Assembly.LoadFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DDO-Strongbox-Catalog-Converter.exe"));
  var run=converter.GetType("Converter").GetMethod("Run",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
  var message=(string)run.Invoke(null,new object[]{folder,Path.Combine(root,"instructions.json")});
  Check(message.Contains(Converted)&&message.Contains("Settings")&&message.Contains("Refresh"),
   "Conversion explains how to activate the saved catalog");
  var single=Path.Combine(root,"Single");
  Directory.CreateDirectory(Path.Combine(single,"Items"));
  File.Copy(Path.Combine(data,"Quests.xml"),Path.Combine(single,"Quests.xml"));
  File.WriteAllText(Path.Combine(single,"Items","one.item"),"<Items><Item><Name>Ring</Name><MinLevel>1</MinLevel><DropLocation>Vault; Vault, Lower</DropLocation></Item></Items>");
  var summary=(string)run.Invoke(null,new object[]{single,Path.Combine(root,"single.json")});
  Check(summary.StartsWith("1 item "),"Converter reports one item for a single record with two quests");
  File.WriteAllText(Path.Combine(data,"Quests.xml"),@"<Quests>
   <Quest><Name>Vault</Name><EpicName>Return, Vault</EpicName><AdventurePack>Short</AdventurePack></Quest>
   <Quest><Name>Vault, Lower</Name><AdventurePack>Long</AdventurePack></Quest>
   </Quests>");
  File.WriteAllText(file,xml.Replace("Vault, Lower, Chest","Return, Vault, Chest"));
  var epic=Path.Combine(root,"epic.json");
  Check(ConvertFixture(folder,epic)==0&&QuestCatalog.Read(epic).Items.Any(x=>
   x.Name=="Ring"&&x.ML==5&&x.Quest=="Return, Vault"&&x.Pack=="Short"&&!x.Other),
   "Epic quest label with comma uses its original quest pack");
  File.WriteAllText(file,xml.Replace("Vault, Lower, Chest",
   "Vault, Lower, Chest; Return, Vault, Chest; Vault; vault; Vaulted; Unknown vendor"));
  var multi=Path.Combine(root,"multi.json");
  Check(ConvertFixture(folder,multi)==0,"Multi-source conversion succeeds");
  var multiCache=EmptyCache(false);
  var owned=Gear("Ring",5);
  multiCache.Rows.Add(owned);
  var indexed=new InventoryState(multiCache,multi,root);
  var links=indexed.drops.Where(d=>d.Name=="Ring"&&d.ML==5).ToList();
  Check(links.Count==3&&owned.Quests.SetEquals(new[]{"Vault, Lower","Return, Vault","Vault"})&&
   owned.Packs.SetEquals(new[]{"Long","Short"})&&links.All(d=>d.Exact.Single()==owned),
   "Index each verified quest once including commas and secondary packs");
  var shortPack=CollectionPack.Build(links).Single(p=>p.Name=="Short");
  Check(shortPack.Total==1&&shortPack.Collected==1&&shortPack.Groups(false).Count==2&&indexed.localCatalog.Items.Count==5,
   "Two quests in one pack contribute just one owned item");
  CommitInventory(indexed);
  OpenPane("quest",LootWindow);
  var host=(DockPanel)((Border)active.Content).Child;
  var search=host.Children.OfType<WrapPanel>().Single().Children.OfType<TextBox>().Single();
  var results=host.Children.OfType<Grid>().Single().Children.OfType<DataGrid>().Single();
  search.Text="Ring";reloadQuest();
  Check(results.Items.Count==2&&results.Items.Cast<Drop>().Count(d=>d.ML==5)==1,"Item search keeps distinct levels without duplicate locations");
  search.Text="Return, Vault";reloadQuest();
  Check(results.Items.Cast<Drop>().Single().Exact.Single()==owned,"Secondary quest search shows the owned copy");
  active.Float.Close();
  var legacy=QuestCatalog.Read(multi);
  legacy.Locations=null;
  legacy.Save(multi);
  var oldIndex=new InventoryState(EmptyCache(false),multi,root);
  Check(oldIndex.drops.Count(d=>d.Name=="Ring"&&d.ML==5)==2,
   "Older catalogs only infer secondary quests established by another primary record");
  var reviewed=Path.Combine(root,"reviewed.json");
  File.WriteAllText(reviewed,@"{""Version"":1,""Locations"":[
   {""label"":""Hill"",""pack"":""North""},{""label"":""Vault, Lower"",""pack"":""South""}],
   ""Items"":[{""Name"":""Coin"",""Kind"":""Gear"",""ML"":4,""Quest"":""Hill"",""Pack"":""North"",
    ""Source"":""Hill and Vault, Lower end chest"",""AdditionalQuests"":[""Vault, Lower"",""hill"",""Vault, Lower""]},
   {""Name"":""Key"",""Kind"":""Gear"",""ML"":4,""Quest"":""Hill"",""Pack"":""North"",
    ""Source"":""Hill; Vault, Lower, chest"",""AdditionalQuests"":[""Vault, Lower""]},
   {""Name"":""Gem"",""Kind"":""Gear"",""ML"":4,""Quest"":""Hill"",""Pack"":""North"",
    ""Source"":""Hill, turn in after Vault, Lower"",""AdditionalQuests"":[""Vault"",""Vault, Lower, chest""]}]}");
  var reviewedCache=EmptyCache(false);
  var coin=Gear("Coin",4);
  reviewedCache.Rows.Add(coin);
  var known=new InventoryState(reviewedCache,reviewed,root);
  Check(known.drops.Count==5&&coin.Quests.SetEquals(new[]{"Hill","Vault, Lower"})&&
   coin.Packs.SetEquals(new[]{"North","South"})&&known.drops.Single(d=>d.Name=="Coin"&&d.Secondary).Source=="Hill and Vault, Lower end chest",
   "Reviewed quest links preserve source prose and assign the exact destination pack");
  Check(known.drops.Count(d=>d.Name=="Key")==2&&known.drops.Count(d=>d.Name=="Gem")==1&&
   CollectionPack.Build(known.drops).Single(p=>p.Name=="South").Collected==1,
   "Reviewed links deduplicate parsed locations and reject partial names and reward prose");
  File.WriteAllText(file,xml.Replace("Vault, Lower, Chest","Return, Vault, Chest"));
  var app=Path.Combine(root,"Portable");
  Directory.CreateDirectory(app);
  var adjacent=Path.Combine(app,"DDOBuilderV2");
  Directory.Move(folder,adjacent);
  var missing=Path.Combine(root,"absent.json");
  InventoryState Probe(string path,Func<Stream> embedded=null,string choice=BuiltIn)=>
   new InventoryState(EmptyCache(false),path,root,app,embedded,choice);
  var imported=Probe(missing);
  Check(imported.drops.Count==5&&imported.drops.Any(d=>d.Quest=="Return, Vault")&&
   imported.catalogStatus.StartsWith("DDOBuilderV2")&&!File.Exists(missing)&&
   !Directory.Exists(QuestCatalog.Images(missing)),"Adjacent Builder data loads without writing a catalog or icons");
  Check(Probe(output).drops.Any(d=>d.Quest=="Vault, Lower"),"Existing local catalog wins over adjacent Builder");
  var privateState=Probe(output,()=>File.OpenRead(epic));
  Check(privateState.catalogStatus.StartsWith("Preloaded")&&privateState.drops.Any(d=>d.Quest=="Return, Vault"),
   "Bundled preload takes priority over existing catalog");
  var broken=Probe(output,()=>new MemoryStream(new byte[]{123}));
  Check(broken.drops.Count==5&&broken.db.Notes.Count>0&&broken.catalogStatus.StartsWith("Local"),
   "Damaged preload reports a warning and falls back to local catalog");
  var bad=Path.Combine(root,"bad-catalog.json");
  File.WriteAllText(bad,"{");
  var converted=Probe(output,()=>File.OpenRead(epic),Converted);
  Check(converted.catalogStatus.StartsWith("Local")&&converted.drops.Any(d=>d.Quest=="Vault, Lower"),
   "Explicit converted choice overrides the built-in catalog");
  var automatic=Probe(output,()=>File.OpenRead(output),Automatic);
  Check(automatic.catalogStatus.StartsWith("DDOBuilderV2")&&automatic.drops.Any(d=>d.Quest=="Return, Vault"),
   "Automatic import reads Builder before the converted and bundled catalogs");
  foreach(string path in new[]{missing,bad}){
   var recovery=Probe(path,()=>File.OpenRead(epic),Converted);
   Check(recovery.catalogStatus.StartsWith("Preloaded")&&recovery.catalogStatus.Contains("warning")&&
    recovery.db.Notes.Any(n=>n.Contains("Local")),"Missing or broken selection warns and uses built-in data");
  }
  var fallback=Probe(bad);
  Check(fallback.drops.Count==5&&fallback.db.Notes.Count>0&&File.ReadAllText(bad)=="{",
   "Damaged local catalog remains untouched during automatic import");
  Directory.Move(adjacent,folder);
  var noBuilder=Probe(output,()=>File.OpenRead(epic),Automatic);
  Check(noBuilder.catalogStatus.StartsWith("Preloaded")&&noBuilder.db.Notes.Any(n=>n.Contains("DDOBuilderV2")),
   "Missing Builder falls back to built-in before converted");
  Check(Probe(missing).drops.Count==0,"Missing optional sources leave catalog empty");
  File.WriteAllText(file,xml.Replace("<MinLevel>5</MinLevel>",""));
  var invalid=File.ReadAllBytes(file);
  Check(ConvertFixture(folder,output,out var diagnostic)==1&&File.ReadAllBytes(output).SequenceEqual(prior),
   "Invalid import preserves the previous catalog byte for byte");
  Check(diagnostic.Contains("MinLevel")&&invalid.SequenceEqual(File.ReadAllBytes(file)),
   "Converter identifies missing MinLevel and leaves invalid source untouched");
  File.WriteAllText(file,xml.Replace("<MinLevel>5</MinLevel>","<MinLevel>6</MinLevel>"));
  var repaired=File.ReadAllBytes(file);
  Check(ConvertFixture(folder,output)==0&&File.ReadAllBytes(file).SequenceEqual(repaired),
   "Repaired input converts to the same destination without changing source bytes");
  var retry=QuestCatalog.Read(output);
  Check(retry.Items.Count==5&&retry.Items.Any(x=>x.Name=="Ring"&&x.ML==6)&&!retry.Items.Any(x=>x.ML==5),
   "Retry replaces the previous level with the repaired value");
  Check(ConvertFixture(folder,Path.Combine(root,"wrong.txt"))==2,"Converter rejects invalid output extension");
 }
 void CheckAliasIsolation(string root){
  Scenario("Catalog isolation");
  var a=new EffectCatalog(Path.Combine(root,"original"));
  var b=new EffectCatalog(Path.Combine(root,"alternate"));
  var left=Gear("Left",1,"Strength +3");
  var right=Gear("Right",1,"Strength +3");
  a.Build(new List<Item>{left},null);
  b.Change("Strength","Intermediate",null);
  b.Change("Intermediate","Wisdom",null);
  b.Build(new List<Item>{right},null);
  var original=new Dictionary<string,string[]>{{"Effect",new[]{"Strength"}}};
  var mapped=new Dictionary<string,string[]>{{"Effect",new[]{"Wisdom"}}};
  var q=new Query{Root=Rule.Group(false,Rule.Make("Effect","Strength"))};
  Check(q.Root.Valid(original,a)&&q.Accept(left,a),"Original catalog matches Strength");
  Check(q.Root.Valid(mapped,b)&&!q.Root.Valid(original,b)&&q.Accept(right,b),"Alternate catalog follows a chained alias");
  Check(q.Root.Valid(original,a)&&q.Accept(left,a),"Evaluating B leaves A validation and matching intact");
  Check(q.Root.Valid(mapped,b)&&q.Accept(right,b),"Evaluating A leaves B intact");
  var picker=new EffectPicker(new[]{"Wisdom","Dexterity"},null,v=>{},w.Resources,catalog:b);
  picker.Search.Text="Strength";
  Check(picker.Choices.Items.Cast<string>().SequenceEqual(new[]{"Wisdom"}),"Picker searches chained aliases in its catalog");
  b.Change("Strength",null,null);
  b.Build(new List<Item>{right},null);
  Check(q.Accept(left,a)&&q.Accept(right,b)&&!q.Root.Valid(mapped,b),"Resetting B leaves A intact and updates B");
 }
 void CheckMappings(string root){
  CheckAliasIsolation(root);
  Scenario("Mappings");
  var item=Gear("Test",1,"Custom Stat +4","Insightful Strength +3");
  var items=new List<Item>{item};
  var catalog=new EffectCatalog(root);
  catalog.Change("Custom Stat","Strength","Quality");
  catalog.Change("Strength",null,"Equipment");
  catalog=new EffectCatalog(root);
  catalog.Build(items,null);
  var rule=Rule.Make("Effect","Custom Stat","is","4","Quality");
  var savedRule=Copy(new Query{Root=Rule.Group(false,rule)});
  Check(savedRule.Accept(item,catalog)&&item.Built.Any(b=>b.Label=="Strength"&&b.Type=="Quality"&&b.LocalDefault),
   "Saved alias query follows canonical effect and persisted local type");
  Check(item.Built.Any(b=>b.Type=="Insightful"&&b.Explicit)&&catalog.Records.Single(r=>r.Name=="Strength").Owned==1,
   "Explicit type survives overrides and ownership counts copies once");
  bool cycle=false;
  try{catalog.Change("Strength","Custom Stat",null);}catch(InvalidDataException){cycle=true;}
  Check(cycle&&new EffectCatalog(root).Error==null,"Circular alias rejected without damaging saved overrides");
  catalog.Change("Custom Stat",null,null);
  catalog.Build(items,null);
  Check(item.Built.Any(b=>b.Label=="Custom Stat"&&b.Type=="Unknown")&&!savedRule.Accept(item,catalog),
   "Reset mapping restores original structured data");
  var data=new QuestCatalog{Items=new List<QuestCatalog.Entry>{
   new QuestCatalog.Entry{Name="Test",ML=1,Effects=new List<QuestCatalog.Modifier>{
    new QuestCatalog.Modifier{Key="CustomStat",Rank="4",Bonus="Quality"},
    new QuestCatalog.Modifier{Key="CustomStat",Rank="4",Bonus="Equipment"}}},
   new QuestCatalog.Entry{Name="Other",ML=2,Effects=new List<QuestCatalog.Modifier>{
    new QuestCatalog.Modifier{Key="UnownedTrait",Rank="1",Bonus="Quality"}}}
  }};
  catalog.Build(items,data);
  Check(item.Built.Single(b=>b.Label=="Custom Stat").Type=="Unknown","Conflicting catalog evidence stays unknown");
  Check(catalog.Records.Any(r=>r.Name=="Unowned Trait"&&r.Owned==0)&&catalog.Names.Contains("Unowned Trait"),
   "Catalog picker includes effects with no owned copies");
 }
}
