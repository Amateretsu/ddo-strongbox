// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Threading;

static class Benchmarks {
 [STAThread] static int Main(){
  string root=Path.Combine(Path.GetTempPath(),"StrongboxBench-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  try{
   Cache.Root=Path.Combine(root,"Trove");
   AppDomain.MonitoringIsEnabled=true;
   new Application();
   View.Benchmark(root);
   return 0;
  }catch(Exception error){Console.Error.WriteLine(error);return 1;}
  finally{Directory.Delete(root,true);}
 }
}
partial class View {
 internal static void Benchmark(string root){
  var view=new View{profileFolder=root};
  view.InitLayout(true);
  view.w.Width=1100;view.w.Height=700;view.w.Opacity=0;view.w.ShowActivated=false;view.w.ShowInTaskbar=false;
  view.w.Show();
  try{
   foreach(int size in new[]{500,2500,10000})view.Measure(root,size);
  }finally{view.w.Close();}
 }
 // Each character adds 250 items. Four copies per catalog entry at larger sizes.
 static void Fixture(string file,int size){
  var folder=Directory.CreateDirectory(Path.Combine(Cache.Root,"World","Account")).FullName;
  var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
  var catalog=new QuestCatalog{Version=1,Items=new List<QuestCatalog.Entry>()};
  int unique=size/4;
  string Name(int id)=>(id%5==0?"Azure":"Amber")+" Traveler’s "+(id%2==0?"Ring":"Belt")+" "+id;
  for(int id=0;id<unique;id++){
   catalog.Items.Add(new QuestCatalog.Entry{Name=Name(id),ML=id%32+1,Source="Source",Kind="Jewelry",
    Quest="Quest "+id%80,Pack="Pack "+id%10,Effects=new List<QuestCatalog.Modifier>{
     new QuestCatalog.Modifier{Key="AbilityBonus",Target="Dexterity",Bonus="Quality",Rank="2"}}});
  }
  catalog.Save(file);
  File.WriteAllText(Path.Combine(folder,"account.json"),"{\"Server\":\"World\",\"SchemaVersion\":4}");
  for(int offset=0;offset<size;offset+=250){
   var rows=new List<object>();
   for(int i=offset;i<offset+250;i++){
    int id=i*37%unique;
    rows.Add(new {Name=Name(id),MinimumLevel=id%32+1,Container="Inventory",ItemType="Jewelry",
     EquipsTo=new[]{id%2==0?"Finger":"Waist"},Effects=new[]{
      new{Name="Insightful Strength +"+(1+i%8)},new{Name="Fortification +"+(1+i%100)+"%"},
      new{Name="Mythic Weapon Boost +"+(1+i%4)}},
     AugmentSlots=new[]{new{Name="Blue",Effect=new{Name="Diamond of Strength +"+(1+i%12)}}}});
   }
   var character="Test"+offset;
   File.WriteAllText(Path.Combine(folder,character+"-inventory.json"),json.Serialize(new{SchemaVersion=4,Server="World",Name=character,Inventory=rows}));
   File.WriteAllText(Path.Combine(folder,character+"-bank.json"),json.Serialize(new{SchemaVersion=4,Server="World",Name=character}));
  }
 }
 void Measure(string root,int size){
  string file=Path.Combine(root,"catalog.json");
  Fixture(file,size);
  void Flush(){
   w.UpdateLayout();
   w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
  }
  double ui=0;
  void Reload(){
   var next=ReadInventory(file,root).GetAwaiter().GetResult();
   var watch=Stopwatch.StartNew();
   CommitInventory(next);
   Flush();
   ui=watch.Elapsed.TotalMilliseconds;
   if(db.Rows.Count!=size||drops.Count!=size/4||grid.Items.Count!=size)throw new Exception("Incomplete fixture");
  }
  double Median(List<double> values)=>values.OrderBy(n=>n).ElementAt(values.Count/2);
  void Time(string label,int runs,Action work){
   work();Flush();
   GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
   var times=new List<double>();var allocations=new List<double>();var commits=new List<double>();
   for(int i=0;i<runs;i++){
    long start=AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
    var timer=Stopwatch.StartNew();work();Flush();timer.Stop();
    allocations.Add((AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize-start)/1048576.0);
    times.Add(timer.Elapsed.TotalMilliseconds);commits.Add(ui);
   }
   Console.WriteLine(FormattableString.Invariant($"{size} {label} median_ms={Median(times):F2} allocated_MiB={Median(allocations):F2}")+
    (label=="refresh"?FormattableString.Invariant($" ui_ms={Median(commits):F2} retained_MiB={GC.GetTotalMemory(true)/1048576.0:F2}"):""));
  }
  Time("refresh",3,Reload);
  Time("name",7,()=>{Quick.Text=Quick.Text=="Azure"?"Amber":"Azure";});
  Time("typing",7,()=>{
   foreach(string term in new[]{"A","Az","Azu","Azur","Azure"})Quick.Text=term;
   if(grid.Items.Count!=size/5)throw new Exception("Incorrect name results");
  });
  Quick.Clear();
  Apply(new Query{Root=Rule.Group(false,Rule.Make("Minimum level","8","at least"),
   Rule.Group(true,Rule.Make("Effect","Strength","at least","5"),Rule.Make("Effect","Dexterity")))},null);
  Time("advanced",7,()=>Filter());
  Apply(new Query(),null);
  Time("rank",7,()=>SetSort("Strength","Any",!highFirst));
  if(grid.Items.Count!=size||grid.Items.Cast<Item>().Any(x=>!x.SortRank.HasValue))throw new Exception("Incorrect ranks");
  SetSort(null,null,true);
 }
}
