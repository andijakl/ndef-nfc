using System.Text;
using Windows.ApplicationModel.Appointments;

namespace NdefLibraryUwp.Tests;

public class NdefIcalendarRecordTests
{
    /// <summary>December 24, 2026 in the local time zone of the computer running the tests.</summary>
    private static DateTimeOffset Local(int hour) => new(new DateTime(2026, 12, 24, hour, 0, 0));

    private static string PayloadText(NdefRecord record) => Encoding.UTF8.GetString(record.Payload);

    private static NdefIcalendarRecord Parse(params string[] eventLines)
    {
        var lines = new[] { "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//Test//EN", "BEGIN:VEVENT", "UID:1", "DTSTAMP:20261201T000000Z" }
            .Concat(eventLines)
            .Concat(new[] { "END:VEVENT", "END:VCALENDAR", "" });
        return new NdefIcalendarRecord(Encoding.UTF8.GetBytes(string.Join("\r\n", lines)));
    }

    [Fact]
    public void Appointment_WithReminder_RoundTrips()
    {
        var record = new NdefIcalendarRecord(new Appointment
        {
            Subject = "NFC meeting",
            Location = "Vienna",
            StartTime = Local(9),
            Duration = TimeSpan.FromMinutes(90),
            Reminder = TimeSpan.FromMinutes(15),
        });

        // Negative trigger: before the start of the event
        Assert.Contains("TRIGGER:-PT15M", PayloadText(record));

        var message = NdefMessage.FromByteArray(new NdefMessage { record }.ToByteArray());
        var parsed = new NdefIcalendarRecord(Assert.Single(message)).AppointmentData;
        Assert.Equal("NFC meeting", parsed.Subject);
        Assert.Equal("Vienna", parsed.Location);
        Assert.Equal(Local(9), parsed.StartTime);
        Assert.Equal(TimeSpan.FromMinutes(90), parsed.Duration);
        Assert.Equal(TimeSpan.FromMinutes(15), parsed.Reminder);
    }

    [Theory]
    [InlineData("TRIGGER:-PT15M")]
    [InlineData("TRIGGER:PT15M")] // Written by library versions before 5.0
    public void Reminder_IsParsedAsTimeBeforeStart(string trigger)
    {
        var record = Parse("DTSTART:20261224T090000Z", "BEGIN:VALARM", "ACTION:DISPLAY", trigger, "END:VALARM");

        Assert.Equal(TimeSpan.FromMinutes(15), record.AppointmentData.Reminder);
    }

    [Fact]
    public void AllDayAppointment_KeepsLocalDate()
    {
        var record = new NdefIcalendarRecord(new Appointment
        {
            StartTime = Local(0),
            Duration = TimeSpan.FromDays(2),
            AllDay = true,
        });
        Assert.Contains("DTSTART;VALUE=DATE:20261224", PayloadText(record));

        var parsed = new NdefIcalendarRecord(record.Payload);
        Assert.True(parsed.AppointmentData.AllDay);
        Assert.Equal(Local(0), parsed.AppointmentData.StartTime);
        Assert.Equal(TimeSpan.FromDays(2), parsed.AppointmentData.Duration);
        Assert.Contains("DTSTART;VALUE=DATE:20261224", PayloadText(parsed));
    }

    [Theory]
    [InlineData("")]
    [InlineData(";TZID=My Custom Time Zone")]
    public void StartWithoutKnownTimeZone_IsLocalTime(string timeZone)
    {
        var record = Parse($"DTSTART{timeZone}:20261224T090000", $"DTEND{timeZone}:20261224T103000");

        Assert.Equal(Local(9), record.AppointmentData.StartTime);
        Assert.Equal(TimeSpan.FromMinutes(90), record.AppointmentData.Duration);
    }

    [Fact]
    public void StartWithTimeZone_IsConverted()
    {
        var record = Parse("DTSTART;TZID=America/New_York:20261224T090000");

        Assert.Equal(new DateTime(2026, 12, 24, 14, 0, 0), record.AppointmentData.StartTime.UtcDateTime);
    }

    [Fact]
    public void EventWithoutStart_ThrowsNdefException()
    {
        Assert.Throws<NdefException>(() => Parse("SUMMARY:No start"));
    }
}
