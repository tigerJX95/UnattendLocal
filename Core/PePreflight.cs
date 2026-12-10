using System.Text.RegularExpressions;
using Schneegans.Unattend;
namespace UnattendLocal.Core;

public static class PePreflight
{
 public static string ImageCheckerSource(){
  using var stream=typeof(PePreflight).Assembly.GetManifestResourceStream("UnattendLocal.Core.Resources.PeImageCheck.vbs")!;
  using var reader=new StreamReader(stream);return reader.ReadToEnd();
 }
 public static string ImageCheckerWriter()=>">X:\\UL-imagecheck.vbs (\r\n"+
  string.Join("\r\n",EchoProcessor.Process(ImageCheckerSource().Split('\n')))+"\r\n)\r\n";

 // Use the same script host as the preceding image check. Some Setup images
 // omit Findstr even though BCDBoot itself supports /bootex.
 internal static string BootExGuard()
 {
  const string checker = """
   Option Explicit
   Dim fso, file, help, line, optionName
   Set fso = CreateObject("Scripting.FileSystemObject")
   Set file = fso.OpenTextFile("X:\UL-bcdboot-help.txt", 1)
   help = file.ReadAll
   file.Close
   If InStr(help, Chr(0)) > 0 Then
     Set file = fso.OpenTextFile("X:\UL-bcdboot-help.txt", 1, False, -1)
     help = file.ReadAll
     file.Close
   End If
   For Each line In Split(Replace(help, vbCr, ""), vbLf)
     optionName = Split(Trim(Replace(line, vbTab, " ")) & " ", " ")(0)
     If LCase(optionName) = "/bootex" Then
       WScript.Echo "BCDBoot /bootex support verified."
       WScript.Quit 0
     End If
   Next
   WScript.Echo "BCDBoot help does not list /bootex."
   WScript.Quit 1
   """;
  var writer = ">X:\\UL-bootex.vbs (\r\n" +
   string.Join("\r\n", EchoProcessor.Process(checker.Split('\n'))) + "\r\n)";
  return $$"""
   bcdboot.exe /? >X:\UL-bcdboot-help.txt 2>&1
   {{writer}}
   cscript.exe //E:vbscript //Nologo X:\UL-bootex.vbs >X:\UL-bootex.out 2>&1
   set "UL_BOOTEX_CHECK_EXIT=%errorlevel%"
   type X:\UL-bootex.out
   if not "%UL_BOOTEX_CHECK_EXIT%"=="0" call :fail "Cannot verify BCDBoot /bootex support. See X:\UL-bootex.out. No disk was formatted."

   """;
 }
 public static string Keyboard(string script){
  var matches=Regex.Matches(script,@"(?m)^wpeutil\.exe SetKeyboardLayout [^\r\n]+");
  if(matches.Count>1)throw new InvalidOperationException("Unexpected PE keyboard command count.");
  if(matches.Count==0)return script;
  var line=matches[0];string argument=line.Value["wpeutil.exe SetKeyboardLayout ".Length..];
  string replacement=Regex.IsMatch(argument,@"\A[0-9a-fA-F]{4}:[0-9a-fA-F]{8}\z")
   ? line.Value+" || call :print \"Warning: PE keyboard layout could not be changed.\""
   : "call :print \"PE input method is not a basic keyboard layout; keeping the current PE layout.\"";
  return script.Remove(line.Index,line.Length).Insert(line.Index,replacement);
 }
}
