using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Schneegans.Unattend;

class BuildModifier(ModifierContext context) : Modifier(context)
{
  public override void Process()
  {
    var metadata = typeof(BuildModifier).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToArray();
    var revision = Array.Find(metadata, item => item.Key == "GeneratorSourceRevision")?.Value;
    if (revision == null || !Regex.IsMatch(revision, @"\A[0-9a-fA-F]{40}\z")) return;

    var repository = Array.Find(metadata, item => item.Key == "GeneratorSourceRepository")?.Value;
    if (string.IsNullOrEmpty(repository)) repository = "tigerJX95/UnattendLocal";
    if (!Regex.IsMatch(repository, @"\A[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,37}[a-zA-Z0-9])?/(?!\.{1,2}\z)[a-zA-Z0-9_.-]{1,100}\z")) return;

    Document.SelectSingleNodeOrThrow("//s:Build/s:Commit/s:Hash", NamespaceManager).InnerText = revision;
    Document.SelectSingleNodeOrThrow("//s:Build/s:Commit/s:GitHubUrl", NamespaceManager).InnerText =
      $"https://github.com/{repository}/commit/{revision}";
  }
}
