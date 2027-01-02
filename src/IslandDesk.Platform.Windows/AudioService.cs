using System.Runtime.InteropServices;

namespace IslandDesk.Platform.Windows;

public sealed class AudioService : IDisposable
{
    private IAudioEndpointVolume? _endpointVolume;

    public AudioService()
    {
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out var device) == 0 && device is not null)
            {
                var iid = typeof(IAudioEndpointVolume).GUID;
                if (device.Activate(ref iid, 23, IntPtr.Zero, out var volObj) == 0)
                {
                    _endpointVolume = (IAudioEndpointVolume)volObj;
                }
            }
        }
        catch
        {
            _endpointVolume = null;
        }
    }

    public (float VolumePercent, bool IsMuted) GetMasterVolume()
    {
        if (_endpointVolume is null) return (50f, false);
        try
        {
            _endpointVolume.GetMasterVolumeLevelScalar(out var level);
            _endpointVolume.GetMute(out var muted);
            return (Math.Clamp(level * 100f, 0f, 100f), muted);
        }
        catch
        {
            return (50f, false);
        }
    }

    public void SetMasterVolume(float percent)
    {
        if (_endpointVolume is null) return;
        try
        {
            var scalar = Math.Clamp(percent / 100f, 0f, 1f);
            _endpointVolume.SetMasterVolumeLevelScalar(scalar, Guid.Empty);
        }
        catch
        {
            // Ignore audio device errors.
        }
    }

    public void ToggleMute()
    {
        if (_endpointVolume is null) return;
        try
        {
            _endpointVolume.GetMute(out var muted);
            _endpointVolume.SetMute(!muted, Guid.Empty);
        }
        catch
        {
            // Ignore audio device errors.
        }
    }

    public void Dispose()
    {
        if (_endpointVolume is not null && Marshal.IsComObject(_endpointVolume))
        {
            Marshal.ReleaseComObject(_endpointVolume);
        }
        _endpointVolume = null;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice? ppEndpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr pNotify);
        int UnregisterControlChangeNotify(IntPtr pNotify);
        int GetChannelCount(out uint pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, Guid pguidEventContext);
        int SetMasterVolumeLevelScalar(float fLevel, Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, Guid pguidEventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }
}
