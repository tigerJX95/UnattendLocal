using System.Text;
using System.Xml;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

static class ImportedCredentialTests
{
    public static int Run(GeneratorService generator)
    {
        int count = 0;
        void Check(bool ok, string message)
        {
            if (!ok) throw new Exception("Imported credentials: " + message);
            count++;
        }
        void RejectExport(InstallPlan plan, string message)
        {
            try { generator.Generate(plan); }
            catch (ArgumentException) { Check(true, message); return; }
            throw new Exception("Imported credentials: " + message);
        }

        XmlNode Node(XmlDocument doc, string path)
        {
            var ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("u", XmlMerge.Namespace);
            return doc.SelectSingleNode(path, ns)!;
        }

        var plan = InstallPlan.New();
        plan.Users[0].Password = "FixtureAccountPassword!";
        plan.ObscurePasswords = true;
        var original = Encoding.UTF8.GetString(generator.Generate(plan));
        foreach (bool omit in new[] { false, true })
        {
            var edited = XmlMerge.Read(original);
            var password = Node(edited, "//u:LocalAccount/u:Password");
            if (omit) password.ParentNode!.RemoveChild(password);
            else Node(edited, "//u:LocalAccount/u:Password/u:Value").InnerText = "";
            var imported = XmlPlanImport.Import(edited.OuterXml, generator);
            Check(imported.Users[0].Password == "" && imported.Users[0].NeedsPassword && !imported.Users[0].AllowEmptyPassword,
                "blank or omitted account password requires an explicit choice");
            Check(imported.ImportedXml!.Blockers.Length == 0, "an empty password remains editable");
            RejectExport(imported, "unconfirmed empty password blocks export");
            imported.Users[0].Password = "[REDACTED]";
            imported.Users[0].NeedsPassword = false;
            RejectExport(imported, "an edited placeholder still blocks export");
            imported.Users[0].Password = "ReplacementPassword!";
            byte[] exported = generator.Generate(imported);
            var repaired = XmlPlanImport.Import(Encoding.UTF8.GetString(exported), generator);
            Check(repaired.Users[0].Password == "ReplacementPassword!" && !repaired.Users[0].NeedsPassword,
                "a replacement password is used in exported XML");
            string logon = Node(XmlMerge.Read(Encoding.UTF8.GetString(exported)), "//u:AutoLogon/u:Password/u:Value").InnerText;
            Check(Encoding.Unicode.GetString(Convert.FromBase64String(logon)) == "ReplacementPassword!Password",
                "a changed local password updates the linked automatic logon");

            var allowed = XmlPlanImport.Import(edited.OuterXml, generator);
            allowed.Users[0].AllowEmptyPassword = true;
            var accepted = XmlPlanImport.Import(Encoding.UTF8.GetString(generator.Generate(allowed)), generator);
            Check(accepted.Users[0].Password == "", "explicitly allowed empty password exports as empty");
        }

        foreach (string bad in new[] { "bad encoding!", "[Password redacted]", "[REDACTED]" })
        {
            var edited = XmlMerge.Read(original);
            Node(edited, "//u:LocalAccount/u:Password/u:Value").InnerText = bad;
            var imported = XmlPlanImport.Import(edited.OuterXml, generator);
            Check(imported.Users[0].Password == bad && imported.ImportedXml!.SourceXml.Contains(bad) &&
                imported.ImportedXml.Blockers.Contains(UiText.Source("import.credentials.local")), "invalid password text remains unchanged");
            RejectExport(imported, "invalid account password blocks export");
        }

        foreach (bool builtin in new[] { false, true })
        {
            var spaces = InstallPlan.New();
            spaces.ObscurePasswords = false;
            spaces.UseBuiltinAdministrator = builtin;
            spaces.Users[0].Password = spaces.BuiltinAdministratorPassword = " FixtureSpacePassword! ";
            var imported = XmlPlanImport.Import(Encoding.UTF8.GetString(generator.Generate(spaces)), generator);
            Check(!imported.ImportedXml!.Notices.Contains(UiText.Source("text.44f795ad4b14")),
                "the existing snapshot digest remains valid for plaintext credentials with spaces");
            string passwordPath = builtin ? "//u:UserAccounts/u:AdministratorPassword/u:Value" : "//u:LocalAccount/u:Password/u:Value";
            foreach (string replacement in new[] { "FixtureSpacePassword!", "  ", "  FixtureSpacePassword!" })
            {
                if (builtin) imported.BuiltinAdministratorPassword = replacement;
                else imported.Users[0].Password = replacement;
                byte[] edited = generator.Generate(imported);
                var exported = XmlMerge.Read(Encoding.UTF8.GetString(edited));
                Check(Node(exported, passwordPath).InnerText == replacement &&
                    Node(exported, "//u:AutoLogon/u:Password/u:Value").InnerText == replacement,
                    "whitespace remains significant in the account and its automatic logon");
                Check(!GeneratorService.Preview(edited).Contains("FixtureSpacePassword!", StringComparison.Ordinal),
                    "edited plaintext credentials are still masked in the preview");
                var reopened = XmlPlanImport.Import(Encoding.UTF8.GetString(edited), generator);
                Check((builtin ? reopened.BuiltinAdministratorPassword : reopened.Users[0].Password) == replacement,
                    "whitespace survives reopening the exported XML");
            }
        }

        var diagnosticPlan = InstallPlan.New();
        diagnosticPlan.DiskMode = InstallationSettings.Existing;
        diagnosticPlan.TargetDiskId = 1;
        diagnosticPlan.TargetPartitionId = 3;
        diagnosticPlan.ImageSelection = "按镜像索引";
        diagnosticPlan.ImageIndex = 6;
        diagnosticPlan.Users[0].Name = "PrivateOwner";
        diagnosticPlan.Users[0].DisplayName = "Private display name";
        diagnosticPlan.Users[0].Password = "FixturePrivatePassword!";
        diagnosticPlan.AutoLogon = true;
        byte[] source = generator.Generate(diagnosticPlan);
        var originalDoc = XmlMerge.Read(Encoding.UTF8.GetString(source));
        var extension = originalDoc.CreateElement("PrivatePayload", "https://private.example/");
        extension.SetAttribute("private", "SSO_SECRET");
        extension.InnerText = "PRIVATE_XML_CONTENT";
        originalDoc.DocumentElement!.AppendChild(extension);
        originalDoc.DocumentElement.AppendChild(originalDoc.CreateComment("PRIVATE_METADATA"));
        byte[] sample = Encoding.UTF8.GetBytes(originalDoc.OuterXml);
        string diagnosticXml = Encoding.UTF8.GetString(RedactedAnswerFile.Create(sample, generator));
        var diagnosticEnvelope = XmlMerge.Parse(diagnosticXml);
        Check(!XmlMerge.IsAnswerFile(diagnosticEnvelope.DocumentElement) &&
            XmlMerge.IsAnswerFile(diagnosticEnvelope.DocumentElement!.ChildNodes.OfType<XmlElement>().Single()),
            "diagnostic XML has a separate root and contains one native answer");
        bool nativeReadRejected = false;
        try { XmlMerge.Read(diagnosticXml); }
        catch (ArgumentException) { nativeReadRejected = true; }
        Check(nativeReadRejected, "the deployment reader rejects the diagnostic file");
        var diagnosticDoc = RedactedAnswerFile.ReadForImport(diagnosticXml);
        var diagnostic = XmlPlanImport.Import(diagnosticXml, generator);
        Check(diagnostic.ImportedXml!.Notices.Contains(UiText.Source("review.diagnostic.imported")) &&
            diagnostic.ImportedXml.Blockers.Contains(UiText.Source("review.diagnostic.placeholders")),
            "the import identifies the diagnostic and blocks unresolved placeholders");
        var user = diagnostic.Users.Single();
        Check(diagnostic.TargetDiskId == 1 && diagnostic.TargetPartitionId == 3 && diagnostic.ImageIndex == 6,
            "diagnostic XML round-trips target disk, partition, and image index");
        Check(user.Name == "TestUser1" && user.Administrator && diagnostic.AutoLogon &&
            Node(diagnosticDoc, "//u:AutoLogon/u:Username").InnerText == user.Name,
            "sample account preserves group and automatic logon reference");
        Check(user.Password == "" && user.NeedsPassword && !user.AllowEmptyPassword,
            "diagnostic account password is imported as pending");
        Check(!diagnosticXml.Contains("Private", StringComparison.OrdinalIgnoreCase) &&
            !diagnosticXml.Contains("SSO_SECRET") && !diagnosticXml.Contains("UnattendLocal:v1 ") &&
            !diagnosticXml.Contains(Convert.ToBase64String(Encoding.Unicode.GetBytes("FixturePrivatePassword!Password"))),
            "sample excludes plaintext and encoded credentials, unknown values, comments, and snapshot");
        RejectExport(diagnostic, "diagnostic configuration needs review before deployment");
        foreach (XmlNode commands in diagnosticDoc.SelectNodes("//*[local-name()='RunSynchronous' or local-name()='RunAsynchronous' or local-name()='FirstLogonCommands' or local-name()='LogonCommands']")!.Cast<XmlNode>().ToArray())
            commands.ParentNode!.RemoveChild(commands);
        var envelope = diagnosticEnvelope.DocumentElement!;
        envelope.ReplaceChild(diagnosticEnvelope.ImportNode(diagnosticDoc.DocumentElement!, true), envelope.ChildNodes.OfType<XmlElement>().Single());
        var repairedDiagnostic = XmlPlanImport.Import(diagnosticEnvelope.OuterXml, generator);
        repairedDiagnostic.Users[0].Password = "FixtureReplacementPassword!";
        repairedDiagnostic.Users[0].NeedsPassword = false;
        var repairedXml = Encoding.UTF8.GetString(generator.Generate(repairedDiagnostic));
        var reviewed = XmlPlanImport.Import(repairedXml, generator);
        Check(reviewed.Users[0].Name == "TestUser1" && reviewed.Users[0].Password == "FixtureReplacementPassword!" &&
            reviewed.TargetDiskId == 1 && reviewed.TargetPartitionId == 3 && reviewed.AutoLogon &&
            !reviewed.ImportedXml!.Notices.Contains(UiText.Source("review.diagnostic.imported")),
            "resolved diagnostic inputs can be exported with the replacement password");
        envelope.AppendChild(envelope.ChildNodes.OfType<XmlElement>().Single().CloneNode(true));
        bool duplicateAnswerRejected = false;
        try { XmlPlanImport.Import(diagnosticEnvelope.OuterXml, generator); }
        catch (ArgumentException) { duplicateAnswerRejected = true; }
        Check(duplicateAnswerRejected, "a diagnostic with multiple answer files is rejected");

        plan.EditionMode = "按 SKU 使用通用安装密钥";
        plan.EditionId = "pro";
        plan.WifiMode = WifiSettings.Wpa2;
        plan.Ssid = "Fixture";
        plan.WifiPassword = "FixtureWifiPassword!";
        var badFields = XmlMerge.Read(Encoding.UTF8.GetString(generator.Generate(plan)));
        Node(badFields, "//u:ProductKey/u:Key").InnerText = "INVALID-KEY";
        var file = Node(badFields, "//*[local-name()='File' and contains(@path,'Wifi.xml')]");
        file.InnerText = file.InnerText.Replace("FixtureWifiPassword!", "[REDACTED]", StringComparison.Ordinal);
        var badPlan = XmlPlanImport.Import(badFields.OuterXml, generator);
        Check(badPlan.ImportedXml!.SourceXml.Contains("INVALID-KEY") && badPlan.ImportedXml.SourceXml.Contains("[REDACTED]") &&
            badPlan.ImportedXml.Blockers.Contains(UiText.Source("import.credentials.installKey")) &&
            badPlan.ImportedXml.Blockers.Contains(UiText.Source("import.credentials.wifi")), "bad key and WLAN material are preserved with field-specific errors");
        RejectExport(badPlan, "invalid key and WLAN fields block export");

        // Exercise the view model's refresh path as well as the final XML export.
        var settings = InstallPlan.New();
        settings.Users[0].Name = "FixtureFirst";
        settings.Users[0].AllowEmptyPassword = true;
        settings.Users.Add(new() { Name = "FixtureSecond", AllowEmptyPassword = true });
        settings.ImageLanguage = "zh-CN";
        settings.Locale = "zh-Hans-CN";
        const string pinyin = "0804:{81d4e9c9-1d3b-41bc-9e6c-4b40bf79e35e}{fa550b04-5ad7-411f-a5ac-ca038ec515d7}";
        settings.Keyboard = pinyin;
        var shorthand = XmlMerge.Read(Encoding.UTF8.GetString(generator.Generate(settings)));
        foreach (XmlNode comment in shorthand.SelectNodes("//comment()")!.Cast<XmlNode>().ToArray())
            comment.ParentNode!.RemoveChild(comment);
        const string language = "//u:component[@name='Microsoft-Windows-International-Core']";
        foreach (string name in new[] { "InputLocale", "UserLocale", "SystemLocale" })
            Node(shorthand, language + "/u:" + name).InnerText = "zh-CN";

        var view = new MainViewModel();
        Check(view.ImportXml(shorthand.OuterXml, () => true) && view.Plan.Locale == "zh-Hans-CN" &&
            view.Plan.Keyboard == pinyin && view.Plan.ImportedXml is { Blockers.Length: 0, BaselineXml.Length: > 0 },
            "the Windows zh-CN input profile and regional format map to editable choices");
        string blockedSummary = UiText.Source("text.c82661157026");
        Check(view.XmlImportErrors.Contains("FixtureFirst") && view.XmlImportErrors.Contains("FixtureSecond") &&
            view.ConfigurationSummary.Contains(blockedSummary),
            "both accounts show independently in the current issues");
        view.Plan.Users[0].AllowEmptyPassword = true;
        Check(view.HasXmlImportErrors && !view.XmlImportErrors.Contains("FixtureFirst") && view.XmlImportErrors.Contains("FixtureSecond"),
            "editing one account clears only its own issue");
        RejectExport(view.Plan, "a second unsolved issue still blocks export after the first repair");
        view.Plan.Users[1].AllowEmptyPassword = true;
        Check(!view.HasXmlImportErrors && !view.ConfigurationSummary.Contains(blockedSummary) &&
            Node(XmlMerge.Read(Encoding.UTF8.GetString(generator.Generate(view.Plan))), language + "/u:InputLocale").InnerText == "zh-CN",
            "export rechecks current settings and preserves the untouched shorthand");
        view.Plan.Users[0].AllowEmptyPassword = false;
        Check(view.HasXmlImportErrors && view.XmlImportErrors.Contains("FixtureFirst"), "undoing the repair restores the issue");
        view.Plan.Users[0].AllowEmptyPassword = true;
        view.Plan.Keyboard = "00000409";
        Check(Node(XmlMerge.Read(Encoding.UTF8.GetString(generator.Generate(view.Plan))), language + "/u:InputLocale").InnerText.EndsWith(":00000409", StringComparison.Ordinal),
            "the equivalent original value allows an explicit keyboard edit");

        var saved = XmlPlanImport.Import(shorthand.OuterXml, generator);
        saved.Locale = "zh-CN";
        saved.Keyboard = "zh-CN";
        saved.ComputerName = "FIXTUREPC";
        saved.ImportedXml!.BaselineXml = "";
        saved.ImportedXml.Blockers = [UiText.Source("text.7ce37087b03b") + UiText.Source("text.c3448bc65e54") +
            UiText.Source("text.ed8e490189b7") + UiText.Source("text.d10bc8df9c4c")];
        saved.ImportedXml.Notices = [UiText.Source("import.credentials.empty")];
        saved.Users[0].AllowEmptyPassword = saved.Users[1].AllowEmptyPassword = true;
        var restored = PlanStore.Deserialize(PlanStore.Serialize(saved, true));
        Check(restored.ImportedXml is { Blockers.Length: 0, BaselineXml.Length: > 0 } &&
            restored.Locale == "zh-Hans-CN" && restored.Keyboard == pinyin && restored.ComputerName == "FIXTUREPC" &&
            !generator.ReviewImportedXml(restored).Notices.Contains(UiText.Source("import.credentials.empty")),
            "recovering an old saved plan retains user edits and removes the old password notice");

        foreach (var (tag, keyboard) in new[] { ("en-US", "00000409"), ("en-GB", "00000809") })
        {
            const string inputPath = language + "/u:InputLocale";
            settings.ImageLanguage = settings.Locale = tag;
            settings.Keyboard = keyboard;
            settings.GeoId = tag == "en-US" ? "244" : "242";
            var english = XmlMerge.Read(Encoding.UTF8.GetString(generator.Generate(settings)));
            foreach (XmlNode comment in english.SelectNodes("//comment()")!.Cast<XmlNode>().ToArray())
                comment.ParentNode!.RemoveChild(comment);
            Node(english, inputPath).InnerText = tag;
            var imported = XmlPlanImport.Import(english.OuterXml, generator);
            Check(imported.Keyboard == keyboard && imported.ImportedXml is { Blockers.Length: 0, BaselineXml.Length: > 0 },
                tag + " resolves to its default Windows keyboard");
            foreach (var account in imported.Users) account.AllowEmptyPassword = true;
            Check(Node(XmlMerge.Read(Encoding.UTF8.GetString(generator.Generate(imported))), inputPath).InnerText == tag,
                tag + " is preserved on export when its input profile is unchanged");
            imported.Keyboard = "00000407";
            Check(Node(XmlMerge.Read(Encoding.UTF8.GetString(generator.Generate(imported))), inputPath).InnerText.EndsWith(":00000407", StringComparison.Ordinal),
                tag + " allows an explicit keyboard edit");
        }
        return count;
    }
}
