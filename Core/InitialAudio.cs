using System.Globalization;
using System.Text.RegularExpressions;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public partial class InstallPlan
{
    private bool setInitialVolume;
    private int initialVolume = 30;
    private bool muteAtFirstLogon;
    public bool SetInitialVolume { get => setInitialVolume; set => Set(ref setInitialVolume, value); }
    public int InitialVolume { get => initialVolume; set => Set(ref initialVolume, value); }
    public bool MuteAtFirstLogon { get => muteAtFirstLogon; set => Set(ref muteAtFirstLogon, value); }
}

public static class InitialAudio
{
    private const int KeepVolume = -1;

    public static string? BuildScript(InstallPlan p)
    {
        if (!p.SetInitialVolume && !p.MuteAtFirstLogon) return null;
        if (p.SetInitialVolume && p.InitialVolume is < 0 or > 100)
            throw new ConfigurationValidationException(nameof(InstallPlan.InitialVolume), UiText.Source("audio.volumeRange"));
        return Script(p.SetInitialVolume ? p.InitialVolume : KeepVolume, p.MuteAtFirstLogon);
    }

    public static bool TryImport(InstallPlan p, string script)
    {
        // Read only our literal invocation, then verify the entire body before changing the plan.
        var call = Regex.Match(script, @"\[UnattendLocal\.InitialAudio\]::Apply\((-1|[0-9]{1,3}), \$(true|false)\)",
            RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        if (!call.Success) return false;
        int volume = int.Parse(call.Groups[1].Value, CultureInfo.InvariantCulture);
        bool mute = call.Groups[2].Value == "true";
        if (volume > 100 || volume == KeepVolume && !mute ||
            script.Replace("\r\n", "\n") != Script(volume, mute)) return false;
        p.SetInitialVolume = volume != KeepVolume;
        if (p.SetInitialVolume) p.InitialVolume = volume;
        p.MuteAtFirstLogon = mute;
        return true;
    }

    // Keep the embedded C# compatible with Windows PowerShell 5.1. COM declarations
    // follow mmdeviceapi.h and endpointvolume.h in vtable order up to the last call.
    // A regular single-quoted string tolerates indentation inside FirstLogon.ps1.
    private static string Script(int volume, bool mute) => $$"""
        try {
            Add-Type -ErrorAction Stop -TypeDefinition '
        using System;
        using System.Runtime.InteropServices;

        namespace UnattendLocal
        {
            [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
            class MMDeviceEnumerator { }

            [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IMMDeviceEnumerator
            {
                void EnumAudioEndpoints(int flow, uint state, out IntPtr devices);
                void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
            }

            [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IMMDevice
            {
                void Activate(ref Guid iid, uint context, IntPtr parameters, out IAudioEndpointVolume endpoint);
            }

            [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IAudioEndpointVolume
            {
                void RegisterControlChangeNotify(IntPtr callback);
                void UnregisterControlChangeNotify(IntPtr callback);
                void GetChannelCount(out uint count);
                void SetMasterVolumeLevel(float level, IntPtr context);
                void SetMasterVolumeLevelScalar(float scalar, IntPtr context);
                void GetMasterVolumeLevel(out float level);
                void GetMasterVolumeLevelScalar(out float scalar);
                void SetChannelVolumeLevel(uint channel, float level, IntPtr context);
                void SetChannelVolumeLevelScalar(uint channel, float scalar, IntPtr context);
                void GetChannelVolumeLevel(uint channel, out float level);
                void GetChannelVolumeLevelScalar(uint channel, out float scalar);
                void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr context);
            }

            public static class InitialAudio
            {
                public static void Apply(int percent, bool mute)
                {
                    const int eRender = 0, eMultimedia = 1;
                    const uint CLSCTX_ALL = 23;
                    IMMDeviceEnumerator devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                    IMMDevice device = null;
                    IAudioEndpointVolume endpoint = null;
                    try
                    {
                        devices.GetDefaultAudioEndpoint(eRender, eMultimedia, out device);
                        Guid iid = typeof(IAudioEndpointVolume).GUID;
                        device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out endpoint);
                        if (mute) endpoint.SetMute(true, IntPtr.Zero);
                        if (percent >= 0 && percent <= 100)
                            endpoint.SetMasterVolumeLevelScalar(percent / 100f, IntPtr.Zero);
                    }
                    finally
                    {
                        if (endpoint != null) Marshal.ReleaseComObject(endpoint);
                        if (device != null) Marshal.ReleaseComObject(device);
                        Marshal.ReleaseComObject(devices);
                    }
                }
            }
        }
        '
            for ($attempt = 1; $attempt -le 3; $attempt++) {
                try {
                    [UnattendLocal.InitialAudio]::Apply({{volume.ToString(CultureInfo.InvariantCulture)}}, {{(mute ? "$true" : "$false")}});
                    break;
                } catch {
                    if ($attempt -lt 3) { Start-Sleep -Milliseconds 250 }
                    else { Write-Verbose 'Initial audio skipped: no available playback endpoint.' }
                }
            }
        } catch {
            Write-Verbose 'Initial audio skipped: Core Audio helper unavailable.'
        }
        """.Replace("\r\n", "\n");
}
