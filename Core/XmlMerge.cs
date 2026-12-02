using System.Text;
using System.Xml;
namespace UnattendLocal.Core;

// Apply only changes between the imported editable baseline and the newly generated document.
// Unchanged source content survives. Ambiguous or conflicting replacements fail atomically.
public static class XmlMerge {
 public const string Namespace="urn:schemas-microsoft-com:unattend";
 public const int MaxLength=16*1024*1024;
 public static XmlDocument Read(string text)=>RequireAnswerFile(Parse(text));
 internal static XmlDocument Parse(string text){
  if(string.IsNullOrWhiteSpace(text)||text.Length>MaxLength)throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.f7822795de82"));
  var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=MaxLength,MaxCharactersFromEntities=0};
  // Enforce structural limits while streaming, before allocating the DOM.
  using(var reader=XmlReader.Create(new StringReader(text),settings)){
   int elements=0;
   while(reader.Read()){
    if(reader.NodeType==XmlNodeType.ProcessingInstruction)throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.e9ff59c64388"));
    if(reader.NodeType==XmlNodeType.Element&&(reader.Depth>=128||++elements>50000))
     throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.ae59f5f618b6"));
   }
  }
  var doc=new XmlDocument{XmlResolver=null,PreserveWhitespace=true};
  using(var reader=XmlReader.Create(new StringReader(text),settings))doc.Load(reader);
  // Keep literal spaces in password values while continuing to discard XML indentation.
  RemoveFormattingWhitespace(doc);
  foreach(XmlElement element in doc.SelectNodes("//*")!.Cast<XmlElement>().ToArray())
   if(!IsPasswordValue(element))RemoveFormattingWhitespace(element);
  doc.PreserveWhitespace=false;
  return doc;
 }
 private static void RemoveFormattingWhitespace(XmlNode parent){
  for(var child=parent.LastChild;child!=null;){
   var previous=child.PreviousSibling;
   if(child.NodeType==XmlNodeType.Whitespace)parent.RemoveChild(child);
   child=previous;
  }
 }
 internal static bool IsAnswerFile(XmlElement? root)=>root is {LocalName:"unattend",NamespaceURI:Namespace};
 internal static XmlDocument RequireAnswerFile(XmlDocument doc){
  if(!IsAnswerFile(doc.DocumentElement))throw new ArgumentException(global::UnattendLocal.Localization.UiText.Source("text.b5484829fe54"));
  return doc;
 }
 public static string Identity(XmlElement e){
  string id=e.NamespaceURI+"|"+e.LocalName;
  if(e.HasAttribute("keyValue","http://schemas.microsoft.com/WMIConfig/2002/State"))id+="|keyValue="+e.GetAttribute("keyValue","http://schemas.microsoft.com/WMIConfig/2002/State");
  foreach(var a in new[]{"pass","name","processorArchitecture","path"})if(e.HasAttribute(a))id+="|"+a+"="+(a=="path"?XmlImportPaths.Path(e.GetAttribute(a)):e.GetAttribute(a));
  if(e.LocalName is "RunSynchronousCommand" or "SynchronousCommand" or "ModifyPartition" or "CreatePartition")id+="|Order="+e.ChildNodes.OfType<XmlElement>().FirstOrDefault(n=>n.LocalName=="Order")?.InnerText;
  if(e.LocalName is "LocalAccount")id+="|Name="+e.ChildNodes.OfType<XmlElement>().FirstOrDefault(n=>n.LocalName=="Name")?.InnerText;
  if(e.LocalName is "Disk")id+="|DiskID="+e.ChildNodes.OfType<XmlElement>().FirstOrDefault(n=>n.LocalName=="DiskID")?.InnerText;
  if(e.LocalName is "MetaData")id+="|Key="+e.ChildNodes.OfType<XmlElement>().FirstOrDefault(n=>n.LocalName=="Key")?.InnerText;
  // TCPIP Route entries use the native Identifier child as their list key.
  // Scope this to that native hierarchy; unrelated XML keeps its original rules.
  if(e.NamespaceURI==Namespace&&e.LocalName=="Route"&&e.ParentNode is XmlElement routes&&routes.LocalName=="Routes"&&routes.NamespaceURI==Namespace&&routes.ParentNode?.ParentNode?.ParentNode is XmlElement tcp&&tcp.LocalName=="component"&&tcp.GetAttribute("name")==StaticIPv4Settings.Tcp)
   id+="|Identifier="+e.ChildNodes.OfType<XmlElement>().FirstOrDefault(n=>n.NamespaceURI==Namespace&&n.LocalName=="Identifier")?.InnerText;
  return id;
 }
 private static Dictionary<string,XmlElement> Children(XmlElement e){
  var result=new Dictionary<string,XmlElement>();
  foreach(var child in e.ChildNodes.OfType<XmlElement>())if(!result.TryAdd(Identity(child),child))throw new ArgumentException(global::UnattendLocal.Localization.UiText.Concat(new object?[] { global::UnattendLocal.Localization.UiText.Source("text.266443c5b92a"), e.LocalName, " / ", child.LocalName, global::UnattendLocal.Localization.UiText.Source("text.6be3f1d79588") },new bool[]{false,true,false,true,false}));
  return result;
 }
 private static Dictionary<string,string> Attributes(XmlElement e)=>e.Attributes.Cast<XmlAttribute>().Where(a=>a.NamespaceURI!="http://www.w3.org/2000/xmlns/").ToDictionary(a=>a.NamespaceURI+"|"+a.LocalName,a=>a.Value);
 // Keep canonical fingerprints compatible with existing editable XML snapshots.
 public static string Canonical(XmlElement e)=>Canonical(e,false);
 private static string Canonical(XmlElement e,bool exactPasswords){
  var sb=new StringBuilder();sb.Append('{').Append(e.NamespaceURI).Append('}').Append(e.LocalName).Append('[');
  foreach(var a in Attributes(e).OrderBy(a=>a.Key))sb.Append(a.Key.Length).Append(':').Append(a.Key).Append('=').Append(a.Value.Length).Append(':').Append(a.Value);
  sb.Append(']');
  var children=e.ChildNodes.OfType<XmlElement>().ToArray();
  if(children.Length==0){string value=exactPasswords?ComparableText(e):Normalize(e.InnerText);sb.Append(value.Length).Append(':').Append(value);}
  else foreach(var child in children)sb.Append(Canonical(child,exactPasswords));
  return sb.Append("</>").ToString();
 }
 public static bool Equal(XmlElement? a,XmlElement? b)=>a==null?b==null:b!=null&&Canonical(a,true)==Canonical(b,true);
 private static bool IsPasswordValue(XmlElement e)=>e.LocalName=="Value"&&e.NamespaceURI==Namespace&&
  e.ParentNode is XmlElement {NamespaceURI:Namespace,LocalName:"Password" or "AdministratorPassword"};
 private static string ComparableText(XmlElement e)=>IsPasswordValue(e)?e.InnerText:Normalize(e.InnerText);
 private static string Normalize(string text)=>text.Replace("\r\n","\n").Replace('\r','\n').Trim();
 private static Exception Conflict(string path)=>new ArgumentException(global::UnattendLocal.Localization.UiText.Concat(new object?[] { global::UnattendLocal.Localization.UiText.Source("text.3d67795104d8"), path, global::UnattendLocal.Localization.UiText.Source("text.8be88ce22898") },new bool[]{false,true,false}));
 public static XmlDocument Apply(string source,string baseline,XmlDocument updated)=>Apply(Read(source),Read(baseline),updated);
 internal static XmlDocument Apply(XmlDocument source,XmlDocument baseline,XmlDocument updated,Func<string,string,string,string,string?>? scriptMerge=null){
  Merge(source.DocumentElement!,baseline.DocumentElement!,updated.DocumentElement!,"unattend",scriptMerge);return source;
 }
 private static void Merge(XmlElement target,XmlElement before,XmlElement after,string path,Func<string,string,string,string,string?>? scriptMerge){
  if(Equal(before,after))return;
  var oldAttrs=Attributes(before);var newAttrs=Attributes(after);
  foreach(var key in oldAttrs.Keys.Union(newAttrs.Keys)){
   oldAttrs.TryGetValue(key,out var oldValue);newAttrs.TryGetValue(key,out var newValue);if(oldValue==newValue)continue;
   var split=key.IndexOf('|');var space=key[..split];var name=key[(split+1)..];var current=target.HasAttribute(name,space)?target.GetAttribute(name,space):null;
   if(current!=oldValue&&current!=newValue)throw Conflict(path+"/@"+name);
   if(newValue==null)target.RemoveAttribute(name,space);else target.SetAttribute(name,space,newValue);
  }
  var old=Children(before);var next=Children(after);var actual=Children(target);
  if(old.Count==0&&next.Count==0){
   string previous=ComparableText(before),replacement=ComparableText(after);
   if(previous==replacement)return;
   if(actual.Count!=0)throw Conflict(path);
   string current=ComparableText(target);
   if(current==replacement)return;
   if(current==previous||LanguagePreferences.MatchesImportedBaseline(target,current,previous)){target.InnerText=after.InnerText;return;}
   if(target.LocalName=="File"&&target.GetAttribute("path").EndsWith(".ps1",StringComparison.OrdinalIgnoreCase)){
    target.InnerText=scriptMerge?.Invoke(target.GetAttribute("path"),target.InnerText,before.InnerText,after.InnerText) ?? MergeScript(target.InnerText,before.InnerText,after.InnerText,path);return;
   }
   throw Conflict(path);
  }
  foreach(var key in old.Keys.Union(next.Keys)){
   old.TryGetValue(key,out var b);next.TryGetValue(key,out var a);actual.TryGetValue(key,out var t);var childPath=path+" / "+(a??b)!.LocalName;
   if((a??b)!.HasAttribute("path"))childPath+=" ("+(a??b)!.GetAttribute("path")+")";
   else if((a??b)!.HasAttribute("name"))childPath+=" ("+(a??b)!.GetAttribute("name")+")";
   if(Equal(b,a))continue;
   if(b==null){
    if(t!=null){if(!Equal(t,a))throw Conflict(childPath);continue;}
    // Insert relative to generated neighbours to preserve Windows component order.
    var following=a!.NextSibling;XmlElement? anchor=null;
    while(following!=null){if(following is XmlElement f&&actual.TryGetValue(Identity(f),out anchor))break;following=following.NextSibling;}
    var node=target.OwnerDocument!.ImportNode(a,true);if(anchor==null)target.AppendChild(node);else target.InsertBefore(node,anchor);continue;
   }
   if(a==null){if(t==null)continue;if(!Equal(t,b))throw Conflict(childPath);target.RemoveChild(t);continue;}
   if(t==null)throw Conflict(childPath);Merge(t,b,a,childPath,scriptMerge);
  }
 }
 internal static string MergeScript(string source,string baseline,string updated,string path){
  const int maxLines=100_000,maxComparisons=4_000_000;
  Exception TooLarge()=>Conflict(global::UnattendLocal.Localization.UiText.Concat(new object?[] { path, global::UnattendLocal.Localization.UiText.Source("text.ce4aa7191923") },new bool[]{true,false}));
  string[] Lines(string text){
   var lines=Normalize(text).Split('\n',maxLines+1);
   if(lines.Length>maxLines)throw TooLarge();
   return lines;
  }
  var b=Lines(baseline);var a=Lines(updated);var s=Lines(source).ToList();
  if((long)b.Length*a.Length>maxComparisons)throw TooLarge();
  var lcs=new int[b.Length+1,a.Length+1];
  for(int i=b.Length-1;i>=0;i--)for(int j=a.Length-1;j>=0;j--)lcs[i,j]=b[i]==a[j]?lcs[i+1,j+1]+1:Math.Max(lcs[i+1,j],lcs[i,j+1]);
  var hunks=new List<(int Start,int End,List<string> Replacement)>();int x=0,y=0;
  while(x<b.Length||y<a.Length){
   if(x<b.Length&&y<a.Length&&b[x]==a[y]){x++;y++;continue;}
   int start=x;var replacement=new List<string>();
   while(x<b.Length||y<a.Length){
    if(x<b.Length&&y<a.Length&&b[x]==a[y])break;
    if(y<a.Length&&(x==b.Length||lcs[x,y+1]>=lcs[x+1,y]))replacement.Add(a[y++]);else x++;
   }
   hunks.Add((start,x,replacement));
  }
  // Every edit needs an exact unique match including surrounding unchanged lines.
  bool generatedStage=System.Text.RegularExpressions.Regex.IsMatch(path,@"\\(?:Specialize|DefaultUser|FirstLogon|UserOnce)\.ps1(?:\)|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase,TimeSpan.FromSeconds(1));
  string Compare(string line)=>generatedStage?XmlImportPaths.Command(line):line;
  var comparisonSource=generatedStage?s.Select(Compare).ToList():s;
  long remainingComparisons=maxComparisons;
  foreach(var h in hunks.AsEnumerable().Reverse()){
   int left=Math.Max(0,h.Start-2),right=Math.Min(b.Length,h.End+2);
   var comparable=b[left..right].Select(Compare).ToArray();
   int candidates=s.Count-comparable.Length+1, match=-1;
   remainingComparisons-=(long)Math.Max(0,candidates)*comparable.Length;
   if(remainingComparisons<0)throw TooLarge();
   for(int i=0;i<candidates;i++){
    int offset=0;
    while(offset<comparable.Length&&comparisonSource[i+offset]==comparable[offset])offset++;
    if(offset!=comparable.Length)continue;
    if(match>=0){match=-1;break;}
    match=i;
   }
   if(match<0)throw Conflict(global::UnattendLocal.Localization.UiText.Concat(new object?[] { path, global::UnattendLocal.Localization.UiText.Source("text.5e022c20d552") },new bool[]{true,false}));
   int at=match+h.Start-left;
   s.RemoveRange(at,h.End-h.Start);s.InsertRange(at,h.Replacement);
   if(generatedStage){
    comparisonSource.RemoveRange(at,h.End-h.Start);
    comparisonSource.InsertRange(at,h.Replacement.Select(Compare));
   }
  }
  return global::UnattendLocal.Localization.UiText.Join('\n', s, false);
 }
}
