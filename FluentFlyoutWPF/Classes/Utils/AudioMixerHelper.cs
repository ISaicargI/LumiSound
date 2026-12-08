using FluentFlyoutWPF.Classes;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Media;

namespace FluentFlyout.Classes.Utils;

/// <summary>
/// Provides EarTrumpet-style playback device enumeration, default endpoint switching,
/// and per-application volume/mute control across all active audio render devices.
/// </summary>
public static class AudioMixerHelper
{
    public sealed class MixerDeviceSnapshot
    {
        public required string DeviceId { get; init; }
        public required string FriendlyName { get; init; }
        public required string ShortName { get; init; }
        public bool IsDefault { get; init; }
        public float MasterVolume { get; init; }
        public bool IsMuted { get; init; }
        public AudioEndpointType EndpointType { get; init; }
        public List<MixerAppSnapshot> Apps { get; init; } = [];
    }

    public sealed class MixerAppSnapshot
    {
        public required string Key { get; init; }
        public required string DeviceId { get; init; }
        public int ProcessId { get; init; }
        public string ProcessName { get; init; } = string.Empty;
        public required string DisplayName { get; init; }
        public bool IsSystemSounds { get; init; }
        public float Volume { get; init; }
        public bool IsMuted { get; init; }
        public bool IsActive { get; init; }
        public ImageSource? Icon { get; init; }
    }

    public sealed class MixerCaptureSnapshot
    {
        public required string DeviceId { get; init; }
        public required string FriendlyName { get; init; }
        public required string ShortName { get; init; }
        public bool IsDefault { get; init; }
        public float Volume { get; init; }
        public bool IsMuted { get; init; }
    }

    private enum ERole
    {
        eConsole = 0,
        eMultimedia = 1,
        eCommunications = 2
    }

    [ComImport]
    [Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    private class PolicyConfigClient
    {
    }

    [ComImport]
    [Guid("f8679f50-850a-41cf-9c72-430f290290c8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat(string pszDeviceName, IntPtr ppFormat);
        [PreserveSig] int GetDeviceFormat(string pszDeviceName, bool bDefault, IntPtr ppFormat);
        [PreserveSig] int ResetDeviceFormat(string pszDeviceName);
        [PreserveSig] int SetDeviceFormat(string pszDeviceName, IntPtr pEndpointFormat, IntPtr mixFormat);
        [PreserveSig] int GetProcessingPeriod(string pszDeviceName, bool bDefault, IntPtr pmftDefaultPeriod, IntPtr pmftMinimumPeriod);
        [PreserveSig] int SetProcessingPeriod(string pszDeviceName, IntPtr pmftPeriod);
        [PreserveSig] int GetShareMode(string pszDeviceName, IntPtr pMode);
        [PreserveSig] int SetShareMode(string pszDeviceName, IntPtr mode);
        [PreserveSig] int GetPropertyValue(string pszDeviceName, bool bFxStore, IntPtr key, IntPtr pv);
        [PreserveSig] int SetPropertyValue(string pszDeviceName, bool bFxStore, IntPtr key, IntPtr pv);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string wszDeviceId, ERole role);
        [PreserveSig] int SetEndpointVisibility(string pszDeviceName, bool bVisible);
    }

    [DllImport("combase.dll", PreserveSig = true)]
    private static extern int RoGetActivationFactory(IntPtr activatableClassId, ref Guid iid, out IntPtr factory);

    [DllImport("combase.dll", PreserveSig = true)]
    private static extern int WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string sourceString, int length, out IntPtr hstring);

    [DllImport("combase.dll", PreserveSig = true)]
    private static extern int WindowsDeleteString(IntPtr hstring);

    [DllImport("combase.dll", PreserveSig = true)]
    private static extern IntPtr WindowsGetStringRawBuffer(IntPtr hstring, out uint length);

    private static readonly Guid IID_IAudioPolicyConfig21H2 = new("ab3d4648-e242-459f-b02f-541c70306324");
    private const string AudioPolicyConfigClassId = "Windows.Media.Internal.AudioPolicyConfig";
    private const string RenderEndpointSwdGuid = "{e6327cad-dcec-4949-ae8a-991e976a79d2}";

    private static string BuildRenderDeviceSwdId(string deviceId) =>
        $@"\\?\SWD#MMDEVAPI#{deviceId}#{RenderEndpointSwdGuid}";

