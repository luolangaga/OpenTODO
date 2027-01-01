using AwAUI.UI;
using AwAUI.Svg;
using I = AwAUI.Icons.Lucide.LucideIcons;

namespace OpenTodo;

public sealed partial class MainPage
{
    string lastTaskPage = "day";
    readonly Ref<Element> draftInput = new();
    bool IsTaskView => page is not ("settings" or "admin" or "trash" or "mail");
    bool CanCompose => query == "" && IsTaskView && page is not ("done" or "flag" or "assigned");

    void OpenMail()
    {
        if (IsTaskView) lastTaskPage = page;
        page = "mail";
        selected = panel = query = message = menu = confirm = mailPassword = "";
        addingMail = false;
    }
    void ReturnToTasks()
    {
        if (!IsTaskView)
            page = Views.Any(x => x.key == lastTaskPage) || Lists.Any(b => b.Id == lastTaskPage) ? lastTaskPage : "day";
        addingMail = false;
        query = message = menu = mailPassword = "";
    }
    void NewTask()
    {
        if (!CanCompose) Go(space.DefaultId);
        Root?.RequestAfterLayout(() => draftInput.Current?.Focus());
    }

    Div ApplicationRail()
    {
        Div AppButton(SvgDocument icon, string label, bool active, Action click)
        {
            var button = Tap(active ? "tool railSelected" : "tool", click, Ic(icon, active ? "blue" : "ink", 20));
            button.AriaLabel = label;
            return button;
        }
        return D("col mailRail g12",
            AppButton(I.CircleCheck, L("待办", "Tasks"), IsTaskView, ReturnToTasks),
            AppButton(I.Mail, L("邮件", "Mail"), MailMode, OpenMail),
            AppButton(I.Plus, MailMode ? L("添加邮箱", "Add account") : L("新建清单", "New list"), false, MailMode ? AddAccount : () => { if (!IsTaskView) ReturnToTasks(); ListForm(null); }),
            Gap(), AppButton(I.Settings, L("设置", "Settings"), page == "settings", () => Go("settings")));
    }

    Div WorkspaceArea() => D("col grow mailContent g8");
    Div Ribbon(params Node[] commands) => D("row wrap ribbon g4", commands);

    Node TaskWorkspace()
    {
        var area = WorkspaceArea();
        var panes = D("row grow mailBody");
        if (IsTaskView || query != "")
        {
            var head = D("row g8", Command(I.Mail, L("邮件", "Mail"), OpenMail), T(Title, "bold grow"),
                T(DateLabel(today), "small"), Command(I.Plus, L("新建清单", "New list"), () => ListForm(null)));
            var ribbon = Ribbon(B(L("新任务", "New task"), NewTask, true),
                Command(I.LayoutGrid, L("网格", "Grid"), () => grid = true, grid),
                Command(I.List, L("列表", "List"), () => grid = false, !grid),
                Command(I.ArrowUpDown, Option(sort), () => menu = "sort"),
                Command(I.Layers, grouping == "" ? L("分组", "Group") : Option(grouping), () => menu = "group", grouping != ""));
            if (page == "day" && query == "") ribbon.Children.Add(Command(I.Sparkles, L("建议", "Suggestions"), () => { selected = ""; panel = panel == "suggest" ? "" : "suggest"; }, panel == "suggest"));
            if (ms != null) ribbon.Children.Add(Command(I.Archive, L("导入待办", "Import To Do"), () => Run(Import)));
            if (cloud != null) ribbon.Children.Add(Command(I.RefreshCw, L("同步", "Sync"), () => Run(Sync)));
            area.Children.Add(head); area.Children.Add(ribbon);
        }
        if (!collapsed && (HostWindow?.ClientSize.Width >= 1130 || (selected == "" && panel == ""))) panes.Children.Add(Sidebar());
        var taskView = IsTaskView || query != "";
        var main = Track(D(taskView ? "col grow taskCanvas" : "col grow canvas"), canvas);
        main.Key = "canvas";
        main.Children.Add(taskView ? Board() : page switch
        {
            "trash" => TrashPage(),
            "admin" => AdminPage(),
            _ => SettingsPage()
        });
        panes.Children.Add(main);
        if (panel == "list") panes.Children.Add(ListPanel());
        else if (panel == "suggest") panes.Children.Add(Suggestions());
        else if (selected != "" && All.FirstOrDefault(x => x.t.Id == selected) is ({ } b, { } t)) panes.Children.Add(Detail(b, t));
        area.Children.Add(panes);
        return area;
    }
}
