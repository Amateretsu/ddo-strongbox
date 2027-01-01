// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

// Only for Strongbox-owned files. Trove and DDOBuilder inputs remain read-only.
internal static class LocalFiles {
 internal static string ProfileFolder=>Path.Combine(
  Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VaultTrove");

 // Missing profiles are normal. Propagate other errors to the feature's write guard.
 internal static string ReadOptionalText(string file){
  try{
   using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
   using(var reader=new StreamReader(stream,new UTF8Encoding(false,true)))return reader.ReadToEnd();
  }catch(FileNotFoundException){return null;}
  catch(DirectoryNotFoundException){return null;}
 }
 internal static T ReadOptionalJson<T>(string file) where T:class{
  var text=ReadOptionalText(file);
  if(text==null)return null;
  return new JavaScriptSerializer().Deserialize<T>(text)??throw new InvalidDataException("Missing JSON data.");
 }
 internal static void WriteJson(string file,object value){
  WriteText(file,new JavaScriptSerializer().Serialize(value));
 }
 internal static void WriteText(string file,string text,Action<string> validate=null){
  Replace(file,stream=>{
   using(var writer=new StreamWriter(stream,new UTF8Encoding(false,true)))writer.Write(text);
  },validate);
 }
 internal static void WriteBytes(string file,byte[] bytes){
  Replace(file,stream=>stream.Write(bytes,0,bytes.Length),null);
 }
 static void Replace(string file,Action<Stream> write,Action<string> validate){
  file=Path.GetFullPath(file);
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  // A sibling temp file keeps the rename on the same volume.
  string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  bool created=false;
  try{
   using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;
    write(stream);
   }
   validate?.Invoke(temp);
   if(File.Exists(file))File.Replace(temp,file,null);
   else File.Move(temp,file);
   created=false;
  }finally{
   if(created)File.Delete(temp);
  }
 }
}
