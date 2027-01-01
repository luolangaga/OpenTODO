using Xunit;
using OpenTodo;
using System.Text.Json;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using System.Net;

public class Tasks
{
    readonly DateOnly friday = new(2027, 1, 1);
    [Fact]
    public void RecurrenceDoesNotDuplicateAndResetsSteps()
    {
        var item = new Todo("a", "report", 1, 2, Due: friday, Day: friday, Repeat: "weekdays", Steps: [new("step", "draft", true)]);
        var book = new Book("id", "team", 1, [item]);
        var done = book.Toggle(item, friday);
        var next = Assert.Single(done.Items, x => !x.Done);
        Assert.Equal(friday.AddDays(3), next.Due);
        Assert.Null(next.Day);
        Assert.False(next.Steps![0].Done);
        Assert.Equal(2, done.Toggle(item, friday).Items.Length);
    }
    [Fact]
    public void MergeKeepsIndependentEditsAndTombstones()
    {
        var left = new Book("x", "new", 3, [new("1", "delete", 1, 3, Deleted: true), new("2", "new", 2, 2)]);
        var right = new Book("x", "old", 2, [new("1", "old", 1, 2), new("3", "remote", 2, 2)]);
        var result = left.Merge(right);
        Assert.Equal("new", result.Name);
        Assert.Equal(3, result.Items.Length);
        Assert.True(result.Items.Single(x => x.Id == "1").Deleted);
        Assert.Equal(3, right.Merge(result).Items.Length);
    }
    [Fact]
    public void DuringSyncEditsRemainDirty()
    {
        var data = Workspace.Empty("id");
        var before = data.Books[0].Data;
        var after = new Workspace("id", [new(before.Put(new("b", "peer", 1, 2)), 2, false)]);
        var now = data.Save(before.Put(new("a", "typing", 1, 2)));
        var merged = now.Reconcile(data, after);
        Assert.Equal(2, merged.Books[0].Data.Items.Length);
        Assert.True(merged.Books[0].Dirty);
        Assert.Equal(2, merged.Books[0].Revision);
    }
    [Fact]
    public void AotSerializationRoundTrip()
    {
        var book = new Book("x", "任务", 1, [new("task", "中文", 1, 2, Day: friday, Reminder: DateTimeOffset.UtcNow)]);
        var json = JsonSerializer.Serialize(book, Json.Default.Book);
        Assert.Equal(book.Items[0], JsonSerializer.Deserialize(json, Json.Default.Book)!.Items[0]);
    }
    [Fact]
    public void RejectPlaintextRemote()
    {
        Assert.Throws<ArgumentException>(() => new Cloud("http://example.org"));
    }
    [Fact]
    public void HeadlessDesktopSize()
    {
        var p = new HeadlessPlatform();
        p.CreateWindow(new WindowOptions { Title = "OpenTODO", Size = new Size(1230, 800) });
        p.RunFrame();
        Assert.Single(p.Windows);
    }
    [Fact]
    public async Task SyncTwoClients()
    {
        var endpoint = Environment.GetEnvironmentVariable("OPENTODO_TEST_URL");
        if (endpoint == null) return;
        var login = new Login(Clock.Id(), Clock.Id());
        using var a = new Cloud(endpoint);
        using var b = new Cloud(endpoint);
        await a.Authenticate(login, true);
        await b.Authenticate(login, false);
        var first = await a.Sync(Workspace.Empty(a.User.Id));
        var second = await b.Sync(Workspace.Empty(b.User.Id));
        var initial = first.Books.Single().Data;
        var left = first.Save(initial.Put(new Todo("1", "离线编辑", 1, 2)));
        var right = second.Save(initial.Put(new Todo("2", "device two", 1, 2)));
        left = await a.Sync(left);
        right = await b.Sync(right);
        left = await a.Sync(left);
        Assert.Equal(2, left.Books[0].Data.Items.Length);
        var changed = right.Books[0].Data;
        await b.Sync(right.Save(changed.Put(changed.Items[0].Edit() with { Deleted = true })));
        left = await a.Sync(left);
        Assert.Single(left.Books[0].Data.Items, t => !t.Deleted);
        await a.Logout(); await b.Logout();
    }
}
