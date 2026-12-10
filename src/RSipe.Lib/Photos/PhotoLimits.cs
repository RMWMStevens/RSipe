namespace RSipe.Lib.Photos;

/// <summary>The size limits of a photo, for the browser that makes it and the server that checks it.</summary>
public static class PhotoLimits
{
    /// <summary>The longest edge of the large version, in pixels.</summary>
    public const int LargeEdge = 1600;

    /// <summary>The longest edge of the small version, which the list cards show, in pixels.</summary>
    public const int SmallEdge = 320;

    /// <summary>The most bytes of the large version: 800 KiB.</summary>
    public const int LargeBytes = 800 * 1024;

    /// <summary>The most bytes of the small version: 120 KiB.</summary>
    public const int SmallBytes = 120 * 1024;

    /// <summary>The length of a photo's random name: 128 random bits as base64url.</summary>
    public const int NameLength = Text.RandomName.Length;

    /// <summary>The most photo uploads one member makes in an hour.</summary>
    public const int UploadsPerHour = 30;

    /// <summary>The content type of an upload: a <see cref="PhotoBundle"/>.</summary>
    public const string BundleType = "application/vnd.rsipe.photo";
}
