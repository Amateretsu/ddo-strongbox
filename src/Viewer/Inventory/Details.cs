// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

public class PhysicalInfo {
 public long? CurrentDurability {get;set;}
 public long? MaximumDurability {get;set;}
 public string MaterialName {get;set;}
 public long? Hardness {get;set;}
}
public class BindInfo {
 public bool IsBound {get;set;}
 public bool BoundToAccount {get;set;}
 public bool BindsOnAcquire {get;set;}
 public bool BindsOnEquip {get;set;}
}
public class SpellInfo {
 public string SpellName {get;set;}
 public string SpellDescription {get;set;}
 public int? CasterLevel {get;set;}
}
partial class View {
 static string Join(params string[] values)=>string.Join("   ",values.Where(v=>!string.IsNullOrWhiteSpace(v)));
 static string Clean(string s)=>GameText.Description(s);
 void Detail(){
  var item=grid.SelectedItem as Item;
  Get<Button>("Compare").IsEnabled=item!=null;
  if(mode==Only)return;
  var host=Get<StackPanel>("ItemInfo");
  host.Children.Clear();
  Get<ScrollViewer>("InfoScroll").ScrollToHome();
  var ink=Theme.Brush("Ink");var muted=Theme.Brush("Muted");var teal=Theme.Brush("Accent");
  TextBlock Text(string value,Brush brush=null,bool bold=false,int space=2){
   var t=new TextBlock{Text=value??"",TextWrapping=TextWrapping.Wrap,Foreground=brush??ink,
    FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,space,0,0)};
   host.Children.Add(t);return t;
  }
  void Line(string name,string value,int space=3){
   var t=Text("",muted,false,space);
   t.Inlines.Add(new Run(name){FontWeight=FontWeights.SemiBold,Foreground=ink});
   if(!string.IsNullOrWhiteSpace(value))t.Inlines.Add(new Run("   "+Clean(value)));
  }
  void Heading(string name){
   var line=new Grid{Margin=new Thickness(0,15,0,6)};
   line.Children.Add(new Border{Height=1,Background=Theme.Brush("Edge")});
   line.Children.Add(new TextBlock{Text=name.ToUpperInvariant(),FontWeight=FontWeights.SemiBold,FontSize=13,Foreground=teal,Background=Theme.Brush("Card"),Padding=new Thickness(14,0,14,0),HorizontalAlignment=HorizontalAlignment.Center});
   host.Children.Add(line);
  }
  if(item==null){
   if(db?.NeedsSetup==true){
    Text("No Trove inventory yet.",teal,true).FontSize=18;
    Text("You can browse items now. Ownership and collection progress depend on your saved inventory.",muted);
    return;
   }
   Text("No matching records",teal,true).FontSize=18;
   Text(NormalName(Quick.Text).Length>0?"Clear the name search or adjust your filters.":"Review the rules and scope. Shared storage requires All characters.",muted);
   return;
  }
  var x=item;
  Tags(host,false,x.World.Replace(" / "," #"),x.Owner,x.Location,x.TabName,x.BagName);
  if(DateTimeOffset.TryParse(x.LastSeenUtc,out var seen)&&seen.Year>1)
   Text("Last seen   "+seen.ToLocalTime().ToString("MMM d, yyyy  HH:mm")+" local",muted);
  Tags(host,false,x.Packs.OrderBy(n=>n).ToArray());
  var rules=quickMode?new List<Rule>():query.Root.PositiveEffects().ToList();
  var bonuses=query.Gems?x.Built.Concat(x.Slotted):x.Built.AsEnumerable();
  var matches=bonuses.Where(b=>rules.Any(rule=>rule.Match(b,library))).GroupBy(b=>b.Label+" ("+b.Type+")"+
   (b.Value.HasValue?" +"+b.Value+(b.Source.Contains("%")?"%":""):"") );
  if(matches.Any()){
   Text("Matched",ink,true,5);
   var row=new WrapPanel{Margin=new Thickness(0,3,0,1)};
   foreach(var group in matches){
    var tag=Tag(group.Key,true);
    tag.ToolTip=string.Join("\n\n",group.Select(b=>(b.V2?b.Display:b.Source)+"\n"+Origin(x,b)).Distinct());
    row.Children.Add(tag);
   }
   host.Children.Add(row);
  }
  host.Children.Add(new Border{Height=1,Background=Theme.Brush("Line"),Margin=new Thickness(0,8,0,5)});
  var glow=new RadialGradientBrush{RadiusX=.72,RadiusY=1.15,Center=new Point(.5,.2),GradientOrigin=new Point(.5,.2)};
  glow.GradientStops.Add(new GradientStop(Theme.Brush("Glow").Color,0));glow.GradientStops.Add(new GradientStop(Theme.Brush("Card").Color,1));
  host.Children.Add(new Border{Background=glow,Padding=new Thickness(8,17,8,13),Child=NamedItem(x,x.Name,true)});
  Tags(host,true,new[]{x.TreasureType=="Undef"?null:x.TreasureType,x.Type,x.Quantity>1?"Qty "+x.Quantity:null}
    .Concat(x.EquipsTo).Concat(new[]{x.MinimumLevel.HasValue?"ML "+x.MinimumLevel:null}).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
  var binding=x.Binding?.Replace("BoundTo","Bound to ");
  var condition=x.BindingDetails?.BindsOnAcquire==true?"on acquisition":x.BindingDetails?.BindsOnEquip==true?"on equip":null;
  if(!string.IsNullOrEmpty(binding))Text(binding+(condition==null?"":" ("+condition+")"),muted,false,7).TextAlignment=TextAlignment.Center;
  else if(condition!=null)Text("Binds "+condition);
  if(x.Names.Length>0||x.Clicky!=null||x.Built.Any(b=>b.V2)){
   Heading("Effects");
   foreach(var e in x.Effects??new List<Effect>()){
    if(!string.IsNullOrWhiteSpace(e.Name)){
     var tip=TroveTip(x,e.Name);
     Text(e.Name,ink,true,8).ToolTip=tip;
     var description=Clean(e.Description);
     if(description.Length>0&&description!=e.Name)Text(description,muted).ToolTip=tip;
    }
   }
   foreach(var b in x.Built.Where(b=>b.V2))Text(b.Display,ink,true,8).ToolTip=Origin(x,b);
   if(x.Clicky!=null)Line(Join(x.Clicky.SpellName,x.Clicky.CasterLevel.HasValue?"Caster level "+x.Clicky.CasterLevel:null),x.Clicky.SpellDescription);
  }
  if(x.Sets.Length>0){
   Heading("Set bonuses");
   void Set(string name,string[] lines){
    if(string.IsNullOrEmpty(name))return;
    Tags(host,false,name);
    foreach(var raw in lines??new string[0]){
     var value=Clean(raw);
     if(value.Length==0)continue;
     var tier=System.Text.RegularExpressions.Regex.Match(value,@"^\((\d+)\)\s*Set\s*:\s*",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
     if(tier.Success){
      Text(tier.Groups[1].Value+"-piece bonus",ink,true,7);
      value=value.Substring(tier.Length);
     }
     foreach(var part in value.Split(new[]{"\n\n"},StringSplitOptions.RemoveEmptyEntries)){
      var block=Text(part,muted,false,4);
      block.LineHeight=20;
      if(part!=value&&part.IndexOf('\n')<0&&!part.StartsWith("+")&&raw.IndexOf("<rgb",StringComparison.OrdinalIgnoreCase)>=0)
       block.FontStyle=FontStyles.Italic;
     }
    }
   }
   Set(x.SetBonus1Name,x.SetBonus1Description);Set(x.SetBonus2Name,x.SetBonus2Description);
  }
  if(x.AugmentSlots.Count>0){
   Heading("Augments");
   foreach(var a in x.AugmentSlots){
    var label=a.Name??"Augment slot";
    var t=Text("",ink,false,4);
    if(a.Effect!=null)t.ToolTip="Trove cache / Socketed augment";
    var key=label.Split(' ')[0];
    var hue=new Dictionary<string,string>{{"Blue","#509FF6"},{"Green","#2AB887"},{"Red","#DF5A65"},{"Yellow","#D9AC30"},{"Orange","#F18E46"},{"Purple","#AD79E5"}};
    t.Inlines.Add(new Run("◇  "){Foreground=hue.ContainsKey(key)?Color(hue[key]):teal,FontWeight=FontWeights.Bold});
    t.Inlines.Add(new Run(label){FontWeight=FontWeights.SemiBold});
    t.Inlines.Add(new Run("    "+(a.Effect?.Name??"Empty")){Foreground=muted});
   }
  }
  var p=x.PhysicalDetails;
  long? now=p?.CurrentDurability, max=p?.MaximumDurability, hardness=p?.Hardness??x.Hardness;
  if(now==uint.MaxValue)now=null; if(max==uint.MaxValue)max=null; if(hardness==uint.MaxValue)hardness=null;
  if(now.HasValue&&max>0){
   var bar=new Grid{Height=24,Margin=new Thickness(0,10,0,0),Background=Theme.Brush("Panel")};
   var fill=new Border{Background=Theme.Brush("Selected"),HorizontalAlignment=HorizontalAlignment.Left};
   var fraction=Math.Min(1,Math.Max(0,now.Value/(double)max.Value));
   bar.SizeChanged+=(s,e)=>fill.Width=e.NewSize.Width*fraction;
   bar.Children.Add(fill);
   bar.Children.Add(new TextBlock{Text="Durability   "+now+" / "+max,Foreground=ink,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
   host.Children.Add(bar);
  }else if(now.HasValue&&now>0)Line("Durability",now.ToString(),8);
  Tags(host,true,p?.MaterialName,hardness.HasValue?"Hardness "+hardness:null);
  if(!string.IsNullOrWhiteSpace(x.Description))Text(Clean(x.Description),muted,false,8).FontStyle=FontStyles.Italic;
 }
}
