using AwAUI.UI;
using I = AwAUI.Icons.Lucide.LucideIcons;
using System.Globalization;
namespace OpenTodo;

public sealed partial class MainPage
{
    string listId = "", listName = "", group = "", target = "", step = "", confirm = "";
    void ListForm(Book? b)
    {
        selected = target = confirm = "";
        listId = b?.Id ?? ""; listName = b?.Name ?? ""; group = b?.Group ?? "";
        panel = "list";
    }
    Div Side(string title) => Track(D("side col scroll g16", D("row", T(title, "sectionTitle grow"), Tool(I.X, () => { selected = panel = confirm = ""; }))), inspector);
    Node ListPanel()
    {
        var box = Side(listId == "" ? L("新建清单", "New list") : L("清单设置", "List settings"));
        var row = space.Books.FirstOrDefault(x => x.Data.Id == listId);
        var b = row?.Data;
        box.Children.Add(Label(L("名称", "Name"), Field(listName, L("清单名称", "List name"), s => listName = s, Apply)));
        box.Children.Add(Label(L("分组", "Group"), Field(group, L("选填", "Optional"), s => group = s, Apply)));
        void Apply()
        {
            if (listName.Trim() == "") return;
            var data = (b ?? new Book(Clock.Id(), "", 0, [])) with { Name = listName.Trim(), Group = group.Trim(), Changed = Clock.Next(b?.Changed ?? 0) };
            Store(data); Go(data.Id);
        }
        box.Children.Add(B(L("保存", "Save"), Apply, true));
        if (b != null && (row!.Owner == "" || row.Owner == cloud?.User.Name))
        {
            if (cloud != null)
            {
                box.Children.Add(Label(L("共享给端点用户", "Share with server user"), Field(target, L("账号", "Account"), s => target = s)));
                void Share(bool allow) => Run(async () =>
                {
                    await Sync(); await cloud.Share(b.Id, new Grant(target, allow)); message = L("共享设置已更新", "Sharing updated");
                });
                box.Children.Add(D("row g8", B(L("共享", "Share"), () => Share(true)), B(L("撤销", "Revoke"), () => Share(false))));
            }
            box.Children.Add(Remove(b.Id, () => { Store(b with { Deleted = true, Changed = Clock.Next(b.Changed) }); Go("day"); }));
        }
        return box;
    }
    Node Remove(string id, Action remove) => Tap("row g8 section", () => { if (confirm == id) { remove(); confirm = ""; } else confirm = id; },
        Ic(I.Trash, "red", 16), T(confirm == id ? L("再次点击确认删除", "Click again to confirm") : L("删除", "Delete"), "danger"));
    string editId = "", date = "", alarm = "", title = "", notes = "", assignee = "";
    Node Detail(Book b, Todo t)
    {
        if (editId != t.Id)
        {
            editId = t.Id; title = t.Title; notes = t.Notes; assignee = t.Assigned;
            date = t.Due?.ToString("yyyy-MM-dd") ?? ""; alarm = t.Reminder?.LocalDateTime.ToString("yyyy-MM-dd HH:mm") ?? "";
            step = ""; confirm = "";
        }
        var side = Side(L("任务详情", "Task details"));
        void Update(Todo value) => Store(b.Put(value.Edit()));
        void Commit()
        {
            if (title.Trim() == "") throw new ArgumentException(L("请输入标题", "Title required"));
            DateOnly? due = date.Trim() == "" ? null : DateOnly.ParseExact(date.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            DateTimeOffset? remind = alarm.Trim() == "" ? null : DateTimeOffset.ParseExact(alarm.Trim(), "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal);
            Update(t with { Title = title.Trim(), Notes = notes, Due = due, Reminder = remind, Assigned = assignee.Trim() });
            selected = editId = "";
        }
        side.Children.Add(Field(title, L("标题", "Title"), s => title = s, Commit));
        side.Children.Add(Tap("row g10", () => Update(t with { Day = t.Day == today ? null : today }), Ic(I.Sun, "blue"), T(t.Day == today ? L("从我的一天移除", "Remove from My Day") : L("添加到我的一天", "Add to My Day"), "link")));
        var steps = t.Steps ?? [];
        foreach (var s in steps)
            side.Children.Add(Key(D("row g6", Tool(s.Done ? I.CircleCheck : I.Circle, () => Update(t with { Steps = steps.Select(v => v.Id == s.Id ? s with { Done = !s.Done } : v).ToArray() })),
                T(s.Text, s.Done ? "finished grow" : "body grow"), Tool(I.X, () => Update(t with { Steps = steps.Where(v => v.Id != s.Id).ToArray() }))), s.Id));
        void AddStep() { if (step.Trim() == "") return; Update(t with { Steps = [.. steps, new Step(Clock.Id(), step.Trim())] }); step = ""; }
        side.Children.Add(D("row g6", D("grow", Field(step, L("添加步骤", "Add step"), s => step = s, AddStep)), Tool(I.Plus, AddStep)));
        Div ScheduleRow(AwAUI.Svg.SvgDocument icon, string label, string value, Action click) =>
            Tap("row scheduleRow g8", click, Ic(icon, "blue", 16), T(label, "small"), Gap(), T(value, "link"), Ic(I.ChevronRight, "muted", 14));
        side.Children.Add(D("col schedule",
            ScheduleRow(I.Calendar, L("截止日期", "Due date"), DateOnly.TryParse(date, out var d) ? Friendly(d) : L("选择日期", "Pick date"),
                () => Dates(DateOnly.TryParse(date, out var day) ? day : null, v => date = v?.ToString("O") ?? "")),
            ScheduleRow(I.Bell, L("提醒", "Reminder"), alarm == "" ? L("设置提醒", "Set time") : alarm,
                () => Remind(DateTimeOffset.TryParse(alarm, out var a) ? a : null, v => alarm = v?.LocalDateTime.ToString("yyyy-MM-dd HH:mm") ?? "")),
            ScheduleRow(I.RefreshCw, L("重复", "Repeat"), RepeatName(t.Repeat), () => Repeats(t.Repeat, v => Update(t with { Repeat = v })))));
        if (cloud != null) side.Children.Add(Label(L("分配给共享成员", "Assign to a member"), Field(assignee, L("账号", "Account"), s => assignee = s)));
        side.Children.Add(new AwAUI.Controls.TextBox { AcceptsReturn = true, Text = notes, TextChanged = s => notes = s, Class = "note", Watermark = L("添加备注或 #标签", "Add notes or #tags") });
        side.Children.Add(Tap("row g8", () => Run(() => Attach(b.Id, t.Id)), Ic(I.Paperclip, "blue", 16), T(L("添加附件 · 512 KB", "Attach file · 512 KB"), "link")));
        foreach (var f in t.Files ?? []) side.Children.Add(FileRow(f, () => Update(t with { Files = t.Files!.Where(x => x.Id != f.Id).ToArray() })));
        side.Children.Add(B(L("保存更改", "Save changes"), Commit, true));
        side.Children.Add(T(L("移至清单", "Move to list"), "small"));
        foreach (var dest in Lists.Where(x => x.Id != b.Id).Take(50))
            side.Children.Add(Key(Tap("row g8", () => { Save(space.Save(b.Put(t.Edit() with { Deleted = true, Moved = true })).Save(dest.Put(t.Edit()))); selected = editId = ""; },
                Ic(I.Folder, "green", 16), T(Name(dest), "body")), dest.Id));
        side.Children.Add(Remove(t.Id, () => { Update(t with { Deleted = true }); selected = editId = ""; }));
        return side;
    }
}
