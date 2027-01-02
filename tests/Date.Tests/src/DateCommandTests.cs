using Icod.CommandFramework.Diagnostics;
using Icod.CoreUtils.Shared.Time;
using Xunit;
using Tool = Icod.CoreUtils.Date.Command;

namespace Icod.CoreUtils.Date.Tests;

public sealed class DateCommandTests
{
    [Fact]
    public async Task FormatsInjectedCurrentTime()
    {
        var output = new StringWriter();
        var exitCode = await Tool.RunAsync(
            ["--utc", "+%F %T %z"],
            Context(output),
            new FakeClock()
        );
        Assert.Equal(0, exitCode);
        Assert.Equal(String.Concat("2026-07-27 15:16:17 +0000", Environment.NewLine), output.ToString());
    }

    [Fact]
    public async Task ParsesEpochAndRelativeDates()
    {
        var epoch = new StringWriter();
        Assert.Equal(0, await Tool.RunAsync(["--utc", "--date=@0", "+%s"], Context(epoch), new FakeClock()));
        Assert.Equal(String.Concat("0", Environment.NewLine), epoch.ToString());

        var relative = new StringWriter();
        Assert.Equal(0, await Tool.RunAsync(["--utc", "--date=2 days", "+%F"], Context(relative), new FakeClock()));
        Assert.Equal(String.Concat("2026-07-29", Environment.NewLine), relative.ToString());
    }

    [Theory]
    [InlineData("TZ='UTC' next\tFRI", "2026-07-31 00:00:00")]
    [InlineData("TZ=\"UTC\"LaSt  Monday", "2026-07-20 00:00:00")]
    [InlineData("+2hours", "2026-07-27 17:16:17")]
    [InlineData("-2\u00a0Days\tAgO", "2026-07-29 15:16:17")]
    [InlineData("1 week ago", "2026-07-20 15:16:17")]
    [InlineData("1month", "2026-08-27 15:16:17")]
    public async Task ParsesQuotedZonesAndRelativeDates(string operand, string expected)
    {
        var output = new StringWriter();
        var status = await Tool.RunAsync(
            ["--utc", String.Concat("--date=", operand), "+%F %T"],
            Context(output),
            new FakeClock()
        );

        Assert.Equal(0, status);
        Assert.Equal(String.Concat(expected, Environment.NewLine), output.ToString());
    }

    [Theory]
    [InlineData("+0230", 150)]
    [InlineData("-02:30", -150)]
    [InlineData("Z", 0)]
    public void KeepsExplicitCalendarOffsets(string suffix, int minutes)
    {
        var parsed = GnuDateParser.Parse(
            String.Concat("2026-07-27T15:16:17", suffix),
            new FakeClock().UtcNow,
            TimeZoneInfo.Utc
        );

        Assert.True(parsed.Success, parsed.Diagnostic);
        Assert.Equal("parsed calendar date and time with explicit offset", parsed.Diagnostic);
        Assert.Equal(TimeSpan.FromMinutes(minutes), parsed.Value.Offset);
        Assert.Equal(15, parsed.Value.Hour);
    }

    [Theory]
    [InlineData("TZ='UTC\" tomorrow")]
    [InlineData("nextFriday")]
    [InlineData("2 daysago")]
    [InlineData("2 weekz")]
    [InlineData("1 hour ago ago")]
    public void RejectsMalformedDateOperands(string operand)
    {
        var parsed = GnuDateParser.Parse(operand, new FakeClock().UtcNow, TimeZoneInfo.Utc);
        Assert.False(parsed.Success);
        Assert.Equal("unrecognized date expression", parsed.Diagnostic);
    }

    [Fact]
    public void OutOfRangeRelativeDateRetainsItsDiagnostic()
    {
        var parsed = GnuDateParser.Parse("2147483647 years", new FakeClock().UtcNow, TimeZoneInfo.Utc);
        Assert.False(parsed.Success);
        Assert.Equal("relative date is outside the supported range", parsed.Diagnostic);
    }

    [Fact]
    public void UnknownQuotedZoneRetainsItsDiagnostic()
    {
        var parsed = GnuDateParser.Parse("TZ='Unknown/Zone' now", new FakeClock().UtcNow, TimeZoneInfo.Utc);
        Assert.False(parsed.Success);
        Assert.Equal("unknown time zone: Unknown/Zone", parsed.Diagnostic);
    }

    [Fact]
    public async Task ReadsDateExpressionsFromStandardInput()
    {
        var output = new StringWriter();
        var input = new StringReader(String.Concat("@0", Environment.NewLine, "@60", Environment.NewLine));
        var context = new CommandContext("date", input, output, new StringWriter());
        Assert.Equal(0, await Tool.RunAsync(["--utc", "--file=-", "+%s"], context, new FakeClock()));
        Assert.Equal(String.Concat("0", Environment.NewLine, "60", Environment.NewLine), output.ToString());
    }

    [Fact]
    public async Task IsoAndRfcFormatsAreSupported()
    {
        var iso = new StringWriter();
        Assert.Equal(0, await Tool.RunAsync(["--utc", "--iso-8601=seconds"], Context(iso), new FakeClock()));
        Assert.Contains("2026-07-27T15:16:17+00:00", iso.ToString(), StringComparison.Ordinal);

        var rfc = new StringWriter();
        Assert.Equal(0, await Tool.RunAsync(["--utc", "--rfc-email"], Context(rfc), new FakeClock()));
        Assert.Contains("+0000", rfc.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LargeDateFileStreamsAllRecords()
    {
        var inputText = String.Concat(
            String.Join(Environment.NewLine, Enumerable.Range(0, 2000).Select(index => String.Concat("@", index.ToString()))),
            Environment.NewLine
        );
        var output = new StringWriter();
        var context = new CommandContext("date", new StringReader(inputText), output, new StringWriter());
        Assert.Equal(0, await Tool.RunAsync(["--utc", "--file=-", "+%s"], context, new FakeClock()));
        Assert.Equal(2000, output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task HelpAndVersionWork()
    {
        Assert.Equal(0, await Tool.RunAsync(["--help"], Context(new StringWriter()), new FakeClock()));
        Assert.Equal(0, await Tool.RunAsync(["--version"], Context(new StringWriter()), new FakeClock()));
    }

    [Fact]
    public async Task SetFailureIsReportedCleanly()
    {
        var error = new StringWriter();
        Assert.Equal(1, await Tool.RunAsync(["--set=now"], Context(new StringWriter(), error), new FakeClock()));
        Assert.Contains("cannot set date", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CancellationReturnsConventionalCode()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Equal(130, await Tool.RunAsync([], Context(new StringWriter(), cancellationToken: cancellation.Token), new FakeClock()));
    }

    private static CommandContext Context(
        TextWriter output,
        TextWriter? error = null,
        CancellationToken cancellationToken = default
    ) => new("date", TextReader.Null, output, error ?? new StringWriter(), cancellationToken: cancellationToken);

    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Now => new(2026, 7, 27, 11, 16, 17, TimeSpan.FromHours(-4));
        public DateTimeOffset UtcNow => new(2026, 7, 27, 15, 16, 17, TimeSpan.Zero);

        public ValueTask<bool> TrySetSystemTimeAsync(
            DateTimeOffset value,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(false);
        }
    }
}
