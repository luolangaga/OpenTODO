using OpenTodo;
using Xunit;

public class CalendarTests
{
    [Fact]
    public void MondayShortcutAlwaysAdvances()
    {
        var monday = new DateOnly(2026, 12, 28);
        for (int i = 0; i < 7; i++)
            Assert.Equal(new DateOnly(2027, 1, 4), CalendarGrid.NextMonday(monday.AddDays(i)));
    }

    [Fact]
    public void CalendarIncludesLeapDayAndAdjacentMonths()
    {
        var month = new DateOnly(2024, 2, 1);
        Assert.Equal(new DateOnly(2024, 1, 29), CalendarGrid.Cell(month, 0));
        Assert.Equal(new DateOnly(2024, 2, 29), CalendarGrid.Cell(month, 31));
        Assert.Equal(new DateOnly(2024, 3, 10), CalendarGrid.Cell(month, 41));
        Assert.Null(CalendarGrid.Cell(DateOnly.MaxValue, 41));
    }
}
