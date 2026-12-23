namespace Toolkit.Core;

public static class WindowLayoutService
{
    public static CoreResult<string> NormalizeName(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
            return CoreResult<string>.Fail("A layout name is required.");
        return CoreResult<string>.Success(trimmed);
    }

    public static IReadOnlyList<WindowLayout> Save(
        IReadOnlyList<WindowLayout> layouts,
        string name,
        IReadOnlyList<SavedWindow> windows)
    {
        var stored = name.Trim();
        var next = new List<WindowLayout>();
        var replaced = false;
        foreach (var layout in layouts)
        {
            if (!replaced && string.Equals(layout.Name, stored, StringComparison.OrdinalIgnoreCase))
            {
                next.Add(Copy(stored, windows));
                replaced = true;
            }
            else
            {
                next.Add(Copy(layout.Name, layout.Windows));
            }
        }

        if (!replaced)
            next.Add(Copy(stored, windows));
        return next;
    }

    public static IReadOnlyList<WindowLayout> Delete(IReadOnlyList<WindowLayout> layouts, string name)
    {
        var next = new List<WindowLayout>();
        foreach (var layout in layouts)
        {
            if (!string.Equals(layout.Name, name, StringComparison.OrdinalIgnoreCase))
                next.Add(Copy(layout.Name, layout.Windows));
        }

        return next;
    }

    public static WindowSnapshot? Match(SavedWindow saved, IReadOnlyList<WindowSnapshot> open)
    {
        foreach (var window in open)
        {
            if (string.Equals(window.ProcessName, saved.ProcessName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(window.Title, saved.Title, StringComparison.Ordinal))
                return window;
        }

        return null;
    }

    public static ScreenRect Clamp(ScreenRect window, IReadOnlyList<ScreenRect> screens)
    {
        var width = window.Width < 1 ? 1 : window.Width;
        var height = window.Height < 1 ? 1 : window.Height;
        var current = new ScreenRect(window.Left, window.Top, width, height);
        if (screens.Count == 0)
            return current;

        foreach (var screen in screens)
        {
            if (Intersects(current, screen))
                return current;
        }

        var nearest = screens[0];
        var best = Distance(current, nearest);
        for (var i = 1; i < screens.Count; i++)
        {
            var distance = Distance(current, screens[i]);
            if (distance < best)
            {
                best = distance;
                nearest = screens[i];
            }
        }

        var left = current.Left;
        var top = current.Top;
        if (width > nearest.Width)
            left = nearest.Left;
        else
        {
            if (left < nearest.Left)
                left = nearest.Left;
            if (left + width > nearest.Left + nearest.Width)
                left = nearest.Left + nearest.Width - width;
        }

        if (height > nearest.Height)
            top = nearest.Top;
        else
        {
            if (top < nearest.Top)
                top = nearest.Top;
            if (top + height > nearest.Top + nearest.Height)
                top = nearest.Top + nearest.Height - height;
        }

        return new ScreenRect(left, top, width, height);
    }

    private static bool Intersects(ScreenRect window, ScreenRect screen) =>
        window.Left < screen.Left + screen.Width &&
        window.Left + window.Width > screen.Left &&
        window.Top < screen.Top + screen.Height &&
        window.Top + window.Height > screen.Top;

    private static long Distance(ScreenRect window, ScreenRect screen)
    {
        var windowX = window.Left + window.Width / 2;
        var windowY = window.Top + window.Height / 2;
        var screenX = screen.Left + screen.Width / 2;
        var screenY = screen.Top + screen.Height / 2;
        var dx = (long)windowX - screenX;
        var dy = (long)windowY - screenY;
        return dx * dx + dy * dy;
    }

    private static WindowLayout Copy(string name, IReadOnlyList<SavedWindow> windows)
    {
        var copy = new WindowLayout { Name = name };
        foreach (var window in windows)
        {
            copy.Windows.Add(new SavedWindow
            {
                ProcessName = window.ProcessName,
                Title = window.Title,
                Left = window.Left,
                Top = window.Top,
                Width = window.Width,
                Height = window.Height
            });
        }

        return copy;
    }
}