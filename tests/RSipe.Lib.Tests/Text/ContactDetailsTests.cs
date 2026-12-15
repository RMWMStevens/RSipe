using RSipe.Lib.Text;

namespace RSipe.Lib.Tests.Text;

// Every address, mail name and number here is made up.
public sealed class ContactDetailsTests
{
    [Theory]
    [InlineData("See http://example.org/soup.", "http://example.org/soup")]
    [InlineData("Kijk op HTTPS://voorbeeld.nl/a?b=1, echt.", "HTTPS://voorbeeld.nl/a?b=1")]
    [InlineData("More on www.example.org!", "www.example.org")]
    [InlineData("Win a prize at bit.ly/abc now", "bit.ly/abc")]
    [InlineData("Bestel bij voorbeeld.nl.", "voorbeeld.nl")]
    [InlineData("Order at EXAMPLE.COM today", "EXAMPLE.COM")]
    [InlineData("(shop.example.co.uk)", "shop.example.co.uk")]
    [InlineData("App me via wa.me/31000000000", "wa.me/31000000000")]
    [InlineData("bit\u200D.ly/abc", "bit.ly/abc")]
    public void Find_Link(string text, string bit) =>
        Assert.Equal(new ContactFind(ContactKind.Link, bit), ContactDetails.Find(text));

    [Theory]
    [InlineData("Mail oma@voorbeeld.nl for more", "oma@voorbeeld.nl")]
    [InlineData("Write to jan.de-vries+soup@mail.example.com.", "jan.de-vries+soup@mail.example.com")]
    public void Find_Email(string text, string bit) =>
        Assert.Equal(new ContactFind(ContactKind.Email, bit), ContactDetails.Find(text));

    [Theory]
    [InlineData("Bel 0612345678 voor taart", "0612345678")]
    [InlineData("Call +31 6 12345678 today", "+31 6 12345678")]
    [InlineData("App 06-1234.5678", "06-1234.5678")]
    [InlineData("App 06 - 12345678 even", "06 - 12345678")]
    [InlineData("Bel 06–12345678", "06–12345678")]
    [InlineData("Bel 010 123 45 67.", "010 123 45 67")]
    public void Find_Phone(string text, string bit) =>
        Assert.Equal(new ContactFind(ContactKind.Phone, bit), ContactDetails.Find(text));

    [Theory]
    [InlineData("Bake at 180 °C for 25 minutes.")]
    [InlineData("Bak @ 180 °C, 10-12 min.")]
    [InlineData("Use 1/2 cup, 1.5 kg and 2 x 400 g.")]
    [InlineData("Oma's recipe from 1962, made again in 2024-2025.")]
    [InlineData("Gebruik ca. 200 g, bijv. spelt, e.g. o.a. rogge, d.w.z. donker.")]
    [InlineData("Roer het.De saus wordt dik.")]
    [InlineData("Stir in the cream.Be quick.")]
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
    [InlineData("ah.nl")]
    [InlineData("Lekker bij voorbeeld.com")]
    public void Find_WithoutBareDomains_LetsADomainPass(string text) =>
        Assert.Null(ContactDetails.Find(text, bareDomains: false));

    [Theory]
    [InlineData("https://ah.nl", ContactKind.Link)]
    [InlineData("www.ah.nl", ContactKind.Link)]
    [InlineData("info@ah.nl", ContactKind.Email)]
    [InlineData("0612345678", ContactKind.Phone)]
    public void Find_WithoutBareDomains_StillFindsTheRest(string text, ContactKind kind) =>
        Assert.Equal(kind, ContactDetails.Find(text, bareDomains: false)?.Kind);
}
