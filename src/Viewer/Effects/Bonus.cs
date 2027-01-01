// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

public class Bonus {
 public string Label,Type,Source;
 public bool V2,V2Type,Explicit,LocalDefault;
 public string Display=>Label+(Type=="Unknown"?"":" ("+Type+")")+(Value.HasValue?" +"+Value:"");
 internal static Dictionary<string,string> Defaults=>map;
 public int? Value;
 public static readonly string[] Types=("All|Alchemical|Armor|Armor Enhancement|Artifact|Base|Circumstance|Determination|Destiny|Elemental Energy|Elemental Spell Power|False Life|Greater Elemental Spell Power|Implement|Keen|Legendary Elemental Energy|Orb|Penalty|Pirate|Primal|Rage|Shield Enhancement|Weapon Enchantment|Competence|Deflection|Dodge|Enhancement|Equipment|Exceptional|Festive|Inherent|Insightful|Legendary|Luck|Morale|Mythic|Natural Armor|Profane|Protection|Psionic|Quality|Reaper|Resistance|Sacred|Shield|Size|Vitality|Unknown").Split('|');
 static readonly string[] abilities="Strength Dexterity Constitution Intelligence Wisdom Charisma".Split(' ');
 static readonly Dictionary<string,string> map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 // Exact label classifications. No descriptions or item hover data are consulted.
 static Bonus(){
  void Add(string type,string names){foreach(var n in names.Split('|'))map[n]=type;}
  Add("Enhancement",string.Join("|",abilities));
  Add("Enhancement","Acid Resistance|Cold Resistance|Electric Resistance|Fire Resistance|Light Resistance|Poison Resistance|Sonic Resistance|Armor-Piercing|Combat Mastery|Deception|Distant Diversion|Diversion|Dodge|Doubleshot|Doublestrike|Fortification|Incite|Magical Sheltering|Melee Alacrity|Mystic Diversion|Physical Sheltering|Ranged Alacrity|Repair Amplification|Seeker|Shatter|Sheltering|Shield Bashing|Speed|Spell Resistance|Striding|Stunning|Vertigo|Wizardry|Armored Agility|Swiftness|The Master's Gift|Enhancement Bonus");
  Add("Competence","Accuracy|Balance|Bluff|Concentration|Deadly|Diplomacy|Disable Device|Haggle|Heal|Healing Amplification|Hide|Intimidate|Jump|Listen|Move Silently|Open Lock|Perform|Repair|Search|Spellsight|Spot|Swim|Tumble|Use Magic Device");
  Add("Equipment","Breath Weapon Focus|Combustion|Conjuration Focus|Corrosion|Devotion|Enchantment Focus|Evocation Focus|Glaciation|Illusion Focus|Impulse|Magnetism|Necromancy Focus|Nullification|Potency|Power of Creeping Dust|Power of the Frozen Depths|Power of the Frozen Storm|Power of the Silver Flame|Radiance|Reconstruction|Resonance|Spell Penetration|Illusory Power");
  Add("Resistance","Resistance|Fortitude|Reflex|Will|Spell Saves|Curse Resistance");
  Add("Deflection","Protection");Add("Luck","Good Luck");Add("Vitality","Vitality");
  Add("Natural Armor","Natural Armor|Natural Armor Bonus");Add("Armor","Armor Bonus");Add("Shield","Shield Bonus");
  Add("Morale","Greater Heroism|Heroism|Superior Heroism");Add("Alchemical","Permanent Efficacy|Permanent Nihil");
  Add("Profane","Negative Healing Amplification");Add("Exceptional","Globe of True Imperial Blood");
 }
 // Profane Well Rounded has no rank in its name. Never infer rank from level alone.
 static readonly Dictionary<string,int> well=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase){
  {"5:Crown of Leaves",1},{"10:Mist-laden Vestment",1},{"15:Umber Brim",1},{"10:Coat of the Traveler",1},
  {"15:Black Velvet Capelet",1},{"3:Bottle of Shadows",1},{"8:Executioner's Platemail",1},
  {"13:Waistwrap of Wild Wisdom",1},{"21:Ring of Brutal Force",1},{"15:Celestial Sapphire Ring",1},
  {"10:Platemail of the Barovian Lord",1},{"29:Legendary Platemail of the Barovian Lord",2},
  {"29:Legendary Bottle of Shadows",2},{"29:Legendary Umber Brim",2}
 };
 public static Bonus Read(string name,bool socket=false){
  var b=new Bonus{Source=name,Type="Unknown"};
  string n=name.Trim();
  if(socket)n=Regex.Replace(n,@"^(Diamond|Topaz|Ruby|Sapphire) of ","");
  var inline=Regex.Match(n,@"^(.+?): \+(\d+) (Exceptional|Competence|Equipment) Bonus$");
  if(inline.Success){b.Label=inline.Groups[1].Value;b.Value=int.Parse(inline.Groups[2].Value);b.Type=inline.Groups[3].Value;b.Explicit=true;return b;}
  var m=Regex.Match(n,@"^(.+?) (?:- )?\(?\+?(\d+)%?\)?$");
  if(m.Success&&int.TryParse(m.Groups[2].Value,out int amount)){n=m.Groups[1].Value;b.Value=amount;}
  else {
   m=Regex.Match(n,@"^\+(\d+) (.+)$");
   if(m.Success&&int.TryParse(m.Groups[1].Value,out amount)){n=m.Groups[2].Value;b.Value=amount;}
  }
  if(socket)n=Regex.Replace(n,@" \(\d+d\d+\)$","");
  if(n=="Profane Spell Focus I"){n="Profane Spell Focus";b.Value=1;}
  if(n=="Sacred Spell Focus II"){n="Sacred Spell Focus";b.Value=2;}
  if(n=="Enhanced Jump"||n=="Enhanced Spot"){n="Enhancement "+n.Substring(9);b.Value=b.Value??5;}
  if(n=="Equipped Healing Amplification")n="Equipment Healing Amplification";
  if(n.EndsWith(" - Exceptional Bonus"))n="Exceptional "+n.Substring(0,n.Length-" - Exceptional Bonus".Length);
  var typed=Regex.Match(n,@"^(Insightful|Insight|Quality|Profane|Exceptional|Festive|Sacred|Competence|Equipment|Mythic|Reaper|Artifact|Psionic|Morale|Enhancement|Inherent|Deflection) (.+)$");
  if(n=="Legendary Accuracy"){b.Type="Legendary";n="Accuracy";}
  else if(n=="Enhancement Bonus"){b.Type="Enhancement";n="Weapon / armor bonus";}
  else if(typed.Success){b.Type=typed.Groups[1].Value=="Insight"?"Insightful":typed.Groups[1].Value;n=typed.Groups[2].Value;}
  else if(socket&&n=="Protection")b.Type="Protection";
  else if(map.TryGetValue(n,out string kind))b.Type=kind;
  b.Explicit=typed.Success||n=="Weapon / armor bonus"||socket&&n=="Protection"||b.Type=="Legendary";
  if(n=="Globe of True Imperial Blood")b.Value=1;
  b.Label=n;return b;
 }
 // Repeated labels are common across copies. Keep templates local to one read,
 // separate socket parsing, and never share mutable ranks between items.
 internal sealed class Parser {
  readonly Dictionary<string,Bonus> gear=new Dictionary<string,Bonus>();
  readonly Dictionary<string,Bonus> gems=new Dictionary<string,Bonus>();
  internal Bonus ParseLabel(string name,bool socket){
   var cache=socket?gems:gear;
   if(!cache.TryGetValue(name,out var template)){
    template=Read(name,socket);
    cache.Add(name,template);
   }
   return (Bonus)template.MemberwiseClone();
  }
 }
 internal static IEnumerable<Bonus> Parse(string name,bool socket,Item x,Parser parser=null){
  var b=parser==null?Read(name,socket):parser.ParseLabel(name,socket);
  bool rounded=b.Label=="Well Rounded"&&b.Type=="Profane";
  if(rounded&&!b.Value.HasValue&&well.TryGetValue(x.MinimumLevel+":"+x.Name,out int rank))b.Value=rank;
  yield return b;
  if(rounded||b.Label=="Globe of True Imperial Blood")
   foreach(string stat in abilities)yield return new Bonus{Label=stat,Type=b.Type,Value=b.Value,Source=name,Explicit=true};
 }
}
