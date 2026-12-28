using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using UnattendLocal.Core;
using UnattendLocal.Desktop;
using UnattendLocal.Localization;

// Run once per host culture in a separate process without any external language files.
internal static class IndonesianLanguageTests
{
    public static void Run(string host)
    {
        int total=0, errors=0;
        void Check(bool ok,string label) {
            total++;
            if(!ok) { errors++; if(errors<=40) Console.WriteLine("FAIL: "+label); }
        }
        var pack = UiText.IndonesianResources;
        var culture=new CultureInfo(host,false);
        CultureInfo.CurrentCulture=CultureInfo.DefaultThreadCurrentCulture=culture;
        CultureInfo.CurrentUICulture=CultureInfo.DefaultThreadCurrentUICulture=culture;
        Check(UiText.IsSupported("id-ID"),"Indonesian must be available without external files");
        Check(host!="id-ID"||1234.5m.ToString("N1")=="1.234,5","Indonesian grouping and decimal separator");
        var generator=new GeneratorService();
        var vm=new MainViewModel();
        const string secret="LocalDummy-123!";
        vm.Plan.Users[0].Password=secret;
        byte[] baseline=generator.Generate(vm.Plan);
        vm.ShowXmlPreview(baseline);
        Check(UiText.BuiltInCodes.All(UiText.IsSupported),"built-in manifest identity");
        UiText.SetLanguage("id-ID");
        Check(UiText.Language=="id-ID"&&CultureInfo.CurrentUICulture.Name=="id-ID","selection");
        Check(CultureInfo.CurrentCulture.Name==host,"host number format retained");
        var temp=Directory.CreateTempSubdirectory("ul-id-");
        try {
            string prefs=Path.Combine(temp.FullName,"prefs.json");
            Check(UiPreferences.SaveLanguage("id-ID",prefs)&&UiPreferences.LoadLanguage(prefs)=="id-ID","language preference");
        } finally { temp.Delete(true); }
        Check(pack.Count == UiText.SourceResources.Count && pack.Keys.ToHashSet().SetEquals(UiText.SourceResources.Keys),
            "The built-in Indonesian catalog must be complete");
        Check(pack.GetValueOrDefault("navigation.title")=="Navigasi"&&pack.GetValueOrDefault("text.692873ddd8f4")=="Pengaturan dasar","Indonesian navigation");
        Check(pack.GetValueOrDefault("text.89c3759ef74f")=="Tombol Sticky","Indonesian accessibility terms");
        // Only long unbroken prose receives automatic paragraph breaks. Preserve authored whitespace.
        static bool Presented(string rendered,string raw) => rendered==raw ||
            (raw.Length>200&&!raw.Contains('\n')&&System.Text.RegularExpressions.Regex.Replace(
                rendered,@"(?<=[.!?])\n\n(?=[A-Z])"," ")==raw);
        foreach(var (key,label) in pack) Check(Presented(UiText.Get(key),label),"display "+key);
        // Exercise composition and bindings as well as dictionary lookup. Test only
        // application-authored strings. User names and other raw input can use any script.
        void Localized(string source, string context)
        {
            string display = UiText.Translate(source);
            Check(!string.IsNullOrWhiteSpace(display) &&
                !Regex.IsMatch(display, @"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7a3]"),
                context + " " + display);
        }
        for (int page = 0; page < HelpCatalog.PageCount; page++)
        foreach (var topic in HelpCatalog.ForPage(page))
        foreach (var section in topic.Sections)
            Localized(section.Text, "help " + topic.Id);
        foreach (var topic in vm.HelpTips.Values)
        foreach (var section in topic.Sections)
            Localized(section.Text, "tooltip " + topic.Id);
        foreach (var item in AppRemovalSettings.Items)
            Localized(HelpText.RemovalDescription(item.Description), "removal " + item.Id);
        foreach (var result in SettingsSearchCatalog.All)
        {
            Localized(result.Title, "search title " + result.Target);
            Localized(result.Page, "search page " + result.Target);
            if (!string.IsNullOrWhiteSpace(result.Description))
                Localized(result.Description, "search description " + result.Target);
        }
        var summary = SummaryPresentation.FromText(Recommendations.Summary(InstallPlan.New()));
        foreach (var section in summary.Sections)
        foreach (var row in section.Rows)
        {
            Localized(row.Label, "summary label " + row.SourceLabel);
            Localized(row.Value, "summary value " + row.SourceLabel);
        }
        foreach (var key in new[] { "summary.wifiLabel", "summary.edgeUninstallLabel" })
        {
            var label = summary.Sections.SelectMany(s => s.Rows).Single(r => r.Label == UiText.Source(key)).Label;
            foreach (var language in UiText.Languages)
            {
                UiText.SetLanguage(language.Code);
                Check(UiText.Translate(label) == UiText.Get(key), "summary label " + language.Code + " " + key);
            }
        }
        UiText.SetLanguage("id-ID");
        foreach (var review in summary.Reviews)
        {
            Localized(review.Title, "review title");
            Localized(review.Value, "review value");
        }
        foreach (var notice in summary.Notices) Localized(notice, "summary notice");
        // The translated label and value are projected separately from each PE log variant.
        foreach (var key in new[] { "text.b85c2d1c6bca", "text.2827208a2731" })
        {
            var row = SummaryPresentation.FromText(UiText.Source(key)).Sections.Single().Rows.Single();
            Check(UiText.Translate(row.Value) == pack[key].Split(':', 2)[1].Trim(), "PE log value " + key);
            Check(!UiText.IsValidEntry(key, pack[key].Replace(":", "")), "PE log separator " + key);
        }
        var logging = InstallPlan.New();
        logging.UsePeLogPath = true;
        logging.PeLogPath = @"D:\Bali\Log 01";
        var logRow = SummaryPresentation.FromText(PeLogSettings.Summary(logging)).Sections.Single().Rows.Single();
        string logDisplay = UiText.Translate(logRow.Value);
        Check(logDisplay.Contains(logging.PeLogPath) && logDisplay.Contains(pack["text.f8c14e582fc2"].Trim()),
            "custom PE log path and localized suffix");
        foreach (var property in typeof(InstallPlan).GetProperties())
        {
            var location = ConfigurationErrorLocation.FromField(property.Name);
            if (location is not null) Localized(location.Path, "error path " + property.Name);
        }
        var named = InstallPlan.New();
        named.UseRegisteredOwner = named.UseRegisteredOrganization = true;
        named.RegisteredOwner = "取消";
        named.RegisteredOrganization = "默认";
        string owner = UiText.Translate(RegisteredInformationSettings.Summary(named));
        Check(owner.Contains("取消") && owner.Contains("默认"), "user-entered strings preserved");
        string[] expectedCodes=["zh-CN","zh-Hant","en-US","ja-JP","ko-KR","id-ID"];
        var menu=UiText.Languages.Where(t=>expectedCodes.Contains(t.Code)).Select(t=>t.MenuLabel()).ToArray();
        Console.WriteLine(string.Join(" / ",menu));
        Check(menu.SequenceEqual(new[]{"Tionghoa Sederhana","Tionghoa Tradisional","Inggris","Jepang","Korea","Bahasa Indonesia"}),"menu");
        Console.WriteLine($"Format {host}, UI {UiText.Language}, {pack.Count} built-in keys.");
        var keyed=pack.GroupBy(p=>UiText.Source(p.Key)).ToDictionary(g=>g.Key,g=>g.Select(p=>p.Value).ToArray());
        var groups=new[]{generator.Languages,generator.Locales,generator.Regions,generator.Keyboards,generator.TimeZones};
        foreach(var group in groups) {
            var display=new HashSet<string>();
            foreach(var item in group) {
                var label=UiText.Translate(item.Label);
                Check(keyed.TryGetValue(item.Label,out var words)&&words.Contains(label),"label "+item.Id+" "+label);
                Check(display.Add(label),"duplicate choice "+item.Id);
            }
        }
        Check(groups.Sum(g=>g.Count)==1378,"choice count");
        Console.WriteLine($"Pack {pack.Count}, choices {string.Join("/",groups.Select(g=>g.Count))}.");
        foreach(var e in new (Exception error,string key)[]{(new XmlException("sensitive"),"diagnostic.xml.syntax"),(new JsonException("sensitive"),"diagnostic.json.syntax")})
            Check(UiText.Translate(UiText.DescribeError(e.error))==pack[e.key],"diagnostic "+e.key);
        var msg=UiText.Translate(UiText.DescribeError(new XmlException("sensitive",null,17,32)));
        Check(msg.Contains("17")&&msg.Contains("32")&&!msg.Contains("sensitive"),"diagnostic detail");
        foreach(var key in new[]{"storage.master","v159.firstLogonAnimation"})
            Check(SettingsSearchCatalog.Search(pack[key],pageIndex:6).Any(item=>item.Title==UiText.Source(key)),"search "+key);
        foreach(var (term,page,anchor) in new[]{("Tombol Sticky",1,"SettingAnchor032"),("kunci produk",2,"SettingAnchor044"),("nama komputer",1,"SettingAnchor007")})
        {
            Check(SettingsSearchCatalog.Search(term,pageIndex:page).Any(row=>row.Target==anchor),"Indonesian search "+term);
            Check(SettingsSearchCatalog.Search(term).Any(row=>row.Target==anchor),"all-page search "+term);
            Check(!SettingsSearchCatalog.Search(term,pageIndex:8).Any(row=>row.Target==anchor),"category isolation "+term);
        }
        const string malformed="{\n\"nama\":\"Bali é\", }";
        try { using var document=JsonDocument.Parse(malformed,new JsonDocumentOptions{AllowTrailingCommas=false}); Check(false,"invalid JSON accepted"); }
        catch(JsonException ex) {
            int expectedByte=Encoding.UTF8.GetByteCount(malformed.Split('\n')[1].TrimEnd('}'))+1;
            var display=UiText.Translate(UiText.DescribeError(ex));
            Check(display==string.Format(pack["diagnostic.json.position"],2,expectedByte)&&display.Contains("byte"),"UTF-8 byte column "+display);
        }
        vm.RefreshPreviewLanguage();
        var preview=vm.Preview;
        Check(preview.Contains(pack["text.991932c052b6"].Trim())&&preview.Contains(pack["text.a87e466de86e"])&&!preview.Contains(secret),"redacted preview");
        foreach(var target in UiText.Languages) {
            UiText.SetLanguage(target.Code);
            vm.RefreshPreviewLanguage();
            var restored=XmlPlanImport.Import(preview[preview.IndexOf("<unattend",StringComparison.Ordinal)..],generator);
            Check(restored.ImportedXml!.Blockers.Contains(UiText.Source("import.credentials.local")),"password marker "+target.Code);
            Check(baseline.SequenceEqual(generator.Generate(vm.Plan)),"unchanged XML "+target.Code);
        }
        foreach(string comp in new[]{"Microsoft-Windows-PnpCustomizationsWinPE","Microsoft-Windows-PnpCustomizationsNonWinPE"}) {
            string xml=$"""
                <unattend xmlns="urn:schemas-microsoft-com:unattend"><settings pass="offlineServicing">
                 <component name="{comp}" processorArchitecture="amd64"><DriverPaths>
                  <PathAndCredentials><Credentials><Password>example-only</Password></Credentials></PathAndCredentials>
                 </DriverPaths></component></settings></unattend>
                """;
            UiText.SetLanguage("id-ID");
            string sanitized=GeneratorService.Preview(Encoding.UTF8.GetBytes(xml),null,UiText.Get);
            Check(!sanitized.Contains("example-only")&&sanitized.Contains(pack["text.ce9d3225eb28"]),"driver preview "+comp);
            foreach(var target in UiText.Languages) {
                UiText.SetLanguage(target.Code);
                var restored=XmlPlanImport.Import(sanitized[sanitized.IndexOf("<unattend",StringComparison.Ordinal)..],generator);
                Check(restored.ImportedXml!.Blockers.Contains(UiText.Source("import.credentials.driver")),"driver marker "+target.Code);
            }
        }
        string[] localizedNames=["印度尼西亚语","印尼語","Indonesian","インドネシア語","인도네시아어","Bahasa Indonesia"];
        bool sixthKey=UiText.SourceResources.ContainsKey("language.menu.id-ID");
        Check(sixthKey==pack.ContainsKey("language.menu.id-ID"),"pack matches catalog");
        for(int i=0;i<expectedCodes.Length;i++) {
            UiText.SetLanguage(expectedCodes[i]);
            string name=UiText.Languages.Single(l=>l.Code=="id-ID").MenuLabel();
            Check(name==localizedNames[i],"menu display "+expectedCodes[i]);
            Check(new UiText.UiLanguage("fr-FR","Français").MenuLabel()=="Français","third-party pack "+expectedCodes[i]);
        }
        Check(sixthKey,"Indonesian menu key");
        Console.WriteLine("Indonesian menu labels checked in all six languages.");
        // Indonesian regional settings on a supported en-US image, independent of the desktop UI.
        var regional=InstallPlan.New();
        regional.Users[0].Password=secret;
        regional.ImageLanguage="en-US"; regional.InteractiveLanguage=false;
        regional.Locale="id-ID"; regional.GeoId="111"; regional.Keyboard="00000409";
        regional.TimeZoneMode=UiText.Source("text.980f34c4425d");
        regional.TimeZone="SE Asia Standard Time";
        UiText.SetLanguage("en-US");
        var regionalBytes=generator.GenerateStandalone(regional);
        UiText.SetLanguage("id-ID");
        Check(regionalBytes.SequenceEqual(generator.GenerateStandalone(regional)),"regional XML stable");
        var native=Encoding.UTF8.GetString(regionalBytes);
        foreach(var expected in new[]{"<UILanguage>en-US</UILanguage>","<UserLocale>id-ID</UserLocale>","0421:00000409","SE Asia Standard Time"})
            Check(native.Contains(expected,StringComparison.OrdinalIgnoreCase),"Indonesian install "+expected);
        var imported=XmlPlanImport.Import(native,generator);
        Check(imported.Locale=="id-ID"&&imported.ImageLanguage=="en-US"&&imported.Keyboard=="00000409"&&imported.TimeZone==regional.TimeZone,"regional import");
        var restoredRegion=XmlPlanImport.Import(Encoding.UTF8.GetString(generator.Generate(regional)),generator);
        Check(restoredRegion.GeoId=="111"&&restoredRegion.Locale=="id-ID","Indonesian region / snapshot");
        int cases=0;
        foreach(var row in vm.Editions) {
            UiText.SetLanguage("id-ID");
            vm.SelectedEdition=row;
            Check(vm.Plan.EditionId==row.Id&&vm.SelectedEditionKey==generator.GenericInstallationKey(row.Id),"SKU display "+row.Id);
            foreach(var mode in new[]{"default","index","name"}) {
                vm.Plan.ImageSelection=UiText.Source(mode switch{"index"=>"text.9cbbdbe44e5d","name"=>"text.5965e61aee4c",_=>"text.cc65b6582544"});
                vm.Plan.ImageIndex=mode=="index"?2:null;
                vm.Plan.ImageName=mode=="name"?"Lab "+row.Id:"";
                UiText.SetLanguage("id-ID");
                foreach(var generated in new []{generator.Generate(vm.Plan),generator.GenerateStandalone(vm.Plan)}) {
                    UiText.SetLanguage("zh-CN");
                    var xml=Encoding.UTF8.GetString(generated);
                    var restored=XmlPlanImport.Import(xml,generator);
                    Check(restored.EditionId==row.Id&&xml.Contains(generator.GenericInstallationKey(row.Id)), "product key "+row.Id+" "+mode);
                    Check(restored.ImageSelection==vm.Plan.ImageSelection && (mode!="index"||restored.ImageIndex==2) &&
                        (mode!="name"||restored.ImageName==vm.Plan.ImageName),"image selector "+row.Id+" "+mode);
                    cases++;
                }
            }
        }
        Console.WriteLine($"SKU round trips: {cases}. Checks: {total}, failures: {errors}.");
        if (errors>0) throw new InvalidOperationException($"{errors} Indonesian language checks failed.");
        Console.WriteLine($"Indonesian regression passed on {host}.");
    }
}
