using System.Runtime.CompilerServices;
using ClassIsland.SchoolStats.Models;
using ClassIsland.SchoolStats.Services;

namespace ClassIsland.SchoolStats.Tests;

public sealed class BundledHolidayDataTests
{
    [Fact]
    public async Task Bundled2026DataMatchesPublishedKeyDates()
    {
        var provider = new LocalHolidayProvider(GetRepositoryRoot());
        var holidays = await provider.GetHolidaysAsync(2026);

        Assert.Contains(holidays, holiday =>
            holiday.Name == "元旦调休补班"
            && holiday.StartDate == new DateTime(2026, 1, 4)
            && holiday.Category == HolidayCategory.MakeUpWorkday);
        Assert.Contains(holidays, holiday =>
            holiday.Name == "春节"
            && holiday.StartDate == new DateTime(2026, 2, 15)
            && holiday.EndDate == new DateTime(2026, 2, 23));
        Assert.Contains(holidays, holiday =>
            holiday.StartDate == new DateTime(2026, 9, 20)
            && holiday.Category == HolidayCategory.MakeUpWorkday);
        Assert.DoesNotContain(holidays, holiday =>
            holiday.StartDate == new DateTime(2026, 9, 27)
            && holiday.Category == HolidayCategory.MakeUpWorkday);
    }

    [Fact]
    public async Task Bundled2027DataMatchesAllPublishedDates()
    {
        var provider = new LocalHolidayProvider(GetRepositoryRoot());
        var holidays = await provider.GetHolidaysAsync(2027);

        // 国办发明电〔2026〕10号
        (string Name, int StartMonth, int StartDay, int EndMonth, int EndDay, HolidayCategory Category)[] expected =
        [
            ("元旦", 1, 1, 1, 3, HolidayCategory.LegalHoliday),
            ("春节", 2, 5, 2, 13, HolidayCategory.LegalHoliday),
            ("春节调休补班", 1, 31, 1, 31, HolidayCategory.MakeUpWorkday),
            ("春节调休补班", 2, 14, 2, 14, HolidayCategory.MakeUpWorkday),
            ("清明节", 4, 3, 4, 5, HolidayCategory.LegalHoliday),
            ("劳动节", 5, 1, 5, 5, HolidayCategory.LegalHoliday),
            ("劳动节调休补班", 5, 8, 5, 8, HolidayCategory.MakeUpWorkday),
            ("端午节", 6, 9, 6, 9, HolidayCategory.LegalHoliday),
            ("中秋节", 9, 15, 9, 15, HolidayCategory.LegalHoliday),
            ("国庆节", 10, 1, 10, 7, HolidayCategory.LegalHoliday),
            ("国庆调休补班", 9, 26, 9, 26, HolidayCategory.MakeUpWorkday),
            ("国庆调休补班", 10, 9, 10, 9, HolidayCategory.MakeUpWorkday)
        ];

        Assert.Equal(expected.Length, holidays.Count);
        foreach (var date in expected)
        {
            Assert.Single(holidays, holiday =>
                holiday.Name == date.Name
                && holiday.StartDate == new DateTime(2027, date.StartMonth, date.StartDay)
                && holiday.EndDate == new DateTime(2027, date.EndMonth, date.EndDay)
                && holiday.Category == date.Category);
        }
    }

    [Fact]
    public async Task BundledDataDoesNotPresentUnpublished2028ScheduleAsOfficial()
    {
        var provider = new LocalHolidayProvider(GetRepositoryRoot());

        Assert.Empty(await provider.GetHolidaysAsync(2028));
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(1, 4, true)]
    [InlineData(1, 31, true)]
    [InlineData(2, 5, false)]
    [InlineData(2, 13, false)]
    [InlineData(2, 14, true)]
    [InlineData(4, 5, false)]
    [InlineData(5, 5, false)]
    [InlineData(5, 8, true)]
    [InlineData(6, 9, false)]
    [InlineData(9, 15, false)]
    [InlineData(9, 26, true)]
    [InlineData(10, 7, false)]
    [InlineData(10, 9, true)]
    public async Task Offline2027SchoolDayUsesBundledCalendar(int month, int day, bool expectedSchoolDay)
    {
        var configuration = new SemesterConfiguration();
        var network = new StubHolidayProvider();
        var provider = new FallbackHolidayProvider(network, new LocalHolidayProvider(GetRepositoryRoot()), configuration);
        using var service = new HolidayDataService(provider, configuration);

        Assert.False(configuration.EnableNetworkHolidayUpdate);
        Assert.Equal(expectedSchoolDay, (await service.GetSchoolDayAsync(new DateTime(2027, month, day))).IsSchoolDay);
        Assert.Equal(0, network.CallCount);
    }

    [Fact]
    public async Task OfflineCrossYearSemesterExcludesNewYearAndKeepsSchoolOverrides()
    {
        var newYear = new DateTime(2027, 1, 1);
        var configuration = new SemesterConfiguration
        {
            StartDate = new DateTime(2026, 12, 28),
            EndDate = new DateTime(2027, 1, 4)
        };
        var network = new StubHolidayProvider();
        var provider = new FallbackHolidayProvider(network, new LocalHolidayProvider(GetRepositoryRoot()), configuration);
        using var holidayService = new HolidayDataService(provider, configuration);
        using var statistics = new StatisticsService(configuration, holidayService);

        var stats = await statistics.CalculateStatsAsync(newYear.AddHours(18));

        Assert.Equal(5, stats.TotalSchoolDays);
        Assert.Equal(4, stats.PassedSchoolDays);
        Assert.Equal(40, stats.TotalSchoolHours, 6);
        Assert.Equal(32, stats.PassedSchoolHours, 6);

        configuration.CustomWorkdays =
        [
            new HolidayInfo { Name = "学校补课", StartDate = newYear, EndDate = newYear, Category = HolidayCategory.MakeUpWorkday }
        ];
        configuration.CustomHolidays =
        [
            new HolidayInfo { Name = "学校假期", StartDate = new DateTime(2027, 1, 31),
                EndDate = new DateTime(2027, 1, 31), Category = HolidayCategory.Custom }
        ];
        Assert.True((await holidayService.GetSchoolDayAsync(newYear)).IsSchoolDay);
        Assert.False((await holidayService.GetSchoolDayAsync(new DateTime(2027, 1, 31))).IsSchoolDay);
        Assert.Equal(0, network.CallCount);
    }

    private static string GetRepositoryRoot([CallerFilePath] string sourceFile = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", ".."));
}