    private static string? ExtractDeviceIdFromSwdPath(string? swdPath)
    {
        if (string.IsNullOrWhiteSpace(swdPath)) return null;
        const string marker = "MMDEVAPI#";
        int start = swdPath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (start < 0) return null;
        start += marker.Length;
        int end = swdPath.IndexOf("#{", start, StringComparison.Ordinal);
        if (end <= start) return null;
        return swdPath[start..end];
    }

    private static unsafe IntPtr GetAudioPolicyConfigFactory()
    {
        IntPtr hClass = IntPtr.Zero;
        try
        {
            if (WindowsCreateString(AudioPolicyConfigClassId, AudioPolicyConfigClassId.Length, out hClass) != 0)
                return IntPtr.Zero;

            Guid iid = IID_IAudioPolicyConfig21H2;
            int hr = RoGetActivationFactory(hClass, ref iid, out IntPtr factory);
            return hr == 0 ? factory : IntPtr.Zero;
        }
        finally
        {
            if (hClass != IntPtr.Zero)
                WindowsDeleteString(hClass);
        }
    }

    public static unsafe string? GetPersistedAudioDeviceId(int processId)
    {
        if (processId <= 0) return null;
        IntPtr factory = IntPtr.Zero;
        try
        {
            factory = GetAudioPolicyConfigFactory();
            if (factory == IntPtr.Zero) return null;

            IntPtr* vtable = *(IntPtr**)factory;
            var getFn = (delegate* unmanaged[Stdcall]<IntPtr, uint, int, int, out IntPtr, int>)vtable[26];

            foreach (int role in new[] { 1 /*eMultimedia*/, 0 /*eConsole*/ })
            {
                IntPtr hOut = IntPtr.Zero;
                try
                {
                    int hr = getFn(factory, (uint)processId, 0 /*eRender*/, role, out hOut);
                    if (hr == 0 && hOut != IntPtr.Zero)
                    {
                        IntPtr buf = WindowsGetStringRawBuffer(hOut, out uint len);
                        if (buf != IntPtr.Zero && len > 0)
                        {
                            string? raw = Marshal.PtrToStringUni(buf, (int)len);
                            string? extracted = ExtractDeviceIdFromSwdPath(raw);
                            if (!string.IsNullOrWhiteSpace(extracted))
                                return extracted;
                        }
                    }
                }
                finally
                {
                    if (hOut != IntPtr.Zero)
                        WindowsDeleteString(hOut);
                }
            }
        }
        catch { }
        finally
        {
            if (factory != IntPtr.Zero)
                Marshal.Release(factory);
        }
        return null;
    }

    public static unsafe bool SetAppAudioDevice(int processId, string? processName, string? targetDeviceId)
    {
        var pids = new HashSet<int>();
        if (processId > 0) pids.Add(processId);
        if (!string.IsNullOrWhiteSpace(processName))
        {
            try
            {
                foreach (var p in Process.GetProcessesByName(processName))
                {
                    pids.Add(p.Id);
                    p.Dispose();
                }
            }
            catch { }
        }
        if (pids.Count == 0) return false;

        IntPtr factory = IntPtr.Zero;
        IntPtr hDevId = IntPtr.Zero;
        try
        {
            factory = GetAudioPolicyConfigFactory();
            if (factory == IntPtr.Zero) return false;

            if (!string.IsNullOrWhiteSpace(targetDeviceId))
            {
                string swd = BuildRenderDeviceSwdId(targetDeviceId);
                if (WindowsCreateString(swd, swd.Length, out hDevId) != 0)
                    return false;
            }

            IntPtr* vtable = *(IntPtr**)factory;
            var setFn = (delegate* unmanaged[Stdcall]<IntPtr, uint, int, int, IntPtr, int>)vtable[25];

            bool anySuccess = false;
            foreach (int pid in pids)
            {
                int hr0 = setFn(factory, (uint)pid, 0 /*eRender*/, 0 /*eConsole*/, hDevId);
                int hr1 = setFn(factory, (uint)pid, 0 /*eRender*/, 1 /*eMultimedia*/, hDevId);
                if (hr0 == 0 || hr1 == 0)
                    anySuccess = true;
            }
            return anySuccess;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (hDevId != IntPtr.Zero)
                WindowsDeleteString(hDevId);
            if (factory != IntPtr.Zero)
                Marshal.Release(factory);
        }
    }

