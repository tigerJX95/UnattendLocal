using System.Text;
using System.Xml;
using UnattendLocal.Core;

static class InitialAudioTests
{
    public static int Run(GeneratorService g)
    {
        int count = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
            Console.WriteLine("PASS V1.63 " + message);
            count++;
        }
        InstallPlan Plan()
        {
            var p = InstallPlan.New();
            p.Users[0].Password = "SyntheticAudio1!";
            return p;
        }
        XmlDocument Generate(InstallPlan p) => XmlMerge.Read(Encoding.UTF8.GetString(g.Generate(p)));
        XmlElement[] Files(XmlDocument d) => d.SelectNodes("//*[local-name()='File']")!.Cast<XmlElement>().ToArray();
        const string invocation = "[UnattendLocal.InitialAudio]::Apply(";

        var old = PlanStore.Deserialize("{\"SchemaVersion\":1}");
        Check(old.InitialVolume == 30 && !old.SetInitialVolume && !old.MuteAtFirstLogon &&
              InitialAudio.BuildScript(old) == null, "older plans leave playback settings untouched");
        var fresh = Plan();
        fresh.TurnOffSystemSounds = true;
        Check(fresh.InitialVolume == 30 && InitialAudio.BuildScript(fresh) == null &&
              !Generate(fresh).OuterXml.Contains(invocation), "system event sounds do not enable playback changes");

        foreach (var volume in new[] { int.MinValue, -1, 101, int.MaxValue })
        {
            var invalid = new InstallPlan { SetInitialVolume = true, InitialVolume = volume };
            try
            {
                InitialAudio.BuildScript(invalid);
                throw new Exception("Invalid initial volume was accepted.");
            }
            catch (ConfigurationValidationException error)
            {
                Check(error.Field == nameof(InstallPlan.InitialVolume), "out-of-range volume identifies its editor " + volume);
            }
        }

        var candidate = new InstallPlan { SetInitialVolume = true, InitialVolume = 42 };
        var script = InitialAudio.BuildScript(candidate)!;
        Check(script.Contains("GetDefaultAudioEndpoint(eRender, eMultimedia") &&
              script.Contains("SetMasterVolumeLevelScalar(percent / 100f") &&
              script.Contains("if (mute) endpoint.SetMute(true") && !script.Contains("SetMute(false") &&
              script.Contains("$attempt -le 3") && script.Contains("Start-Sleep -Milliseconds 250"),
              "default render endpoint, independent mute and bounded retry");
        var untouched = new InstallPlan { InitialVolume = 77, MuteAtFirstLogon = true };
        foreach (string edited in new[] {
            script + "\nWrite-Output 'extra'", script.Replace("100f", "50f"),
            script.Replace("42, $false", "-1, $false"), script.Replace("42, $false", "101, $true"),
            script.Replace("42, $false", "042, $false"), script.Replace("42, $false", "$volume, $true"),
            script.Replace("    Add-Type", " Add-Type") })
            Check(!InitialAudio.TryImport(untouched, edited) && untouched.InitialVolume == 77 &&
                  !untouched.SetInitialVolume && untouched.MuteAtFirstLogon,
                  "unrecognized script leaves audio selections intact");

        foreach (var (setVolume, level, mute) in new[] {
            (true, 0, false), (true, 30, false), (true, 100, true), (false, 67, true) })
        {
            var p = Plan();
            p.AutoLogon = false;
            p.KeepSensitiveFiles = true;
            p.SetInitialVolume = setVolume;
            p.InitialVolume = level;
            p.MuteAtFirstLogon = mute;
            var expected = InitialAudio.BuildScript(p)!;
            string label = $"volume={setVolume}/{level}, mute={mute}";
            bool Same(InstallPlan q) => q.SetInitialVolume == setVolume && q.MuteAtFirstLogon == mute &&
                                        (!setVolume || q.InitialVolume == level);
            Check(expected.Contains(invocation + (setVolume ? level.ToString() : "-1") +
                  (mute ? ", $true)" : ", $false)")), "playback command arguments " + label);
            var copy = new InstallPlan();
            Check(InitialAudio.TryImport(copy, expected.Replace("\n", "\r\n")) && Same(copy) &&
                  InitialAudio.BuildScript(copy) == expected, "CRLF import and canonical regeneration " + label);
            var saved = PlanStore.Deserialize(PlanStore.Serialize(p, false));
            Check(Same(saved) && saved.InitialVolume == level, "redacted plan keeps playback selections " + label);

            var doc = Generate(p);
            var files = Files(doc);
            var audio = files.Single(f => f.InnerText.Contains(invocation));
            string path = audio.GetAttribute("path");
            var calls = files.Where(f => f.InnerText.Contains(path, StringComparison.OrdinalIgnoreCase)).ToArray();
            Check(path.Length != 0 && calls.Length == 1 &&
                  calls[0].GetAttribute("path").EndsWith(@"\FirstLogon.ps1", StringComparison.OrdinalIgnoreCase) &&
                  doc.SelectSingleNode("//*[local-name()='AutoLogon']") == null,
                  "audio runs only at first sign-in and does not force automatic sign-in " + label);
            foreach (var comment in doc.SelectNodes("//comment()")!.Cast<XmlComment>().ToArray())
                comment.ParentNode!.RemoveChild(comment);
            var imported = XmlPlanImport.Import(doc.OuterXml, g);
            Check(Same(imported) && InitialAudio.BuildScript(imported) == expected,
                  "audio restored from generated XML without snapshot " + label);
        }
        return count;
    }
}
