using RSipe.Lib.Text;

namespace RSipe.Lib.Tests.Text;

// Every address, mail name and number here is made up.
public sealed class ContactDetailsTests
{
    [Theory]
    [InlineData("See http://example.org/soup.", "http://example.org/soup")]
    [InlineData("Kijk op HTTPS://example.net/a?b=1, echt.", "HTTPS://example.net/a?b=1")]
    [InlineData("More on www.example.org!", "www.example.org")]
    [InlineData("Win a prize at bit.ly/abc now", "bit.ly/abc")]
    [InlineData("Bestel bij example.net.", "example.net")]
    [InlineData("Order at EXAMPLE.COM today", "EXAMPLE.COM")]
    [InlineData("(shop.example.co.uk)", "shop.example.co.uk")]
    [InlineData("App me via wa.me/31000000000", "wa.me/31000000000")]
    [InlineData("bit\u200D.ly/abc", "bit.ly/abc")]
    [InlineData("Lees meer...bit.ly/abc", "bit.ly/abc")]
    [InlineData("Kijk op..example.net", "example.net")]
    [InlineData("Go to Bit.Ly/abc", "Bit.Ly/abc")]
    [InlineData("Kijk op example.de/soep", "example.de/soep")]
    public void Find_Link_ReturnsLinkAndBit(string text, string bit) =>
        Assert.Equal(new ContactFind(ContactKind.Link, bit), ContactDetails.Find(text));

    [Theory]
    [InlineData("Mail oma@example.com for more", "oma@example.com")]
    [InlineData("Write to jan.de-vries+soup@mail.example.com.", "jan.de-vries+soup@mail.example.com")]
    public void Find_Email_ReturnsEmailAndBit(string text, string bit) =>
        Assert.Equal(new ContactFind(ContactKind.Email, bit), ContactDetails.Find(text));

    [Theory]
    [InlineData("Bel 0612345678 voor taart", "0612345678")]
    [InlineData("Call +31 6 12345678 today", "+31 6 12345678")]
    [InlineData("App 06-1234.5678", "06-1234.5678")]
    [InlineData("App 06 - 12345678 even", "06 - 12345678")]
    [InlineData("Bel 06–12345678", "06–12345678")]
    [InlineData("Bel 010 123 45 67.", "010 123 45 67")]
    [InlineData("Bel (020) 123 45 67 voor taart", "(020) 123 45 67")]
    [InlineData("Bel (06) 12345678", "(06) 12345678")]
    public void Find_Phone_ReturnsPhoneAndBit(string text, string bit) =>
        Assert.Equal(new ContactFind(ContactKind.Phone, bit), ContactDetails.Find(text));

    [Theory]
    [InlineData("Bake at 180 °C for 25 minutes.")]
    [InlineData("Bak @ 180 °C, 10-12 min.")]
    [InlineData("Use 1/2 cup, 1.5 kg and 2 x 400 g.")]
    [InlineData("Oma's recipe from 1962, made again in 2024-2025.")]
    [InlineData("Gebruik ca. 200 g, bijv. spelt, e.g. o.a. rogge, d.w.z. donker.")]
    [InlineData("Roer het.De saus wordt dik.")]
    [InlineData("Stir in the cream.Be quick.")]
    [InlineData("Snijd de ui fijn.de knoflook ook.")]
    [InlineData("Roer tot het dik is...de rest volgt.")]
    [InlineData("Gemaakt op 24-12-2025 18:00.")]
    [InlineData("Gemaakt op 24-12-2025 18.00 uur.")]
    [InlineData("Gemaakt op 24.12.2025 18u00.")]
    [InlineData("Made on 2025-12-24 18 h.")]
    [InlineData("Zo klaar.Top? Lekker.Me# nu.")]
    [InlineData("Zo klaar.Top?! (klaar.Top?)")]
    [InlineData("Gemaakt (24-12-2025 18:00).")]
    [InlineData("Set the oven to 200/180/160 and wait 10 - 12 - 15 min.")]
    [InlineData("Taste it @home.")]
    [InlineData("Version 1.2.3 of the sauce costs 12,50.")]
    [InlineData("Makes 12 345 678 crumbs.")]
    [InlineData("")]
    public void Find_PlainRecipeText_IsNull(string text) =>
        Assert.Null(ContactDetails.Find(text));

    [Fact]
    public void Find_GivesTheFirstOne()
    {
        Assert.Equal(new ContactFind(ContactKind.Phone, "0612345678"), ContactDetails.Find("0612345678 or bit.ly/abc"));
        Assert.Equal(new ContactFind(ContactKind.Link, "bit.ly/abc"), ContactDetails.Find("bit.ly/abc or 0612345678"));
    }

    [Theory]
    [InlineData("example.net")]
    [InlineData("Lekker bij example.com")]
    public void Find_WithoutBareDomains_LetsADomainPass(string text) =>
        Assert.Null(ContactDetails.Find(text, bareDomains: false));

    [Theory]
    [InlineData("https://example.net", ContactKind.Link)]
    [InlineData("www.example.net", ContactKind.Link)]
    [InlineData("info@example.net", ContactKind.Email)]
    [InlineData("0612345678", ContactKind.Phone)]
    public void Find_WithoutBareDomains_StillFindsTheRest(string text, ContactKind kind) =>
        Assert.Equal(kind, ContactDetails.Find(text, bareDomains: false)?.Kind);
}
