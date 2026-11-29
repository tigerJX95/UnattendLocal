using System.Text;
using System.Xml;
using UnattendLocal.Core;
using UnattendLocal.Localization;

static class CommandOrderTests
{
    public static int Run(GeneratorService generator)
    {
        int count = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new Exception("Command order: " + message);
            count++;
        }
        void Rejected(Action validate, string field, string key)
        {
            string message = UiText.Format(key, "windowsPE/Microsoft-Windows-Setup/RunSynchronous", "1");
            bool rejected = false;
            try { validate(); }
            catch (ConfigurationValidationException error)
            {
                rejected = error.Field == field && error.Message == message;
            }
            Check(rejected, "expected " + key);
        }

        var plan = InstallPlan.New();
        plan.Users[0].Password = "FixturePassword!";
        var doc = XmlMerge.Read(Encoding.UTF8.GetString(generator.Generate(plan)));
        var component = (XmlElement)doc.SelectSingleNode(
            "//*[local-name()='settings'][@pass='windowsPE']/*[local-name()='component'][@name='Microsoft-Windows-Setup']")!;
        var list = doc.CreateElement("RunSynchronous", XmlMerge.Namespace);
        component.AppendChild(list);
        Add(list, "1");
        Add(list, "500");
        var imported = XmlPlanImport.Import(doc.OuterXml, generator);
        imported.ConfirmImportedXmlRisk = true;
        var roundtrip = XmlMerge.Read(Encoding.UTF8.GetString(generator.Generate(imported)));
        var orders = roundtrip.SelectNodes("//*[local-name()='settings'][@pass='windowsPE']//*[local-name()='Order']")!;
        Check(orders.Cast<XmlElement>().Select(x => x.InnerText).SequenceEqual(new[] { "1", "500" }),
            "valid boundary orders and an intentional gap survive import and export");

        foreach (string? invalid in new[] { null, "", "-1", "0", "501", "1e2", "99999999999" })
        {
            var command = Add(list, invalid);
            Rejected(() => UnattendedCommandOrder.Validate(doc, plan), nameof(plan.XmlComponents), "v158.commandOrder.range");
            list.RemoveChild(command);
        }
        var duplicate = Add(list, "001");
        Rejected(() => UnattendedCommandOrder.Validate(doc, plan), nameof(plan.XmlComponents), "v158.commandOrder.duplicate");
        list.RemoveChild(duplicate);
        Add(list, "501");
        imported = XmlPlanImport.Import(doc.OuterXml, generator);
        imported.ConfirmImportedXmlRisk = true;
        Rejected(() => generator.Generate(imported), nameof(plan.ImportedXml), "v158.commandOrder.range");

        var phaseDoc = XmlMerge.Read("""
            <unattend xmlns="urn:schemas-microsoft-com:unattend">
              <settings pass="specialize"><component name="Microsoft-Windows-Deployment">
                <RunSynchronous><RunSynchronousCommand><Order>1</Order></RunSynchronousCommand></RunSynchronous>
              </component></settings>
              <settings pass="auditUser"><component name="Microsoft-Windows-Deployment">
                <RunSynchronous><RunSynchronousCommand><Order>1</Order></RunSynchronousCommand></RunSynchronous>
              </component></settings>
              <settings pass="specialize"><component name="Example-Other">
                <RunSynchronous><RunSynchronousCommand><Order>600</Order></RunSynchronousCommand></RunSynchronous>
              </component></settings>
            </unattend>
            """);
        UnattendedCommandOrder.Validate(phaseDoc, plan);
        Check(true, "scope is local to each supported component and phase");
        foreach (string phase in new[] { "specialize", "auditUser" })
        {
            var order = phaseDoc.SelectSingleNode($"""
                //*[local-name()='settings'][@pass='{phase}']/*[local-name()='component'][@name='Microsoft-Windows-Deployment']//*[local-name()='Order']
                """)!;
            order.InnerText = "501";
            bool rejected = false;
            try { UnattendedCommandOrder.Validate(phaseDoc, plan); }
            catch (ConfigurationValidationException error) { rejected = error.Message.Contains(phase + "/Microsoft-Windows-Deployment", StringComparison.Ordinal); }
            Check(rejected, "out of range in " + phase);
            order.InnerText = "1";
        }
        return count;
    }

    private static XmlElement Add(XmlElement list, string? order)
    {
        XmlDocument doc = list.OwnerDocument;
        var command = doc.CreateElement("RunSynchronousCommand", XmlMerge.Namespace);
        command.SetAttribute("action", "http://schemas.microsoft.com/WMIConfig/2002/State", "add");
        if (order != null)
        {
            var node = doc.CreateElement("Order", XmlMerge.Namespace);
            node.InnerText = order;
            command.AppendChild(node);
        }
        var path = doc.CreateElement("Path", XmlMerge.Namespace);
        path.InnerText = "cmd.exe /c exit /b 0";
        command.AppendChild(path);
        list.AppendChild(command);
        return command;
    }
}
