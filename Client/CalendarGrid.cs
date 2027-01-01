namespace OpenTodo;

public static class CalendarGrid
{
    static int Weekday(DateOnly date) => ((int)date.DayOfWeek + 6) % 7;

    public static DateOnly NextMonday(DateOnly today) => today.AddDays(7 - Weekday(today));

    public static DateOnly? Cell(DateOnly month, int index)
    {
        var first = new DateOnly(month.Year, month.Month, 1);
        var day = first.DayNumber - Weekday(first) + index;
        return day < 0 || day > DateOnly.MaxValue.DayNumber ? null : DateOnly.FromDayNumber(day);
    }
}
