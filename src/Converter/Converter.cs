// SPDX-License-Identifier: MPL-2.0
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;

sealed class Converter:Form {
 readonly TextBox folder=new TextBox{Dock=DockStyle.Fill,Margin=new Padding(0,5,10,0)};
 readonly Button browse=new Button{Text="Browse…",Dock=DockStyle.Fill};
 readonly Button convert=new Button{Text="Convert catalog",Width=160,Height=36};
 readonly Label status=new Label{Dock=DockStyle.Fill,AutoEllipsis=true,Text="Select a DDOBuilderV2 installation or its DataFiles folder."};
 bool working;
 static string Run(string input,string output){
  if(string.IsNullOrWhiteSpace(input))throw new InvalidDataException("Choose a source folder.");
  var data=BuilderCatalog.ConvertFolder(input.Trim().Trim('"'),output);
  data.Save(output);
  int other=data.Items.Count(x=>x.Other);
  int count=data.Items.Count;
  return $"{count:N0} {(count==1?"item":"items")}   /   {count-other:N0} quest or area   /   {other:N0} other   /   {data.Items.Count(x=>x.Icon!=null):N0} with icons\r\n"+
   $"{data.Items.Count(x=>x.Pack==null):N0} without a pack   /   {data.Items.Sum(x=>x.Effects.Count):N0} effect records.\r\n"+
   "In Settings choose Locally converted database. Save settings, then click Refresh in Inventory.";
 }
 Converter(){
  Text="DDO Strongbox Catalog Converter    "+Release.Version;
  Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Font;
  StartPosition=FormStartPosition.CenterScreen;
  ClientSize=new Size(675,425);MinimumSize=Size;
  BackColor=Color.FromArgb(24,26,30);ForeColor=Color.WhiteSmoke;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(24),ColumnCount=1,RowCount=8};
  Controls.Add(panel);
  foreach(int h in new[]{42,52,28,46,27,42,96,42})panel.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
  Label Line(string s)=>new Label{Text=s,Dock=DockStyle.Fill,AutoEllipsis=true};
  var title=Line("Build a local quest catalog");title.Font=new Font(Font.FontFamily,16,FontStyle.Bold);
  panel.Controls.Add(title);
  panel.Controls.Add(Line("Reads quests, items, structured effects and PNG icons. Conversion replaces your previous catalog only after validation. The original XML stays unchanged."));
  panel.Controls.Add(Line("DDOBuilderV2 folder"));
  var row=new TableLayoutPanel{ColumnCount=2,Dock=DockStyle.Fill,Margin=Padding.Empty};
  row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,106));
  row.Controls.Add(folder);row.Controls.Add(browse);panel.Controls.Add(row);
  panel.Controls.Add(Line("Private catalog"));
  panel.Controls.Add(new TextBox{ReadOnly=true,Text=QuestCatalog.DefaultFile,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,BackColor=BackColor,ForeColor=Color.LightSteelBlue});
  panel.Controls.Add(status);panel.Controls.Add(convert);
  foreach(var b in new[]{convert,browse}){b.BackColor=Color.FromArgb(218,226,239);b.ForeColor=Color.Black;b.FlatStyle=FlatStyle.Flat;}
  browse.Click+=(s,e)=>{
   using(var dlg=new FolderBrowserDialog{Description="Select DDOBuilderV2 or DataFiles",ShowNewFolderButton=false}){
    if(Directory.Exists(folder.Text))dlg.SelectedPath=folder.Text;
    if(dlg.ShowDialog(this)==DialogResult.OK)folder.Text=dlg.SelectedPath;
   }
  };
  convert.Click+=async(s,e)=>{
   var source=folder.Text;
   working=true;convert.Enabled=browse.Enabled=folder.Enabled=false;
   status.Text="Reading XML and validating records…";
   try{status.Text=await Task.Run(()=>Run(source,QuestCatalog.DefaultFile));}
   catch(Exception ex){status.Text="Conversion failed. The previous catalog was preserved.";MessageBox.Show(this,ex.Message,"Conversion failed",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   finally{working=false;convert.Enabled=browse.Enabled=folder.Enabled=true;}
  };
  FormClosing+=(s,e)=>{if(working&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
  AcceptButton=convert;
 }
 [STAThread] static int Main(string[] args){
  if(args.Length==0){
   Application.EnableVisualStyles();Application.Run(new Converter());return 0;
  }
  try{
   if(args[0]!="--convert"||(args.Length!=2&&args.Length!=3))return 2;
   string dest=args.Length==2?QuestCatalog.DefaultFile:Path.GetFullPath(args[2]);
   if(!dest.EndsWith(".json",StringComparison.OrdinalIgnoreCase))return 2;
   Run(args[1],dest);return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
 }
}
