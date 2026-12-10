namespace RSipe.Lib.Photos;

/// <summary>A rule an uploaded photo breaks. The server sends its name in the answer and in its log.</summary>
public enum PhotoRule
{
    /// <summary>The body is not a photo bundle (<see cref="PhotoBundle"/>).</summary>
    Body,

    /// <summary>A version is not a well-formed JPEG.</summary>
    NotJpeg,

    /// <summary>A version holds a metadata segment (Exif, XMP, a comment).</summary>
    Metadata,

    /// <summary>A version is wider or taller than its limit.</summary>
    Dimensions,

    /// <summary>A version has more bytes than its limit.</summary>
    Bytes,

    /// <summary>A box photo for a recipe whose source is not a product.</summary>
    NeedsProduct,
}
