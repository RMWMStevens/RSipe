using RSipe.Lib.Products;

namespace RSipe.App.Products;

/// <summary>How a product action ended. The endpoints turn it into a status code.</summary>
public enum ProductOutcome
{
    Ok,

    /// <summary>The barcode is not an EAN-13, EAN-8, UPC-A or UPC-E with a valid check digit.</summary>
    InvalidBarcode,

    /// <summary>The minutes are outside 1 to 600, or the name is too long or holds a control character, such as a line break.</summary>
    InvalidTime,

    /// <summary>The typed name holds a link, an email address or a phone number.</summary>
    ContactInName,

    /// <summary>The member is over the limit; the result says how long to wait.</summary>
    TooMany,
}

/// <summary>What a product action returns: the outcome, the product for a lookup, or the time to wait.</summary>
public sealed record ProductResult(ProductOutcome Outcome, ProductDetails? Details = null, TimeSpan Wait = default)
{
    public static ProductResult Of(ProductOutcome outcome) => new(outcome);
}
