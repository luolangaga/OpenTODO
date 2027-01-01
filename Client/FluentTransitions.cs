using AwAUI.UI;
using AwA.FluentUI;
using I = AwAUI.Icons.Lucide.LucideIcons;

namespace OpenTodo;

public sealed partial class MainPage
{
    readonly Ref<Element> inputLine = new(), canvas = new(), rail = new(), sheet = new(), inspector = new(), popup = new();
    Ref<Element>? marker;
    bool hidingRail;
    string lastPage = "", lastInspector = "", lastMenu = "", lastLayout = "";
    DateOnly lastMonth;

    static Div Track(Div div, Ref<Element> reference)
    {
        div.Ref = reference;
        return div;
    }

    static float Ease(float p) => 1 - MathF.Pow(1 - p, 3);
    static float Smooth(float p)
    {
        p = Math.Clamp(p, 0, 1);
        return p * p * (3 - 2 * p);
    }

    void Reveal(Ref<Element> target, float dx, float dy, float shrink = 0)
    {
        if (!MotionEnabled) return;
        Root!.RequestAfterLayout(() =>
        {
            if (!IsMounted || target.Current is not { } element) return;
            Tween(Motion.EmphasisMs, p =>
            {
                float tail = 1 - Ease(p);
                var scale = 1 - shrink * tail;
                element.SetVisualOverride(new VisualProps
                {
                    TranslateX = dx * tail,
                    TranslateY = dy * tail,
                    ScaleX = scale,
                    ScaleY = scale,
                    Opacity = 1 - tail
                });
            });
        });
    }

    Div StarButton(bool on, Action change)
    {
        var reference = new Ref<Element>();
        var button = Track(Tool(on ? FilledStar : I.Star, () =>
        {
            var icon = reference.Current;
            change();
            if (icon == null || !MotionEnabled) return;
            Tween(Motion.SlowMs, p =>
            {
                float pulse = MathF.Sin(p * MathF.PI);
                float scale = 1 + (on ? -.17f : .28f) * pulse;
                icon.SetVisualOverride(new VisualProps { ScaleX = scale, ScaleY = scale, RotationRad = .22f * pulse });
            });
        }, on ? "blue" : "muted"), reference);
        button.AriaLabel = on ? L("取消重要", "Remove star") : L("标为重要", "Add star");
        return button;
    }

    void SwitchRail()
    {
        if (hidingRail) return;
        if (!MotionEnabled) { collapsed = !collapsed; return; }
        if (collapsed)
        {
            collapsed = false;
            Reveal(rail, -115, 0);
            Reveal(canvas, -62, 0);
            return;
        }
        if (rail.Current is not { } bar) return;
        hidingRail = true;
        Tween(Motion.NormalMs, p =>
        {
            float t = Smooth(p);
            bar.SetVisualOverride(new VisualProps { TranslateX = -210 * t, Opacity = 1 - t });
            canvas.Current?.SetVisualOverride(new VisualProps { TranslateX = -210 * t });
        }, () =>
        {
            bar.ClearVisualOverride();
            canvas.Current?.ClearVisualOverride();
            collapsed = true;
            hidingRail = false;
            Invalidate();
            Reveal(canvas, 0, 0);
        });
    }

    void AnimateChanges()
    {
        var target = query == "" ? page : "search";
        var detail = selected + "/" + panel;
        var layout = (grid, sort, reverse, grouping, showDone).ToString();
        if (lastPage != target)
        {
            Reveal(canvas, 0, 16);
            var previous = marker?.Current?.BoundingRect.Y;
            if (MotionEnabled && previous is { } y)
                Root!.RequestAfterLayout(() =>
                {
                    if (!IsMounted || marker?.Current is not { } bar) return;
                    float dy = (float)(y - bar.BoundingRect.Y);
                    Tween(Motion.EmphasisMs, p => bar.SetVisualOverride(new VisualProps
                    {
                        TranslateY = dy * (1 - Ease(p)),
                        ScaleY = 1 + MathF.Min(1.4f, Math.Abs(dy) / 92) * MathF.Sin(p * MathF.PI)
                    }));
                });
        }
        else if (lastLayout != layout) Reveal(sheet, 0, 11, .012f);
        if (lastInspector != detail && (selected != "" || panel != "")) Reveal(inspector, 42, 0);
        if (menu != "" && menu != lastMenu) Reveal(popup, 0, 14, .06f);
        else if (menu is "date" or "alarm" && month != lastMonth) Reveal(calendarDays, month > lastMonth ? 22 : -22, 0);
        lastMonth = month;
        lastPage = target;
        lastInspector = detail;
        lastMenu = menu;
        lastLayout = layout;
        marker = null;
    }
    readonly Ref<Element> calendarDays = new();

    // The flight layer sits outside the scroll clip. Its endpoints follow the actual layout.
    sealed record Flight(string Id, Ref<Element> Layer, Ref<Element> Edge);
    readonly List<Flight> flights = [];
    void LaunchTask(string id)
    {
        if (!MotionEnabled || inputLine.Current is not { } source) return;
        var origin = source.BoundingRect;
        var flight = new Flight(id, new(), new());
        flights.Add(flight);
        Reflow(duration: 165);
        Root!.RequestAfterLayout(() =>
        {
            if (!IsMounted) return;
            var target = rows.GetValueOrDefault(id)?.Current?.Children.FirstOrDefault();
            var layer = flight.Layer.Current;
            var border = flight.Edge.Current;
            void Finish()
            {
                target?.ClearVisualOverride();
                flights.Remove(flight);
                Invalidate();
            }
            if (layer == null || target == null || sheet.Current is not { } viewport)
            {
                Finish();
                return;
            }
            var dest = target.BoundingRect;
            var bounds = viewport.BoundingRect;
            if (dest.Y < bounds.Y || dest.Y > bounds.Y + bounds.Height) { Finish(); return; }
            var icon = layer.BoundingRect;
            float x = (float)(dest.X + (dest.Width - icon.Width) / 2 - icon.X);
            float start = (float)(origin.Y + (origin.Height - icon.Height) / 2 - icon.Y);
            float end = (float)(dest.Y + (dest.Height - icon.Height) / 2 - icon.Y);
            target.SetVisualOverride(new VisualProps { Opacity = 0 });
            Tween(175, p =>
            {
                layer.SetVisualOverride(new VisualProps { TranslateX = x, TranslateY = start + (end - start) * p });
                border?.SetVisualOverride(new VisualProps { ScaleX = Math.Max(.001f, p), OriginX = 0 });
            }, Finish);
        });
    }

    Node FlightLayer(Flight f) => Key(Track(D("row flight", Ic(I.Circle, "blue", 18)), f.Layer), "flight:" + f.Id);
}

