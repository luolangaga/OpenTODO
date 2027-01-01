using AwAUI.UI;
using AwAUI.Platform;
using AwA.FluentUI;

namespace OpenTodo;

public sealed partial class MainPage
{
    readonly Dictionary<string, Ref<Element>> rows = [];
    readonly HashSet<string> finishing = [];
    readonly HashSet<IDisposable> frames = [];
    bool MotionEnabled => Root?.Clock != null && Platform.Get<IReducedMotionPreference>()?.PrefersReducedMotion != true;
    void StopMotion() { foreach (var frame in frames) frame.Dispose(); frames.Clear(); }
    void Tween(int ms, Action<float> render, Action? end = null)
    {
        if (!MotionEnabled) { render(1); end?.Invoke(); return; }
        var clock = Root!.Clock!;
        var start = clock.Now;
        IDisposable? frame = null;
        void Step()
        {
            if (frame != null) frames.Remove(frame);
            if (!IsMounted) return;
            float p = Math.Clamp((float)(clock.Now - start).TotalMilliseconds / ms, 0, 1);
            render(p);
            if (p >= 1) { end?.Invoke(); return; }
            frame = clock.ScheduleFrame(Step); frames.Add(frame);
        }
        Step();
    }
    void Reflow(string? created = null, int duration = Motion.EmphasisMs)
    {
        if (!MotionEnabled) return;
        var before = rows.Where(k => k.Value.Current != null).ToDictionary(x => x.Key, x => x.Value.Current!.BoundingRect.Y);
        Root!.RequestAfterLayout(() =>
        {
            if (!IsMounted) return;
            foreach (var (key, reference) in rows)
            {
                if (reference.Current is not { } element || finishing.Contains(key)) continue;
                bool enter = key == created;
                var y = element.BoundingRect.Y;
                float distance = enter ? -14 : before.TryGetValue(key, out var old) ? (float)(old - y) : 0;
                if (Math.Abs(distance) < 1 || Math.Abs(distance) > 220) continue;
                Tween(duration, p =>
                {
                    float tail = MathF.Pow(1 - p, 4);
                    float scale = enter ? 1 - .025f * tail : 1;
                    element.SetVisualOverride(new VisualProps { TranslateY = distance * tail, Opacity = enter ? 1 - tail : 1, ScaleX = scale, ScaleY = scale });
                });
            }
        });
    }
    void Toggle(Book b, Todo t)
    {
        if (finishing.Contains(t.Id)) return;
        var updated = b.Toggle(t, today);
        if (t.Done || !MotionEnabled) { Store(updated); Reflow(t.Id); return; }
        Store(updated);
        finishing.Add(t.Id);
        Root!.RequestAfterLayout(() =>
        {
            if (!IsMounted) return;
            var row = rows.GetValueOrDefault(t.Id)?.Current;
            var check = row?.Children.FirstOrDefault();
            Tween(Motion.EmphasisMs + Motion.FastMs, p =>
            {
                var leave = Math.Clamp((p - .54f) / .46f, 0, 1);
                float size = 1 + .24f * MathF.Sin(MathF.Min(1, p * 2) * MathF.PI);
                check?.SetVisualOverride(new VisualProps { ScaleX = size, ScaleY = size });
                row?.SetVisualOverride(new VisualProps { TranslateX = 16 * leave * leave, Opacity = 1 - leave * leave });
            }, () =>
            {
                row?.SetVisualOverride(VisualProps.Identity);
                finishing.Remove(t.Id); Reflow(); Invalidate();
            });
        });
    }
}

