namespace RSipe.App.Photos;

/// <summary>How a photo action ended. The endpoints turn it into a status code.</summary>
public enum PhotoOutcome
{
    Ok,
    /// <summary>No such recipe, or someone else's draft. Not used for a missing photo: removing one is <see cref="Ok"/>.</summary>
    NotFound,
    /// <summary>The caller is not the author.</summary>
    NotAuthor,
    /// <summary>The upload breaks a rule; the result says which.</summary>
    Invalid,
    /// <summary>The member is over an upload limit; the result says how long to wait.</summary>
    TooMany,
    /// <summary>The data disk is too full to take a photo; the result says how long to wait.</summary>
    DiskLow,
    /// <summary>The product source has no photo for the recipe's barcode, or none could be downloaded.</summary>
    NoProductPhoto,
}
