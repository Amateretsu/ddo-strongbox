// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Media.Imaging;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

partial class View {
 static readonly Dictionary<string,string> shapes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
  {"Misc","M3,7 L12,2 21,7 21,17 12,22 3,17 Z M3,7 L12,12 21,7 M12,12 V22 M7.5,4.5 L16.5,9.5"},
  {"Main Hand","M8,13 L17,3 22,2 21,7 11,16 M5,10 L14,19 M9,15 L3,21 M2,19 L5,22"},
  {"Off Hand","M3,5 Q9,5 12,2 Q15,5 21,5 Q21,17 12,22 Q3,17 3,5 Z M12,6 V18 M7,10 H17"},
  {"Ring","M12,3 L16,6 12,10 8,6 Z M8,8 A7,7 0 1 0 16,8 M8,12 A4.5,4.5 0 1 0 16,12"},
  {"Chest","M5,3 L9,2 Q12,10 15,2 L19,3 Q18,8 22,10 L18,13 18,20 12,22 6,20 6,13 2,10 Q6,8 5,3 Z M6,13 L12,16 18,13 M12,9 V16"},
  {"Eyes","M1,12 Q12,-3 23,12 Q12,27 1,12 Z M8,12 A4,4 0 1 1 16,12 A4,4 0 1 1 8,12 M12,11 V13"},
  {"Head","M3,10 A9,8 0 0 1 21,10 L20,19 15,22 V15 L19,12 12,14 5,12 9,15 V22 L4,19 Z M12,2 V10"},
  {"Feet","M5,3 H15 L13,13 20,16 Q22,17 21,21 H4 L5,12 Z M5,7 H14 M5,17 H21 M11,10 L14,11"},
  {"Hands","M6,14 L5,6 Q6,3 8,6 L9,10 9,3 Q11,1 12,3 V10 L13,4 Q15,2 16,4 V11 L18,7 Q20,5 21,8 L19,16 16,19 V22 H8 V19 L2,13 Q1,10 4,11 Z M8,19 H16"},
  {"Wrists","M8,3 L21,8 15,21 3,16 Z M7,7 L19,12 M5,13 L16,17 M11,11 L13,12"},
  {"Waist","M2,8 H8 M16,8 H22 V16 H16 M8,16 H2 V8 M8,6 H16 V18 H8 Z M12,12 H16 M5,12 H5.5"},
  {"Neck","M2,4 Q3,14 10,15 M22,4 Q21,14 14,15 M12,12 L16,17 12,22 8,17 Z M6,4 Q12,13 18,4"},
  {"Cloak","M8,5 Q12,-1 16,5 L21,20 Q12,23 3,20 Z M8,5 Q12,10 16,5 M10,11 L8,20 M14,11 L16,20"},
  {"Trinket","M12,1 L15,9 22,12 15,15 12,23 9,15 2,12 9,9 Z M4,4 L6,6 M18,18 L20,20 M18,6 L20,4 M4,20 L6,18"},
  {"Ammo","M3,21 L21,3 M14,4 L21,3 20,10 Z M4,15 L3,21 9,20 M7,12 L6,18 12,17"},
  {"Quiver","M3,11 L12,16 8,22 2,19 Z M4,8 L15,14 13,17 2,11 Z M7,9 L11,2 M10,11 L16,3 M13,13 L20,5 M16,4 L16,1 M19,6 L22,5"},
  {"Rune Arm","M3,5 L15,3 21,9 18,20 5,21 Z M8,12 L12,7 16,12 12,17 Z M5,18 L18,17"},
  {"PetUpgrade","M6,17 Q12,6 18,17 Q20,23 12,20 Q4,23 6,17 Z M3,9 A1.6,2 0 1 0 4,9 Z M8,5 A1.6,2 0 1 0 9,5 Z M14,5 A1.6,2 0 1 0 15,5 Z M19,9 A1.6,2 0 1 0 20,9 Z"}
 };
 static readonly Dictionary<string,Geometry> icons=shapes.ToDictionary(p=>p.Key,p=>{var geo=Geometry.Parse(p.Value);geo.Freeze();return geo;},StringComparer.OrdinalIgnoreCase);
 static string SlotKey(Item item){
  var slot=item?.EquipsTo?.FirstOrDefault()??"";
  if(slot.StartsWith("Cosmetic ",StringComparison.OrdinalIgnoreCase))slot=slot.Substring(9);
  if(slot=="First Finger"||slot=="Second Finger")return "Ring";
  if(slot=="Helmet")return "Head";
  if(slot=="Armor")return "Chest";
  return icons.ContainsKey(slot)?slot:"Misc";
 }
 static readonly Dictionary<string,BitmapSource> imageCache=new Dictionary<string,BitmapSource>();
 static readonly System.Resources.ResourceManager bundledIcons=
  typeof(View).Assembly.GetManifestResourceInfo("Strongbox.Icons.resources")==null?null:
  new System.Resources.ResourceManager("Strongbox.Icons",typeof(View).Assembly);
 static Stream OpenIcon(string key,string folder)=>
  (Stream)bundledIcons?.GetStream(key,CultureInfo.InvariantCulture)??File.OpenRead(Path.Combine(folder,key+".png"));
 static Image LocalImage(string key,double size){
  if(key==null||key.Length!=64||!key.All(Uri.IsHexDigit))return null;
  if(!imageCache.TryGetValue(key,out var bitmap)){
   try{
    using(var stream=OpenIcon(key,QuestCatalog.Images(QuestCatalog.DefaultFile))){
     if(stream.Length>4194304)return null;
     var img=new BitmapImage();img.BeginInit();
     img.StreamSource=stream;img.CacheOption=BitmapCacheOption.OnLoad;
     img.DecodePixelWidth=32;img.EndInit();img.Freeze();bitmap=img;
    }
   }catch(Exception){bitmap=null;}
   imageCache[key]=bitmap;
  }
  if(bitmap==null)return null;
  return new Image{Source=bitmap,Width=size,Height=size,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
 }
 static FrameworkElement SlotIcon(Item item,double size){
  string key=SlotKey(item);
  var canvas=new Canvas{Width=24,Height=24};
  canvas.Children.Add(new System.Windows.Shapes.Path{Data=icons[key],Stroke=Theme.Brush("Accent"),StrokeThickness=1.75,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
  var box=new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center,ToolTip=key=="Misc"?"Miscellaneous":item.Slot};
  System.Windows.Automation.AutomationProperties.SetName(box,key);
  return box;
 }
 static DockPanel NamedItem(Item item,string name,bool large=false,string sourceIcon=null){
  var line=new DockPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=large?HorizontalAlignment.Center:HorizontalAlignment.Stretch,ToolTip=name};
  var icon=(FrameworkElement)LocalImage(sourceIcon??item?.LocalIcon,large?32:22)??SlotIcon(item,large?32:18);
  icon.Margin=new Thickness(0,0,large?11:9,0);line.Children.Add(icon);
  line.Children.Add(new TextBlock{Text=name,VerticalAlignment=VerticalAlignment.Center,FontSize=large?23:14,FontWeight=FontWeights.SemiBold,
   TextWrapping=large?TextWrapping.Wrap:TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Theme.Brush(large?"Accent":"Ink")});
  return line;
 }
 static Item DropIconItem(Drop d){
  var cached=d.Exact.FirstOrDefault(x=>x.EquipsTo.Length!=0);
  if(cached!=null)return cached;
  var kind=d.Kind.Split('/')[0];
  string slot;
  switch(kind){
   case "Helm":slot="Head";break;
   case "Boots":slot="Feet";break;
   case "Gloves":slot="Hands";break;
   case "Bracer":case "Bracers":slot="Wrists";break;
   case "Belt":slot="Waist";break;
   case "Necklace":slot="Neck";break;
   case "Goggles":slot="Eyes";break;
   case "Thin Quiver":slot="Quiver";break;
   case "Light Armor":case "Medium Armor":case "Heavy Armor":case "Docent":case "Full Plate":case "Outfit":case "Robe":slot="Chest";break;
   case "Orb":case "Small shield":case "Large shield":case "Tower shield":case "Buckler shield":slot="Off Hand";break;
   default:slot=icons.ContainsKey(kind)?kind:("Quarterstaff|Bastard Sword|Great Crossbow|Dwarven War Axe|Heavy Crossbow|Handwrap|Rapier|Club|Great Sword|Khopesh|Repeating Heavy Crossbow|Short Sword|Long Bow|Maul|Morningstar|Battle Axe|Sickle|Hand Axe|Dagger|Kukri|Throwing Dagger|Shuriken|Light Crossbow|Great Axe|Falchion|Light Hammer".Split('|').Contains(kind)?"Main Hand":"Misc");break;
  }
  return new Item{EquipsTo=new[]{slot}};
 }
 class ItemColumn:DataGridTextColumn,IValueConverter {
  protected override FrameworkElement GenerateElement(DataGridCell cell,object item){
   var host=new ContentControl{Focusable=false,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Center};
   host.SetBinding(ContentControl.ContentProperty,new Binding("."){Converter=this});return host;
  }
  public object Convert(object row,Type target,object arg,CultureInfo culture){
   if(row is Item item)return NamedItem(item,item.Name);
   if(row is HiddenRecord r)return NamedItem(r.Item,r.Item.Name);
   if(row is Drop d)return NamedItem(DropIconItem(d),d.Name,false,d.Icon);
   if(row is ExceptionKey key)return NamedItem(null,key.Name);
   return null;
  }
  public object ConvertBack(object value,Type type,object arg,CultureInfo culture){throw new NotSupportedException();}
 }
}
