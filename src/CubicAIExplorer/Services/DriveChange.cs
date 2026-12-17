namespace CubicAIExplorer.Services;

/// <summary>
/// WM_DEVICECHANGE as Windows sends it to every top-level window when a volume appears
/// or goes away (USB stick, card, CD, also many drive mappings).
/// </summary>
public static class DriveChange
{
    public const int WM_DEVICECHANGE = 0x0219;
    public const int DBT_DEVICEARRIVAL = 0x8000;
    public const int DBT_DEVICEREMOVECOMPLETE = 0x8004;
    public const int DBT_DEVTYP_VOLUME = 0x0002;

    /// <summary>Offset of dbch_devicetype in DEV_BROADCAST_HDR.</summary>
    public const int DeviceTypeOffset = 4;

    /// <param name="eventCode">wParam of the message.</param>
    /// <param name="deviceType">dbch_devicetype of the structure lParam points to; null when lParam is 0.</param>
    public static bool IsVolumeArrivalOrRemoval(int eventCode, int? deviceType)
    {
        return (eventCode == DBT_DEVICEARRIVAL || eventCode == DBT_DEVICEREMOVECOMPLETE)
            && deviceType == DBT_DEVTYP_VOLUME;
    }
}
