using System.Security.AccessControl;
using System.Text;
using System.Xml;
using UnattendLocal.Core;
using UnattendLocal.Localization;

static class V171Tests
{
    public static int Run(GeneratorService g)
    {
        int count = 0;
        void Check(bool ok, string reason)
        {
            if (!ok) throw new Exception("V1.71: " + reason);
            count++;
        }
        const string setup = "/u:unattend/u:settings[@pass='windowsPE']/u:component[@name='Microsoft-Windows-Setup']/u:UserData/u:ProductKey";
        const string activation = "/u:unattend/u:settings[@pass='specialize']/u:component[@name='Microsoft-Windows-Shell-Setup']/u:ProductKey";
        const string key = setup + "/u:Key";
        const string show = setup + "/u:WillShowUI";
        const string fixture = "AAAAA-BBBBB-CCCCC-DDDDD-EEEEE";
        const string other = "FFFFF-GGGGG-HHHHH-IIIII-JJJJJ";
        string manual = UiText.Source("text.5056d73b13ec"), generic = UiText.Source("text.cc706914a2ad"),
            custom = UiText.Source("text.2a5194b6a242"), firmware = UiText.Source("text.42a0cbd1b22f");
        XmlNode? Node(XmlDocument d, string path)
        {
            var ns = new XmlNamespaceManager(d.NameTable);
            ns.AddNamespace("u", XmlMerge.Namespace);
            return d.SelectSingleNode(path, ns);
        }
        XmlDocument Export(InstallPlan p, bool keepSnapshot = false)
        {
            var doc = XmlMerge.Read(Encoding.UTF8.GetString(g.Generate(p)));
            if (!keepSnapshot) XmlPlanImport.RemoveSnapshot(doc);
            return doc;
        }
        InstallPlan Import(XmlDocument d) => XmlPlanImport.Import(d.OuterXml, g);
        InstallPlan Fresh(string mode)
        {
            var p = InstallPlan.New();
            p.Users[0].Password = "FixtureOnly_171!";
            p.EditionMode = mode;
            return p;
        }
        void Reject(XmlDocument d, string message)
        {
            var p = Import(d);
            Check(p.ImportedXml!.Blockers.Contains(UiText.Source(message)), "ambiguous native field must block");
            Check(!p.ImportedXml.Blockers.Concat(p.ImportedXml.Notices).Any(s => s.Contains(fixture) || s.Contains(other)),
                "no keys in import messages");
            try { g.Generate(p); } catch (ArgumentException) { count++; return; }
            throw new Exception("Ambiguous credential allowed");
        }
        var plain = Export(Fresh(manual));
        var interactive = Import(plain);
        Check(interactive.EditionMode == manual && interactive.CustomProductKey == "" && !interactive.UseActivationKey,
            "interactive without comment");
        var again = Export(interactive);
        Check(Node(again, show)?.InnerText == "Always" && Node(again, activation) == null, "no synthetic activation");
        Check(Import(Export(Fresh(firmware))).EditionMode == firmware, "firmware without a key");

        var edu = Fresh(generic);
        edu.EditionId = "education";
        edu.ImageSelection = UiText.Source("text.9cbbdbe44e5d");
        edu.ImageIndex = 3;
        string publicKey = g.GenericInstallationKey(edu.EditionId);
        var lower = Export(edu);
        Node(lower, key)!.InnerText = " " + publicKey.ToLowerInvariant() + " ";
        var imported = Import(lower);
        Check(imported.EditionMode == generic && imported.EditionId == edu.EditionId && imported.CustomProductKey == "",
            "case and surrounding whitespace do not change SKU");
        Check(imported.ImageIndex == 3 && imported.ImageSelection == edu.ImageSelection, "image index independent of SKU");
        Check(Node(Export(imported), key)!.InnerText == Node(lower, key)!.InnerText, "unchanged import retains original spelling");
        imported.EditionId = "pro";
        var edited = Export(imported);
        Check(Node(edited, key)?.InnerText == g.GenericInstallationKey("pro") && Node(edited, activation) == null,
            "moving to another SKU after lower-case import");
        Check(Import(edited).ImageIndex == 3, "SKU edit retains image index");
        foreach (var edition in g.Editions)
            Check(g.EditionIdForKey(g.GenericInstallationKey(edition.Id).ToLowerInvariant()) == edition.Id,
                "catalog roundtrip " + edition.Id);

        var contradictory = Export(edu);
        var stale = Fresh(generic);
        stale.EditionId = "pro";
        stale.UseActivationKey = true;
        stale.ActivationProductKey = other;
        XmlPlanImport.AddSnapshot(contradictory, stale);
        var fixedUp = Import(contradictory);
        Check(fixedUp.EditionId == edu.EditionId && !fixedUp.UseActivationKey && fixedUp.ActivationProductKey == "" &&
            fixedUp.ImportedXml!.Notices.Contains(UiText.Source("xml.snapshot.nativeValues")), "stale recovery note");
        var same = Fresh(generic);
        same.EditionId = edu.EditionId;
        same.UseActivationKey = true;
        same.ActivationProductKey = publicKey;
        var sameImport = Import(Export(same));
        Check(sameImport.UseActivationKey && sameImport.ActivationProductKey == publicKey, "explicit equal generic activation");
        var typed = Fresh(custom);
        typed.CustomProductKey = publicKey;
        Check(Import(Export(typed, true)).EditionMode == custom, "preserve explicit manual entry of a public key");
        typed.CustomProductKey = fixture;
        var implicitKey = Import(Export(typed));
        Check(implicitKey.CustomProductKey == fixture && !implicitKey.UseActivationKey, "implicit activation");
        typed.UseActivationKey = true;
        typed.ActivationProductKey = fixture;
        Check(Import(Export(typed, true)).UseActivationKey, "explicit equal custom activation with snapshot");
        typed.ActivationProductKey = other;
        var both = Import(Export(typed));
        Check(both.CustomProductKey == fixture && both.UseActivationKey && both.ActivationProductKey == other,
            "separate installation and activation");
        var redacted = PlanStore.Serialize(both, false);
        Check(!redacted.Contains(fixture) && !redacted.Contains(other), "no native keys in scrubbed JSON");
        foreach (string path in new[] { setup, key, show, activation })
        {
            var dup = Export(typed);
            var node = Node(dup, path)!;
            node.ParentNode!.AppendChild(node.CloneNode(true));
            Reject(dup, path == activation ? "import.credentials.activationKey" : "import.credentials.installKey");
        }
        var nested = Export(typed);
        var child = nested.CreateElement("Nested", XmlMerge.Namespace);
        child.InnerText = fixture;
        Node(nested, key)!.RemoveAll();
        Node(nested, key)!.AppendChild(child);
        Reject(nested, "import.credentials.installKey");
        var unrelated = Export(typed);
        var extra = Node(unrelated, setup)!.ParentNode!.CloneNode(true);
        unrelated.DocumentElement!.PrependChild(extra);
        extra.SelectSingleNode("*/*[local-name()='Key']")!.InnerText = other;
        Check(Import(unrelated).CustomProductKey == fixture, "ignore out-of-scope UserData");

        foreach (var source in new[] { plain, lower })
        {
            var legacy = Import(source);
            legacy.EditionMode = custom;
            legacy.CustomProductKey = Node(source, key)!.InnerText;
            legacy.EditionId = "pro";
            var old = Fresh(custom);
            old.CustomProductKey = legacy.CustomProductKey;
            old.ImageSelection = legacy.ImageSelection;
            old.ImageIndex = legacy.ImageIndex;
            legacy.ImportedXml!.BaselineXml = Encoding.UTF8.GetString(g.GenerateImportBaseline(old));
            var loaded = PlanStore.Deserialize(PlanStore.Serialize(legacy, true));
            Check(loaded.CustomProductKey == "" && (source == plain ? loaded.EditionMode == manual :
                loaded.EditionMode == generic && loaded.EditionId == edu.EditionId), "migrate unedited legacy import");
            Check(loaded.ImportedXml!.SourceXml == legacy.ImportedXml.SourceXml &&
                Node(XmlMerge.Read(loaded.ImportedXml.BaselineXml), activation) == null, "repair baseline only");
            Check(Node(Export(loaded), activation) == null, "migrated export has no phantom activation");
            legacy.CustomProductKey = fixture;
            var changed = PlanStore.Deserialize(PlanStore.Serialize(legacy, true));
            Check(changed.CustomProductKey == fixture && changed.EditionMode == custom, "do not migrate user edits");
        }

        var dir = Directory.CreateTempSubdirectory("ul-save-test-");
        try
        {
            string path = Path.Combine(dir.FullName, "plan.json");
            AtomicFile.WriteAllBytes(path, [1]);
            if (OperatingSystem.IsWindows())
            {
                var file = new FileInfo(path);
                var acl = file.GetAccessControl(AccessControlSections.Access);
                acl.SetAccessRuleProtection(true, true);
                file.SetAccessControl(acl);
                string Dacl() => file.GetAccessControl(AccessControlSections.Access).GetSecurityDescriptorSddlForm(AccessControlSections.Access);
                string before = Dacl();
                AtomicFile.WriteAllBytes(path, [2]);
                Check(before == Dacl(), "retain protected Windows DACL");
            }
            else
            {
                const UnixFileMode owner = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                Check((File.GetUnixFileMode(path) & ~owner) == 0, "private new file");
                File.SetUnixFileMode(path, owner);
                AtomicFile.WriteAllBytes(path, [2]);
                Check(File.GetUnixFileMode(path) == owner, "private replacement");
                string link = Path.Combine(dir.FullName, "link");
                File.CreateSymbolicLink(link, path);
                try { AtomicFile.WriteAllBytes(link, [3]); } catch (IOException) { }
                Check(File.ResolveLinkTarget(link, false) != null && File.ReadAllBytes(path)[0] == 2, "refuse symlink");
            }
            string race = Path.Combine(dir.FullName, "late.json");
            try { AtomicFile.Write(race, stream => { stream.WriteByte(3); File.WriteAllBytes(race, [4]); }); }
            catch (ArgumentException) { }
            Check(File.ReadAllBytes(race)[0] == 4, "preserve destination created while staging");
            Check(!dir.EnumerateFiles(".unattend-save-*").Any(), "cleanup after collision");
        }
        finally { dir.Delete(true); }
        return count;
    }
}
