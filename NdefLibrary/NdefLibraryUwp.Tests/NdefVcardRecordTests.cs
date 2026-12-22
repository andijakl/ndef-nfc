using Windows.ApplicationModel.Contacts;

namespace NdefLibraryUwp.Tests;

public class NdefVcardRecordTests
{
    [Fact]
    public void Contact_RoundTrips()
    {
        var contact = new Contact { FirstName = "Ada", LastName = "Example" };
        contact.Emails.Add(new ContactEmail { Address = "ada@example.com", Kind = ContactEmailKind.Work });
        contact.Phones.Add(new ContactPhone { Number = "+1234", Kind = ContactPhoneKind.Home });

        var message = NdefMessage.FromByteArray(new NdefMessage { new NdefVcardRecord(contact) }.ToByteArray());
        var parsed = new NdefVcardRecord(Assert.Single(message)).ContactData;

        Assert.Equal("Ada", parsed.FirstName);
        Assert.Equal("Example", parsed.LastName);
        Assert.Equal("ada@example.com", Assert.Single(parsed.Emails).Address);
        Assert.Equal("+1234", Assert.Single(parsed.Phones).Number);
    }

    [Theory]
    [InlineData("https://www.example.com/", "https://www.example.com/")]
    [InlineData("www.example.com", "http://www.example.com/")]
    public void Website_WithAndWithoutScheme_IsParsed(string url, string expected)
    {
        var record = new NdefVcardRecord($"BEGIN:VCARD\r\nVERSION:3.0\r\nN:Example;Ada;;;\r\nURL:{url}\r\nEND:VCARD\r\n");

        Assert.Equal("Ada", record.ContactData.FirstName);
        Assert.Equal(expected, Assert.Single(record.ContactData.Websites).Uri.ToString());
    }

    [Fact]
    public void InvalidWebsite_IsIgnored()
    {
        var record = new NdefVcardRecord("BEGIN:VCARD\r\nVERSION:3.0\r\nN:Example;Ada;;;\r\nURL:not a valid address\r\nEND:VCARD\r\n");

        Assert.Equal("Ada", record.ContactData.FirstName);
        Assert.Empty(record.ContactData.Websites);
    }
}
