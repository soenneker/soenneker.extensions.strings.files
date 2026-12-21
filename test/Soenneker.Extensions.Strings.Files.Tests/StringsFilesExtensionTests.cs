using AwesomeAssertions;
using Soenneker.Tests.Unit;

namespace Soenneker.Extensions.Strings.Files.Tests;

public sealed class StringsFilesExtensionTests : UnitTest
{
    [Test]
    public void AppendDateTime_RemovesUnsafeFileNameCharacters()
    {
        string result = " report/../Q?:1 ".AppendDateTime(utcNow: new System.DateTime(2026, 1, 2, 3, 4, 5, System.DateTimeKind.Utc));

        result.Should().NotContain("/").And.NotContain(":").And.NotContain("?").And.NotContain(" ");
    }

    [Test]
    public void AppendsCompleteTimestampForBothClockTypes()
    {
        var now = new System.DateTime(2026, 1, 2, 3, 4, 5, System.DateTimeKind.Utc);
        const string expected = "report-2026-01-02--03-04-05";

        " report ".AppendDateTime(System.TimeZoneInfo.Utc, now).Should().Be(expected);
        " report ".AppendDateTimeOffset(System.TimeZoneInfo.Utc, new System.DateTimeOffset(now)).Should().Be(expected);
    }

    [Test]
    public void ToFileName_DoesNotAllowAPathInTheExtension()
    {
        string result = "report".ToFileName("../\\payload.exe");

        result.Should().NotContain("/").And.NotContain("\\");
        result.Should().EndWith(".payload.exe");
    }

    [Test]
    public void Timestamp_handles_unicode_repeated_invalid_characters_and_multiple_blocks()
    {
        var now = new System.DateTime(2024, 2, 29, 1, 2, 3, System.DateTimeKind.Utc);
        string prefix = "report-\u00e9" + new string('x', 300);
        string suffix = new string('b', 4100);
        string input = prefix + new string('?', 128) + suffix + "\u3000.\u0001";
        input.AppendDateTime(System.TimeZoneInfo.Utc, now).Should().Be(prefix + suffix + ".-2024-02-29--01-02-03");
        new string(' ', 512).AppendDateTime(System.TimeZoneInfo.Utc, now).Should().Be("2024-02-29--01-02-03");
        string.Empty.AppendDateTime(System.TimeZoneInfo.Utc, now).Should().Be("2024-02-29--01-02-03");
    }
}
