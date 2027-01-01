// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using C=System.Windows.Media.Color;
static class Theme {
 static readonly Dictionary<string,SolidColorBrush> colors=new Dictionary<string,SolidColorBrush>();
 public static readonly string[] Modes={"Dark","Light","Follow Windows"};
 static Theme(){Paint(true,"");}
 internal static SolidColorBrush Brush(string key)=>colors[key];
 public static bool WindowsDark(){
  try{return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;}
  catch{return false;}
 }
 internal static C Parse(string hex)=>(C)ColorConverter.ConvertFromString(hex);
 internal static bool Valid(string s)=>s!=null&&System.Text.RegularExpressions.Regex.IsMatch(s,"^#[0-9A-Fa-f]{6}$");
 static C Mix(C a,C b,double f)=>C.FromRgb((byte)(a.R+(b.R-a.R)*f),(byte)(a.G+(b.G-a.G)*f),(byte)(a.B+(b.B-a.B)*f));
 static double Lum(C c){
  double Channel(double b){b/=255;return b<=.04045?b/12.92:Math.Pow((b+.055)/1.055,2.4);}
  return .2126*Channel(c.R)+.7152*Channel(c.G)+.0722*Channel(c.B);
 }
 static double Ratio(C a,C b)=>(Math.Max(Lum(a),Lum(b))+.05)/(Math.Min(Lum(a),Lum(b))+.05);
 static C Contrast(C source,C bg,bool dark,double limit){
  C result=source;
  for(int i=1;i<=50&&Ratio(result,bg)<limit;i++)result=Mix(source,dark?Colors.White:Colors.Black,i/50d);
  return result;
 }
 static void Paint(bool dark,string hex){
  C Tone(string light,string night)=>Parse(dark?night:light);
  var card=Tone("#FFFFFF","#1A1C20");var panel=Tone("#F5F6F8","#23262B");
  var custom=Valid(hex);
  var seed=custom?Parse(hex):Tone("#343D48","#DDE2EA");
  var prime=Contrast(seed,card,dark,3.2);
  var tag=custom?Mix(card,prime,dark?.15:.10):Tone("#EDF0F3","#2B2E35");
  var select=custom?Mix(card,prime,dark?.24:.18):Tone("#DCE2E8","#373D46");
  var accent=Contrast(seed,select,dark,4.55);
  void Set(string key,C value){
   if(colors.TryGetValue(key,out var b)&&!b.IsFrozen)b.Color=value;
   else colors[key]=new SolidColorBrush(value);
  }
  Set("Paper",Tone("#EEF0F2","#101113"));Set("Card",card);Set("Panel",panel);
  Set("Ink",Tone("#22262E","#F3F4F6"));Set("Muted",Tone("#545F6B","#BCC1CA"));
  Set("Line",Tone("#DCE0E5","#34373D"));Set("Edge",Tone("#A2AAB5","#656B76"));
  Set("Tag",tag);Set("Accent",accent);Set("Prime",prime);Set("Selected",select);
  Set("OnPrime",Ratio(prime,Colors.Black)>Ratio(prime,Colors.White)?Colors.Black:Colors.White);
  Set("Strongbox0",Tone("#363E50","#CDD3DF"));Set("Strongbox1",Tone("#566379","#9EAAC0"));
  Set("Strongbox2",Tone("#8592A6","#74849F"));Set("Strongbox3",Tone("#121720","#F5F7FC"));
  Set("Glow",Mix(card,prime,dark?.18:.13));
 }
 internal static void Apply(Window win,bool dark,string accent){
  Paint(dark,accent);
  foreach(var p in colors)win.Resources[p.Key]=new SolidColorBrush(p.Value.Color);
  // Tooltips live in separate popup trees, including those opened by detached windows.
  var app=Application.Current.Resources;
  foreach(var key in new[]{"Ink","Card","Edge","Accent"})app["Tip"+key]=win.Resources[key];
  app[typeof(ToolTip)]=win.Resources["StrongboxTooltip"];
  win.Background=Brush("Paper");win.Foreground=Brush("Ink");
 }
}
partial class View {
 string previewMode,previewHex;
 bool? lastDark;
 string lastHex;
 void Appearance(bool force=false){
  var modeName=previewMode??prefs.Appearance;
  bool dark=modeName=="Follow Windows"?Theme.WindowsDark():modeName!="Light";
  var hex=previewHex??prefs.Accent??"";
  if(!force&&lastDark==dark&&hex==lastHex)return;
  lastDark=dark;lastHex=hex;
  Theme.Apply(w,dark,hex);
  if(w.IsLoaded)TitleTheme(w,dark);
  foreach(var pane in panes.Where(i=>i.Detached))TitleTheme(pane.Float,dark);
  if(db!=null)Detail();
 }
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr handle,int attr,ref int value,int size);
 static void TitleTheme(Window window,bool dark){
  int value=dark?1:0;
  try{DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(window).Handle,20,ref value,4);}
  catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
 }
 void WatchAppearance(){
  Appearance(true);
  w.SourceInitialized+=(s,e)=>TitleTheme(w,lastDark==true);
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
  timer.Tick+=(s,e)=>{if((previewMode??prefs.Appearance)=="Follow Windows")Appearance();};
  w.Loaded+=(s,e)=>timer.Start();
  w.Closed+=(s,e)=>timer.Stop();
 }
 class ThemeForm {
  internal ComboBox Mode;
  internal TextBox Code;
  internal string Hex=>Code.Text.Trim().ToUpperInvariant();
  internal bool Valid=>Hex==""||Theme.Valid(Hex);
 }
 ThemeForm AppearanceControls(StackPanel parent){
  var form=new ThemeForm();
  var row=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
  parent.Children.Add(row);
  form.Mode=new ComboBox{ItemsSource=Theme.Modes,Width=172,Margin=new Thickness(0,0,22,0)};
  System.Windows.Automation.AutomationProperties.SetName(form.Mode,"Appearance mode");
  row.Children.Add(form.Mode);
  row.Children.Add(Caption("Accent"));
  var swatches=new List<Button>();
  form.Code=new TextBox{Width=90,Padding=new Thickness(6,5,6,5),VerticalContentAlignment=VerticalAlignment.Center,MaxLength=7,Margin=new Thickness(5,0,8,0),ToolTip="Enter #RRGGBB or leave blank for Graphite."};
  System.Windows.Automation.AutomationProperties.SetName(form.Code,"Hex accent color");
  var names=new[]{"Graphite","Cobalt","Moss","Ember","Violet","Copper","Teal"};
  var values=new[]{"","#316AE2","#659849","#D44658","#9566D9","#CE7A30","#138C84"};
  for(int i=0;i<values.Length;i++){
   string value=values[i];
   var circle=new System.Windows.Shapes.Ellipse{Fill=new SolidColorBrush(Theme.Parse(value==""?"#798290":value)),Width=20,Height=20};
   var b=Btn("",()=>form.Code.Text=value,names[i]);
   b.Content=circle;b.Padding=new Thickness(5);b.Margin=new Thickness(0,0,2,0);
   System.Windows.Automation.AutomationProperties.SetName(b,names[i]);
   swatches.Add(b);row.Children.Add(b);
  }
  row.Children.Add(form.Code);
  var picker=Btn("Pick color…",()=>{
   using(var dlg=new System.Windows.Forms.ColorDialog{FullOpen=true,AnyColor=true}){
    var c=Theme.Valid(form.Hex)?Theme.Parse(form.Hex):Theme.Brush("Prime").Color;
    dlg.Color=System.Drawing.Color.FromArgb(c.R,c.G,c.B);
    if(dlg.ShowDialog(new ColorOwner(w))==System.Windows.Forms.DialogResult.OK)
     form.Code.Text=$"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
   }
  });
  row.Children.Add(picker);
  var note=new TextBlock{Foreground=Theme.Brush("Muted"),FontSize=13,Margin=new Thickness(0,6,0,0),TextWrapping=TextWrapping.Wrap};
  parent.Children.Add(note);
  void Preview(){
   if(form.Mode.SelectedIndex<0)return;
   previewMode=(string)form.Mode.SelectedItem;
   if(form.Valid)previewHex=form.Hex;
   Appearance();
   for(int i=0;i<values.Length;i++)swatches[i].Background=values[i]==form.Hex?Theme.Brush("Selected"):Theme.Brush("Panel");
   note.Text=!form.Valid?"Enter a six-digit hex color such as #316AE2.":form.Hex==""?"Graphite uses a neutral accent that adapts to the mode.":"Custom accent "+form.Hex+"   |   Text and highlights adjust for contrast.";
  }
  form.Mode.SelectionChanged+=(s,e)=>Preview();
  form.Code.TextChanged+=(s,e)=>{if(form.Code.Text.Length==6&&Theme.Valid("#"+form.Code.Text)){form.Code.Text="#"+form.Code.Text;form.Code.CaretIndex=7;}Preview();};
  return form;
 }
 class ColorOwner:System.Windows.Forms.IWin32Window {
  public IntPtr Handle{get;}
  public ColorOwner(Window win){Handle=new System.Windows.Interop.WindowInteropHelper(win).Handle;}
 }
}