    public static bool SetDefaultAudioDevice(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId)) return false;
        try
        {
            var client = new PolicyConfigClient();
            try
            {
                var policy = (IPolicyConfig)client;
                int hr0 = policy.SetDefaultEndpoint(deviceId, ERole.eConsole);
                int hr1 = policy.SetDefaultEndpoint(deviceId, ERole.eMultimedia);
                policy.SetDefaultEndpoint(deviceId, ERole.eCommunications);
                return hr0 == 0 || hr1 == 0;
            }
            finally
            {
                if (Marshal.IsComObject(client))
                    Marshal.ReleaseComObject(client);
            }
        }
        catch
        {
            return false;
        }
    }

    public static List<MixerDeviceSnapshot> GetPlaybackDevicesWithApps()
    {
        var result = new List<MixerDeviceSnapshot>();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            string defaultId = string.Empty;
            try
            {
                using var defDev = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                defaultId = defDev.ID ?? string.Empty;
            }
            catch { }

            foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                try
                {
                    string devId = dev.ID ?? string.Empty;
                    string friendly = dev.FriendlyName ?? "Salida de audio";
                    bool isDef = string.Equals(devId, defaultId, StringComparison.OrdinalIgnoreCase);

                    float masterVol = 1f;
                    bool masterMuted = false;
                    try
                    {
                        masterVol = Math.Clamp(dev.AudioEndpointVolume.MasterVolumeLevelScalar, 0f, 1f);
                        masterMuted = dev.AudioEndpointVolume.Mute;
                    }
                    catch { }

                    var grouped = new Dictionary<string, (MixerAppSnapshot snap, int count)>(StringComparer.OrdinalIgnoreCase);
                    try
                    {
                        var sessions = dev.AudioSessionManager.Sessions;
                        for (int i = 0; i < sessions.Count; i++)
                        {
                            var s = sessions[i];
                            if (s.State == AudioSessionState.AudioSessionStateExpired) continue;

                            bool isSys = s.IsSystemSoundsSession || s.GetProcessID == 0;
                            int pid = (int)s.GetProcessID;
                            string procName = string.Empty;
                            string displayName;

                            if (isSys)
                            {
                                displayName = "Sonidos del sistema";
                            }
                            else
                            {
                                string? fileDesc = null;
                                string? mainWindowTitle = null;
                                try
                                {
                                    using var proc = Process.GetProcessById(pid);
                                    procName = proc.ProcessName ?? string.Empty;
                                    try { fileDesc = proc.MainModule?.FileVersionInfo.FileDescription; } catch { }
                                    mainWindowTitle = proc.MainWindowTitle;
                                }
                                catch { }

                                if (string.Equals(procName, "FluentFlyout", StringComparison.OrdinalIgnoreCase))
                                    continue;

                                displayName = ResolveSessionDisplayName(s, procName, fileDesc, mainWindowTitle);
                            }

                            string key = isSys
                                ? "__SYSTEM__"
                                : (!string.IsNullOrWhiteSpace(procName) ? procName : $"PID_{pid}");

                            bool isActive = s.State == AudioSessionState.AudioSessionStateActive;
                            float vol = 1f;
                            bool muted = false;
                            try
                            {
                                vol = Math.Clamp(s.SimpleAudioVolume.Volume, 0f, 1f);
                                muted = s.SimpleAudioVolume.Mute;
                            }
                            catch { }

                            if (grouped.TryGetValue(key, out var existing))
                            {
                                // Prefer active session state, higher volume or valid icon
                                bool keepNew = (isActive && !existing.snap.IsActive) ||
                                               (isActive == existing.snap.IsActive && vol > existing.snap.Volume);
                                var icon = existing.snap.Icon ?? (isSys ? null : MediaPlayerData.GetAndCacheProcessIcon(pid, displayName));
                                var merged = new MixerAppSnapshot
                                {
                                    Key = key,
                                    DeviceId = devId,
                                    ProcessId = keepNew ? pid : existing.snap.ProcessId,
                                    ProcessName = !string.IsNullOrWhiteSpace(procName) ? procName : existing.snap.ProcessName,
                                    DisplayName = keepNew && !string.IsNullOrWhiteSpace(displayName) ? displayName : existing.snap.DisplayName,
                                    IsSystemSounds = isSys,
                                    Volume = keepNew ? vol : existing.snap.Volume,
                                    IsMuted = keepNew ? muted : existing.snap.IsMuted,
                                    IsActive = existing.snap.IsActive || isActive,
                                    Icon = icon
                                };
                                grouped[key] = (merged, existing.count + 1);
                            }
                            else
                            {
                                var icon = isSys ? null : MediaPlayerData.GetAndCacheProcessIcon(pid, displayName);
                                grouped[key] = (new MixerAppSnapshot
                                {
                                    Key = key,
                                    DeviceId = devId,
                                    ProcessId = pid,
                                    ProcessName = procName,
                                    DisplayName = displayName,
                                    IsSystemSounds = isSys,
                                    Volume = vol,
                                    IsMuted = muted,
                                    IsActive = isActive,
                                    Icon = icon
                                }, 1);
                            }
                        }
                    }
                    catch { }

                    var apps = grouped.Values
                        .Select(x => x.snap)
                        .OrderBy(a => a.IsSystemSounds ? 1 : 0)
                        .ThenByDescending(a => a.IsActive)
                        .ThenBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    result.Add(new MixerDeviceSnapshot
                    {
                        DeviceId = devId,
                        FriendlyName = friendly,
                        ShortName = FormatShortDeviceName(friendly),
                        IsDefault = isDef,
                        MasterVolume = masterVol,
                        IsMuted = masterMuted,
                        EndpointType = AudioDeviceMonitor.GetEndpointType(dev),
                        Apps = apps
                    });
                }
                catch { }
                finally
                {
                    dev.Dispose();
                }
            }
        }
        catch { }

        DeduplicateAppsAcrossDevices(result);

        return result
            .OrderByDescending(d => d.IsDefault)
            .ThenByDescending(d => d.Apps.Any(a => a.IsActive))
            .ThenByDescending(d => d.Apps.Count > 0)
            .ThenBy(d => GetSortWeight(d.FriendlyName))
            .ThenBy(d => d.ShortName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void DeduplicateAppsAcrossDevices(List<MixerDeviceSnapshot> devices)
    {
        if (devices.Count <= 1) return;

        // Keep System Sounds only on the default device (unless actively playing elsewhere)
        foreach (var dev in devices)
        {
            if (!dev.IsDefault)
                dev.Apps.RemoveAll(a => a.IsSystemSounds && !a.IsActive);
        }

        // Group regular apps by key across all devices to remove inactive ghost sessions
        var occurrences = new Dictionary<string, List<(MixerDeviceSnapshot Dev, MixerAppSnapshot App)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var dev in devices)
        {
            foreach (var app in dev.Apps)
            {
                if (app.IsSystemSounds) continue;
                if (!occurrences.TryGetValue(app.Key, out var list))
                {
                    list = [];
                    occurrences[app.Key] = list;
                }
                list.Add((dev, app));
            }
        }

        foreach (var group in occurrences.Values)
        {
            if (group.Count <= 1) continue;

            bool anyActive = group.Any(g => g.App.IsActive);
            if (anyActive)
            {
                foreach (var (dev, app) in group)
                {
                    if (!app.IsActive)
                        dev.Apps.Remove(app);
                }
                continue;
            }

            // All occurrences are inactive: prefer persisted Windows per-app routing, then default device, then first
            string? persistedDevId = null;
            foreach (var (_, app) in group)
            {
                persistedDevId = GetPersistedAudioDeviceId(app.ProcessId);
                if (!string.IsNullOrWhiteSpace(persistedDevId))
                    break;
            }

            MixerDeviceSnapshot? keepDev = null;
            if (!string.IsNullOrWhiteSpace(persistedDevId))
                keepDev = group.FirstOrDefault(g => string.Equals(g.Dev.DeviceId, persistedDevId, StringComparison.OrdinalIgnoreCase)).Dev;

            keepDev ??= group.FirstOrDefault(g => g.Dev.IsDefault).Dev;
            keepDev ??= group[0].Dev;

            foreach (var (dev, app) in group)
            {
                if (!ReferenceEquals(dev, keepDev))
                    dev.Apps.Remove(app);
            }
        }
    }

    public static bool SetDeviceVolume(string deviceId, float scalar)
    {
        return MutateDevice(deviceId, dev =>
        {
            float clamped = Math.Clamp(scalar, 0f, 1f);
            dev.AudioEndpointVolume.MasterVolumeLevelScalar = clamped;
            if (clamped > 0.001f && dev.AudioEndpointVolume.Mute)
                dev.AudioEndpointVolume.Mute = false;
        });
    }

    public static bool SetDeviceMute(string deviceId, bool muted)
    {
        return MutateDevice(deviceId, dev =>
        {
            dev.AudioEndpointVolume.Mute = muted;
        });
    }

    public static List<MixerCaptureSnapshot> GetCaptureDevices()
    {
        var result = new List<MixerCaptureSnapshot>();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            string defaultId = string.Empty;
            try
            {
                using var defDev = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
                defaultId = defDev.ID ?? string.Empty;
            }
            catch
            {
                try
                {
                    using var defDev = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console);
                    defaultId = defDev.ID ?? string.Empty;
                }
                catch { }
            }

            foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                try
                {
                    string devId = dev.ID ?? string.Empty;
                    string friendly = dev.FriendlyName ?? "Micrófono";
                    bool isDef = string.Equals(devId, defaultId, StringComparison.OrdinalIgnoreCase);
                    float vol = 1f;
                    bool muted = false;
                    try
                    {
                        vol = Math.Clamp(dev.AudioEndpointVolume.MasterVolumeLevelScalar, 0f, 1f);
                        muted = dev.AudioEndpointVolume.Mute;
                    }
                    catch { }

                    result.Add(new MixerCaptureSnapshot
                    {
                        DeviceId = devId,
                        FriendlyName = friendly,
                        ShortName = FormatShortDeviceName(friendly),
                        IsDefault = isDef,
                        Volume = vol,
                        IsMuted = muted
                    });
                }
                catch { }
                finally
                {
                    dev.Dispose();
                }
            }
        }
        catch { }

        return result
            .OrderByDescending(d => d.IsDefault)
            .ThenBy(d => d.ShortName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static MixerCaptureSnapshot? GetDefaultCaptureDevice()
    {
        var list = GetCaptureDevices();
        return list.FirstOrDefault(d => d.IsDefault) ?? list.FirstOrDefault();
    }

    public static bool? ToggleDefaultCaptureMute()
    {
        var def = GetDefaultCaptureDevice();
        if (def == null) return null;
        bool next = !def.IsMuted;
        return SetCaptureDeviceMute(def.DeviceId, next) ? next : null;
    }

    public static bool SetCaptureDeviceVolume(string deviceId, float scalar) => SetDeviceVolume(deviceId, scalar);

    public static bool SetCaptureDeviceMute(string deviceId, bool muted) => SetDeviceMute(deviceId, muted);

    public static bool SetDefaultCaptureDevice(string deviceId) => SetDefaultAudioDevice(deviceId);

    public static bool SetAppVolume(string deviceId, string processKey, float scalar)
    {
        float clamped = Math.Clamp(scalar, 0f, 1f);
        return MutateMatchingSessions(deviceId, processKey, s =>
        {
            s.SimpleAudioVolume.Volume = clamped;
            if (clamped > 0.001f && s.SimpleAudioVolume.Mute)
                s.SimpleAudioVolume.Mute = false;
        });
    }

    public static bool SetAppMute(string deviceId, string processKey, bool muted)
    {
        return MutateMatchingSessions(deviceId, processKey, s =>
        {
            s.SimpleAudioVolume.Mute = muted;
        });
    }

    public static bool? ToggleMuteForProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return null;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            bool? targetMute = null;
            foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                try
                {
                    var sessions = dev.AudioSessionManager.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        if (s.State == AudioSessionState.AudioSessionStateExpired) continue;
                        int pid = (int)s.GetProcessID;
                        if (pid == 0) continue;

                        string pname = string.Empty;
                        try
                        {
                            using var proc = Process.GetProcessById(pid);
                            pname = proc.ProcessName ?? string.Empty;
                        }
                        catch { continue; }

                        if (!string.Equals(pname, processName, StringComparison.OrdinalIgnoreCase)) continue;
                        targetMute ??= !s.SimpleAudioVolume.Mute;
                        s.SimpleAudioVolume.Mute = targetMute.Value;
                    }
                }
                catch { }
                finally { dev.Dispose(); }
            }
            return targetMute;
        }
        catch
        {
            return null;
        }
    }

    public static bool? IsProcessMuted(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return null;
        bool? result = null;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                try
                {
                    if (result != null) continue;
                    var sessions = dev.AudioSessionManager.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        if (s.State == AudioSessionState.AudioSessionStateExpired) continue;
                        int pid = (int)s.GetProcessID;
                        if (pid == 0) continue;

                        try
                        {
                            using var proc = Process.GetProcessById(pid);
                            if (string.Equals(proc.ProcessName, processName, StringComparison.OrdinalIgnoreCase))
                            {
                                result = s.SimpleAudioVolume.Mute;
                                break;
                            }
                        }
                        catch { }
                    }
                }
                catch { }
                finally { dev.Dispose(); }
            }
        }
        catch { }
        return result;
    }

    private static bool MutateDevice(string deviceId, Action<MMDevice> action)
    {
        if (string.IsNullOrWhiteSpace(deviceId)) return false;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var dev = enumerator.GetDevice(deviceId);
            if (dev == null) return false;
            action(dev);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool MutateMatchingSessions(string deviceId, string processKey, Action<AudioSessionControl> action)
    {
        if (string.IsNullOrWhiteSpace(deviceId) || string.IsNullOrWhiteSpace(processKey)) return false;
        return MutateDevice(deviceId, dev =>
        {
            var sessions = dev.AudioSessionManager.Sessions;
            for (int i = 0; i < sessions.Count; i++)
            {
                var s = sessions[i];
                if (s.State == AudioSessionState.AudioSessionStateExpired) continue;

                bool isSys = s.IsSystemSoundsSession || s.GetProcessID == 0;
                if (processKey == "__SYSTEM__")
                {
                    if (isSys) action(s);
                    continue;
                }

                if (isSys) continue;
                int pid = (int)s.GetProcessID;
                string key = $"PID_{pid}";
                try
                {
                    using var proc = Process.GetProcessById(pid);
                    if (!string.IsNullOrWhiteSpace(proc.ProcessName))
                        key = proc.ProcessName;
                }
                catch { }

                if (string.Equals(key, processKey, StringComparison.OrdinalIgnoreCase))
                    action(s);
            }
        });
    }

    private static string ResolveSessionDisplayName(AudioSessionControl session, string procName, string? fileDesc, string? mainWindowTitle)
    {
        if (!string.IsNullOrWhiteSpace(session.DisplayName))
        {
            string dn = session.DisplayName.Trim();
            if (!dn.StartsWith("@%", StringComparison.Ordinal))
                return dn;
        }

        if (!string.IsNullOrWhiteSpace(fileDesc))
            return fileDesc.Trim();

        if (!string.IsNullOrWhiteSpace(mainWindowTitle))
            return mainWindowTitle.Trim();

        return string.IsNullOrWhiteSpace(procName) ? "Aplicación" : PrettifyProcessName(procName);
    }

    private static string PrettifyProcessName(string procName)
    {
        return procName.ToLowerInvariant() switch
        {
            "chrome" => "Google Chrome",
            "msedge" => "Microsoft Edge",
            "firefox" => "Firefox",
            "spotify" => "Spotify",
            "youtube music" => "YouTube Music",
            "discord" => "Discord",
            "vlc" => "VLC",
            _ => char.ToUpperInvariant(procName[0]) + procName[1..]
        };
    }

    private static string FormatShortDeviceName(string friendlyName)
    {
        if (friendlyName.Contains("Sonar", StringComparison.OrdinalIgnoreCase))
        {
            if (friendlyName.Contains("Media", StringComparison.OrdinalIgnoreCase)) return "SONAR • MEDIOS";
            if (friendlyName.Contains("Gaming", StringComparison.OrdinalIgnoreCase)) return "SONAR • JUEGOS";
            if (friendlyName.Contains("Aux", StringComparison.OrdinalIgnoreCase)) return "SONAR • AUX";
            if (friendlyName.Contains("Chat", StringComparison.OrdinalIgnoreCase)) return "SONAR • CHAT";
            if (friendlyName.Contains("Microphone", StringComparison.OrdinalIgnoreCase)) return "SONAR • MIC";
            return "STEELSERIES SONAR";
        }

        int paren = friendlyName.IndexOf('(');
        if (paren > 3)
            return friendlyName[..paren].Trim();

        return friendlyName;
    }

    private static int GetSortWeight(string friendlyName)
    {
        if (friendlyName.Contains("Sonar", StringComparison.OrdinalIgnoreCase))
        {
            if (friendlyName.Contains("Media", StringComparison.OrdinalIgnoreCase)) return 1;
            if (friendlyName.Contains("Gaming", StringComparison.OrdinalIgnoreCase)) return 2;
            if (friendlyName.Contains("Aux", StringComparison.OrdinalIgnoreCase)) return 3;
            if (friendlyName.Contains("Chat", StringComparison.OrdinalIgnoreCase)) return 4;
            return 5;
        }
        return 10;
    }
}
