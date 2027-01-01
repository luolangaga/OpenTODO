using AwAUI.UI;
using I = AwAUI.Icons.Lucide.LucideIcons;
namespace OpenTodo;

public sealed partial class MainPage
{
    string menu = "", grouping = "", quickRepeat = "", chosen = "", timeText = "", pickerError = "";
    bool reverse, grid = true;
    DateOnly month;
    DateOnly? picked;
    DateTimeOffset? quickAlarm;
    Action<DateOnly?>? onDate;
    Action<DateTimeOffset?>? onAlarm;
    Action<string>? onRepeat;
    static readonly string[] Cycles = ["", "daily", "weekdays", "weekly", "monthly", "yearly"];
    string RepeatName(string value) => L("不重复|每天|工作日|每周|每月|每年", "No repeat|Daily|Weekdays|Weekly|Monthly|Yearly").Split('|')[Math.Max(0, Array.IndexOf(Cycles, value))];
    string Friendly(DateOnly day) => day == today ? L("今天", "Today") : day == today.AddDays(1) ? L("明天", "Tomorrow") : day.ToString(day.Year == today.Year ? L("M月d日", "MMM d") : "yyyy-MM-dd", Culture);
    void Dates(DateOnly? value, Action<DateOnly?> set)
    {
        menu = "date"; picked = value; onDate = set;
        var d = value ?? today; month = new(d.Year, d.Month, 1);
    }
    void Remind(DateTimeOffset? value, Action<DateTimeOffset?> set)
    {
        var local = value?.LocalDateTime ?? DateTime.Now.AddMinutes(30);
        Dates(DateOnly.FromDateTime(local), _ => { });
        menu = "alarm"; onAlarm = set; timeText = local.ToString("HH:mm"); pickerError = "";
    }
    void Repeats(string value, Action<string> set) { chosen = value; onRepeat = set; menu = "repeat"; }
    void SelectDay(DateOnly? date)
    {
        if (menu == "alarm" && date != null) { picked = date; month = new(date.Value.Year, date.Value.Month, 1); pickerError = ""; return; }
        if (menu == "alarm") onAlarm!(null); else onDate!(date);
        menu = "";
    }
    void SaveAlarm()
    {
        if (!TimeOnly.TryParseExact(timeText.Trim(), "HH:mm", out var time) || picked is not { } day ||
            day.ToDateTime(time) <= DateTime.Now || TimeZoneInfo.Local.IsInvalidTime(day.ToDateTime(time)))
        { pickerError = L("请选择未来时间，使用 HH:mm", "Choose a future time in HH:mm"); return; }
        onAlarm!(new DateTimeOffset(day.ToDateTime(time, DateTimeKind.Local))); menu = "";
    }
    Node Flyout()
    {
        bool alarmMode = menu == "alarm";
        string heading = menu switch { "date" => L("截止日期", "Due date"), "alarm" => L("提醒时间", "Reminder"), "sort" => L("排序方式", "Sort by"), "group" => L("分组依据", "Group by"), _ => L("重复", "Repeat") };
        var box = D("col fly g8", D("row", T(heading, "bold grow"), Tool(I.X, () => menu = "")));
        if (menu is "date" or "alarm")
        {
            var monday = CalendarGrid.NextMonday(today);
            box.Children.Add(D("row g6", B(L("今天", "Today"), () => SelectDay(today)), B(L("明天", "Tomorrow"), () => SelectDay(today.AddDays(1))), B(L("下周一", "Next Mon"), () => SelectDay(monday))));
            box.Children.Add(D("row", Tool(I.ChevronLeft, () => { if (month > DateOnly.MinValue) month = month.AddMonths(-1); }), Gap(),
                T(month.ToString(L("yyyy年 M月", "MMMM yyyy"), Culture), "bold"), Gap(), Tool(I.ChevronRight, () => { if (month.Year < 9999 || month.Month < 12) month = month.AddMonths(1); })));
            var days = D("col");
            days.Children.Add(D("row", L("一 二 三 四 五 六 日", "M T W T F S S").Split(' ').Select(x => D("cell", T(x, "tiny"))).ToArray()));

            for (int i = 0; i < 6; i++)
            {
                var line = D("row");
                for (int j = 0; j < 7; j++)
                {
                    if (CalendarGrid.Cell(month, i * 7 + j) is not { } day) { line.Children.Add(D("cell")); continue; }
                    line.Children.Add(Key(Tap("cell" + (day == picked ? " picked" : day == today ? " now" : ""), () => SelectDay(day),
                        T(day.Day.ToString(), day == picked ? "white" : day.Month != month.Month ? "faint" : day == today ? "link" : "body")), day.ToString("O")));
                }
                days.Children.Add(Key(line, "week" + i));
            }
            box.Children.Add(Track(days, calendarDays));
            if (alarmMode)
            {
                box.Children.Add(D("row g8", T(Friendly(picked!.Value), "small"), D("grow", Field(timeText, "HH:mm", v => timeText = v, SaveAlarm)), B(L("确定", "Set"), SaveAlarm, true)));
                if (pickerError != "") box.Children.Add(T(pickerError, "danger"));
            }
            box.Children.Add(Tap("row option g8", () => SelectDay(null), Ic(I.X, "muted", 15), T(alarmMode ? L("清除提醒", "Clear reminder") : L("清除日期", "Clear date"), "small")));
        }
        else
        {
            var keys = menu switch { "group" => new[] { "", "due", "list", "star" }, "sort" => new[] { "date", "due", "star", "name" }, _ => Cycles };
            foreach (var k in keys)
            {
                bool match = (menu == "sort" ? sort : menu == "group" ? grouping : chosen) == k;
                box.Children.Add(Key(Tap("row option g8" + (match ? " active" : ""), () =>
                {
                    if (menu == "sort") { sort = k; Reflow(); } else if (menu == "group") grouping = k; else onRepeat!(k);
                    menu = "";
                }, T(menu == "repeat" ? RepeatName(k) : Option(k), "body grow"), match ? Ic(I.Check, "blue", 16) : Gap()), "option" + k));
            }
            if (menu == "sort") box.Children.Add(B(reverse ? L("反向排序 ✓", "Reverse ✓") : L("反向排序", "Reverse"), () => reverse = !reverse));
        }
        return D("overlay", Tap("shade", () => menu = ""), Track(box, popup));
    }
    string Option(string key) => key switch { "date" => L("创建时间", "Created"), "due" => L("截止日期", "Due date"), "star" => L("重要性", "Priority"), "name" => L("标题", "Title"), "list" => L("清单", "List"), _ => L("不分组", "None") };
}



