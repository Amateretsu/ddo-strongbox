// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

public enum Exclusion { None, Consumable, Random, Temporary, Ingredient, Collectable, Gem, Contract, Cosmetic, Tome, Heart, Teleport, Bag, ClaimTicket, RewardBox, Augment }

public static class InventoryCategories {
 // One category per record so an individual switch always restores that category.
 static readonly HashSet<string> Reusable=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
  "Cursed Blade of Jack Jibbers","Harper Pin, Greater","Harper Pin, Lesser","Eternal Flask of Death Ward"
 };
 static readonly HashSet<string> Equipment=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
  "Armor","Weapon","Shield","Jewelry","Clothing"
 };
 static readonly HashSet<string> CraftingSlots=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
  "Prefix Slot","Suffix Slot","Extra Slot","Mark of House Cannith Slot","Minimum Level Slot"
 };
 static readonly Regex Summons=new Regex(@"^(?:\+\d+\s*)?(?:Arcane Arrows?|Flame Blades?|Flame Arrows?|Conjured Bolts?|Artificer Conjured Bolts?|(?:Conjured )?Shadowblades?|(?:Conjured )?Mindcleavers?)(?:\s+\+?\d+|\s+\(\+?\d+\)|\s+[IVX]+)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex ProgressionTome=new Regex(
  @"^(?:(?:\+\d+ )?(?:Upgrade )?Tomes? of (?:Skill|Bodily Health|Gainful Exercise|Quickness of Action|Clear Thought|Understanding|Leadership and Influence|Strength|Dexterity|Constitution|Intelligence|Wisdom|Charisma|Fate|Destiny|Enhancement|Universal Enhancement|Racial Enhancement|Action Points)(?: \+\d+)?(?: \([^()]+\))?|(?:Lesser |Greater )?Tome of (?:Epic |Heroic )?Learning(?: Upgrade - [A-Za-z ]+)?|Fragmented (?:Strength|Dexterity|Constitution|Intelligence|Wisdom|Charisma) Tome)$",
  RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex ClaimTicketName=new Regex(@"(?:^|[\s:])Claim Tickets?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex RewardBoxName=new Regex(@"(?:^|[\s:])Reward Box(?:es)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex StorageBag=new Regex(
  @"^(?:(?:Tiny|Small|Medium|Large|Huge|Gargantuan|Colossal|Dimensional|Enormous|Exclusive) )?(?:Ingredients?|Augments?|Gems?|Collect[ia]bles?) Bag$",
  RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex WoodHeart=new Regex(@"^(?:\+\d+ )?(?:(?:Heroic True|True|Lesser|Greater|Epic|Iconic True|Iconic|Heroic) )?Hearts? of Wood$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly HashSet<string> TravelItems=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
  "Saltmarsh Compass","Key to the City - Eveningstar","Commemorative Stormreach D12",
  "Boarding Pass: Sharn","Feywild Tuning Fork","Bottle of Mist","Guild Airship Beacon","Guild Airship Beacons",
  "Scroll of Teleport","Scrolls of Teleport","Scroll of Greater Teleport","Scrolls of Greater Teleport"
 };
 static readonly Regex XpStones=new Regex(@"^Stones? of (?:Heroic |Epic |Legendary |Iconic )?Experience(?: \([0-9.,]+(?: million)? XP\))?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static bool CraftingMarker(string name){
  foreach(var prefix in new[]{"Essence Crafting - ","Cannith Crafting - "})
   if(name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&CraftingSlots.Contains(name.Substring(prefix.Length)))return true;
  return false;
 }
 public static Exclusion Classify(Item x){
  var name=(x.Name??"").Trim();
  var type=x.ItemType;
  if(type=="Augment")return Exclusion.Augment;
  if(x.EquipsTo.Length==0){
   if(ClaimTicketName.IsMatch(name)||Fields.Equal(name,"Saltmarsh VIP Reward Ticket")||
      Fields.Equal(name,"Keep on the Borderlands: Bonus Items Pack"))return Exclusion.ClaimTicket;
   if(RewardBoxName.IsMatch(name))return Exclusion.RewardBox;
   if(StorageBag.IsMatch(name))return Exclusion.Bag;
  }
  if(x.EquipsTo.Length==0||type=="Scroll"){
   if(type!="Scroll"&&ProgressionTome.IsMatch(name))return Exclusion.Tome;
   if(type!="Scroll"&&WoodHeart.IsMatch(name))return Exclusion.Heart;
   var spell=x.Clicky?.SpellName;
   if(TravelItems.Contains(name)||Fields.Equal(spell,"Expanded Teleport")||
     (type=="Scroll"&&(Fields.Equal(spell,"Teleport")||Fields.Equal(spell,"Greater Teleport"))))return Exclusion.Teleport;
  }
  if(type=="CosmeticPetToken"||type=="Cosmetic"||
     (x.EquipsTo.Length>0&&x.EquipsTo.All(slot=>slot!=null&&slot.StartsWith("Cosmetic ",StringComparison.OrdinalIgnoreCase))))
   return Exclusion.Cosmetic;
  switch(type){
   case "SoulGem":case "Ingredient":return Exclusion.Ingredient;
   case "Collectable":return Exclusion.Collectable;
   case "Gem":return Exclusion.Gem;
   case "Contract":return Exclusion.Contract;
  }
  if((type=="Missile"||type=="Weapon"||type==null||type=="Ammo")&&Summons.IsMatch(name))
   return Exclusion.Temporary;
  if(XpStones.IsMatch(name)||type=="ExperienceStone")return Exclusion.Consumable;
  if((!Equipment.Contains(type)&&x.RechargesPerDay>0)||Reusable.Contains(name)||name.StartsWith("Eternal Flask of ",StringComparison.OrdinalIgnoreCase)||name.StartsWith("Eternal Wand of ",StringComparison.OrdinalIgnoreCase))
   return Exclusion.None;
  if(type==null&&(name=="Omnispell Stones"||name=="Omnispell Dust"||name=="Pouches of Granite and Diamond Dust"))return Exclusion.Consumable;
  switch(type){
   case "Scroll":case "Potion":case "Component":case "Wand":return Exclusion.Consumable;
   case null:case "Tool":return Regex.IsMatch(name,@"^(?:Masterwork |\+\d+\s*)?Thieves['’] Tools$",RegexOptions.IgnoreCase)?Exclusion.Consumable:Exclusion.None;
   case "Ammo":case "Missile":
    if(x.Names.Any(n=>Fields.Equal(n,"Returning")))return Exclusion.None;
    return type=="Ammo"||x.EquipsTo.Contains("Ammo")||x.Quantity>1?Exclusion.Consumable:Exclusion.None;
  }
  if(!Equipment.Contains(type)||!string.IsNullOrWhiteSpace(x.Binding)||x.BindingDetails?.IsBound==true||
     x.BindingDetails?.BoundToAccount==true||x.Names.Any(CraftingMarker))return Exclusion.None;
  if(x.TreasureType=="Random"||(x.TreasureType=="Undef"&&x.MinimumLevel.HasValue))return Exclusion.Random;
  return Exclusion.None;
 }
}
partial class View {
 CheckBox Consumables=>Get<CheckBox>("HideConsumables");
 CheckBox RandomLoot=>Get<CheckBox>("HideRandom");
 CheckBox Temporary=>Get<CheckBox>("HideTemporary");
 readonly Dictionary<Exclusion,CheckBox> switches=new Dictionary<Exclusion,CheckBox>();
 readonly Dictionary<Exclusion,string> labels=new Dictionary<Exclusion,string>();
 void InitExclusions(){
  var menu=Get<System.Windows.Controls.Primitives.Popup>("HiddenMenu");
  var anchor=Get<Button>("HiddenInfo");
  menu.PlacementTarget=anchor;
  menu.CustomPopupPlacementCallback=(size,target,offset)=>new[]{
   new System.Windows.Controls.Primitives.CustomPopupPlacement(new Point(target.Width-size.Width,target.Height+4),System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal),
   new System.Windows.Controls.Primitives.CustomPopupPlacement(new Point(target.Width-size.Width,-size.Height-4),System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal)};
  menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Custom;
  anchor.Click+=(s,e)=>menu.IsOpen=!menu.IsOpen;
  menu.Opened+=(s,e)=>{anchor.IsHitTestVisible=false;Get<Button>("ShowEverything").Focus();};
  menu.Closed+=(s,e)=>anchor.IsHitTestVisible=true;
  menu.Child.PreviewKeyDown+=(s,e)=>{
   if(e.Key==System.Windows.Input.Key.Escape){menu.IsOpen=false;anchor.Focus();e.Handled=true;}
  };
  Hook("ShowEverything",()=>{
   foreach(var box in switches.Values)box.IsChecked=false;
   RememberCategories();
  });
  Hook("ViewHidden",()=>{menu.IsOpen=false;OpenPane("hidden",HiddenWindow);});
  switches[Exclusion.Consumable]=Consumables;
  switches[Exclusion.Random]=RandomLoot;
  switches[Exclusion.Temporary]=Temporary;
  switches[Exclusion.Ingredient]=Get<CheckBox>("HideIngredients");
  switches[Exclusion.Collectable]=Get<CheckBox>("HideCollectables");
  switches[Exclusion.Augment]=Get<CheckBox>("HideAugments");
  switches[Exclusion.Gem]=Get<CheckBox>("HideGems");
  switches[Exclusion.ClaimTicket]=Get<CheckBox>("HideClaimTickets");
  switches[Exclusion.RewardBox]=Get<CheckBox>("HideRewardBoxes");
  switches[Exclusion.Bag]=Get<CheckBox>("HideBags");
  switches[Exclusion.Tome]=Get<CheckBox>("HideTomes");
  switches[Exclusion.Heart]=Get<CheckBox>("HideHearts");
  switches[Exclusion.Teleport]=Get<CheckBox>("HideTeleport");
  switches[Exclusion.Cosmetic]=Get<CheckBox>("HideCosmetics");
  switches[Exclusion.Contract]=Get<CheckBox>("HideContracts");
  foreach(var entry in switches){
   labels[entry.Key]=(string)entry.Value.Content;
   entry.Value.Click+=(sender,e)=>RememberCategories();
  }
 }
 void ExclusionCounts(List<Item> items){
  var counts=items.Where(x=>!Exempt(x)).ToLookup(x=>x.Category);
  foreach(var entry in switches)
   entry.Value.Content=$"{labels[entry.Key]} ({counts[entry.Key].Count():N0})";
 }
 HashSet<Exclusion> Hidden()=>new HashSet<Exclusion>(switches.Where(pair=>pair.Value.IsChecked==true).Select(pair=>pair.Key));
}

partial class View {
 List<Item> hiddenRows=new List<Item>();
 public class HiddenRecord {
  public Item Item{get;set;}
  public string Category{get;set;}
  public string Reason{get;set;}
 }
 static string WhyHidden(Item x){
  switch(x.Category){
   case Exclusion.Ingredient:return x.ItemType=="SoulGem"?"Soul Gem used for crafting":"Trove ingredient";
   case Exclusion.Collectable:return "Trove collectable";
   case Exclusion.ClaimTicket:return Fields.Equal(x.Name,"Keep on the Borderlands: Bonus Items Pack")?"Borderlands bonus items pack":Fields.Equal(x.Name,"Saltmarsh VIP Reward Ticket")?"Saltmarsh VIP reward ticket":"Item claim ticket";
   case Exclusion.RewardBox:return "Reward box";
   case Exclusion.Bag:return "Ingredient, augment, gem or collectable bag";
   case Exclusion.Tome:return "Progression tome, upgrade or fragment";
   case Exclusion.Heart:return "Heart of Wood";
   case Exclusion.Teleport:return x.ItemType=="Scroll"?"Teleport scroll":x.Clicky?.SpellName??"Teleport item";
   case Exclusion.Cosmetic:return x.ItemType=="CosmeticPetToken"?"Cosmetic pet token":string.IsNullOrEmpty(x.Slot)?"Cosmetic equipment":"Slot: "+x.Slot;
   case Exclusion.Contract:return "Hireling contract";
   case Exclusion.Augment:return "Loose item classified as Augment by Trove";
   case Exclusion.Gem:return "Ordinary gem";
   case Exclusion.Random:return x.TreasureType=="Random"?"Unbound gear marked Random":"Likely random gear / unbound, ML set, Undef";
   case Exclusion.Temporary:return "Known summoned item name";
   case Exclusion.Consumable:
    switch(x.ItemType){
     case "Wand":return "Wand with no recharge recorded";
     case "ExperienceStone":case "Jewelry":return "Experience stone";
     case "Missile":case "Ammo":return "Expendable ammunition";
     case "Component":return "Spell component";
     case "Tool":return "Thieves’ tools";
     case "Scroll":return "Scroll";
     case "Potion":return "Potion type, no known reuse";
     default:return x.Name.Contains("Thieves")?"Thieves’ tools":"Spell component";
    }
   default:return "";
  }
 }
 Window HiddenWindow(){
  var records=new List<HiddenRecord>();
  List<HiddenRecord> Snapshot()=>hiddenRows.Select(x=>new HiddenRecord{Item=x,Category=labels[x.Category],Reason=WhyHidden(x)})
    .OrderBy(r=>r.Item.Name).ThenBy(r=>r.Item.Owner).ToList();
  var host=new DockPanel{Background=Theme.Brush("Paper")};
  var win=new Window{Foreground=Theme.Brush("Ink"),Title="DDO Strongbox — Hidden items",Owner=w,Resources=w.Resources,
    Width=Math.Min(1240,w.ActualWidth),Height=Math.Min(720,w.ActualHeight),MinWidth=750,MinHeight=360,
    WindowStartupLocation=WindowStartupLocation.CenterOwner,FontSize=14,
    Content=new Border{Background=host.Background,Padding=new Thickness(16),Child=host}};
  var bar=new WrapPanel{Margin=new Thickness(0,0,0,9)};
  bar.Children.Add(new TextBlock{Text="Hidden items",FontWeight=FontWeights.SemiBold,Foreground=Theme.Brush("Accent"),FontSize=22,Margin=new Thickness(0,0,18,0)});
  var groups=records.GroupBy(r=>r.Category).OrderBy(g=>g.Key).ToArray();
  var group=new ComboBox{Width=242};
  bar.Children.Add(group);
  var count=Caption("");count.Margin=new Thickness(14,0,0,0);bar.Children.Add(count);
  var manage=Btn("Always Show",()=>{});
  bar.Children.Add(manage);
  DockPanel.SetDock(bar,Dock.Top);host.Children.Add(bar);
  var selection=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10),
    Text="Matches your inventory filters"+(NormalName(Quick.Text).Length==0?"":" and “"+Quick.Text.Trim()+"”")+". Right-click a row and choose Always Show for all copies with the same name and ML."};
  DockPanel.SetDock(selection,Dock.Top);host.Children.Add(selection);
  var detail=new TextBlock{TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,10,0,0),Foreground=Theme.Brush("Accent")};
  DockPanel.SetDock(detail,Dock.Bottom);host.Children.Add(detail);
  var table=Table("Item|Item.Name|250","ML|Item.MinimumLevel|51","Category|Category|166","Why hidden|Reason|310","Character|Item.Owner|155","Storage / tab / bag|Item.Place|227","Qty|Item.Quantity|65","Server / account|Item.World|180");
  host.Children.Add(table);
  table.SelectionChanged+=(s,e)=>{
   var row=table.SelectedItem as HiddenRecord;
   detail.Text=row==null?"":Join(row.Item.Name,row.Reason,row.Item.World,row.Item.Owner,row.Item.Place);
  };
  void ShowGroup(){
   var visible=group.SelectedIndex<=0?records:groups[group.SelectedIndex-1].ToList();
   count.Text=visible.Count.ToString("N0")+(visible.Count==1?" record":" records");
   table.ItemsSource=visible;table.SelectedIndex=0;
   if(visible.Count>0)table.ScrollIntoView(visible[0]);
  }
  bool changing=false;
  void Reload(){
   changing=true;
   var selected=group.SelectedIndex>0?groups[group.SelectedIndex-1].Key:null;
   records=Snapshot();groups=records.GroupBy(r=>r.Category).OrderBy(g=>g.Key).ToArray();
   group.ItemsSource=new[]{"All categories ("+records.Count.ToString("N0")+")"}.Concat(groups.Select(g=>g.Key+" ("+g.Count()+")")).ToArray();
   group.SelectedIndex=1+Array.FindIndex(groups,g=>g.Key==selected);
   manage.Content="Always Show ("+exceptions.Count+")";manage.IsEnabled=exceptions.Count>0;
   changing=false;ShowGroup();
   if(records.Count==0)detail.Text="No hidden items match this view.";
  }
  manage.Click+=(s,e)=>ManageExceptions(w,Reload);
  RowMenu(table,o=>o is HiddenRecord r?ExceptionAction(r.Item,true,Reload):null);
  group.SelectionChanged+=(s,e)=>{if(!changing)ShowGroup();};Reload();
  reloadHidden=Reload;
  host.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape&&!group.IsDropDownOpen)win.Close();};
  return win;
 }
}
