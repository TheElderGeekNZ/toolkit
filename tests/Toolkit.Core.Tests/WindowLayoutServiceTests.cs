using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class WindowLayoutServiceTests
{
    [Fact]
    public void Normalize_name_trims_and_rejects_blank()
    {
        var trimmed = WindowLayoutService.NormalizeName("  Desk  ");
        var blank = WindowLayoutService.NormalizeName("   ");

        Assert.True(trimmed.Ok);
        Assert.Equal("Desk", trimmed.Value);
        Assert.False(blank.Ok);
        Assert.Equal("A layout name is required.", blank.Error);
    }

    [Fact]
    public void Save_appends_and_overwrites_ignoring_case()
    {
        var first = WindowLayoutService.Save([], "Desk", [Window("notepad", "A", 1, 2, 3, 4)]);
        var second = WindowLayoutService.Save(first, "desk", [Window("calc", "B", 5, 6, 7, 8)]);

        Assert.Single(second);
        Assert.Equal("desk", second[0].Name);
        Assert.Equal("calc", second[0].Windows[0].ProcessName);
        Assert.Equal("B", second[0].Windows[0].Title);
    }

    [Fact]
    public void Delete_removes_a_layout_ignoring_case()
    {
        var layouts = WindowLayoutService.Save([], "Desk", [Window("notepad", "A", 1, 2, 3, 4)]);
        var deleted = WindowLayoutService.Delete(layouts, "DESK");
        var missing = WindowLayoutService.Delete(layouts, "Other");

        Assert.Empty(deleted);
        Assert.Single(missing);
    }

    [Fact]
    public void Match_requires_process_and_exact_title_and_returns_the_first_duplicate()
    {
        var saved = Window("Notepad", "Notes", 0, 0, 10, 10);
        var open = new[]
        {
            Snapshot("notepad", "Notes", 1),
            Snapshot("notepad", "Notes", 2),
            Snapshot("notepad", "notes", 3)
        };

        var match = WindowLayoutService.Match(saved, open);
        var wrongTitle = WindowLayoutService.Match(Window("notepad", "notes", 0, 0, 10, 10), [Snapshot("notepad", "Notes", 1)]);
        var missing = WindowLayoutService.Match(saved, [Snapshot("calc", "Notes", 1)]);

        Assert.NotNull(match);
        Assert.Equal(1, match!.Left);
        Assert.Null(wrongTitle);
        Assert.Null(missing);
    }

    [Fact]
    public void Clamp_keeps_an_on_screen_rectangle_and_moves_an_off_screen_rectangle()
    {
        var screen = new ScreenRect(0, 0, 100, 100);
        var onScreen = WindowLayoutService.Clamp(new ScreenRect(10, 10, 20, 20), [screen]);
        var offScreen = WindowLayoutService.Clamp(new ScreenRect(400, 400, 20, 20), [screen]);
        var empty = WindowLayoutService.Clamp(new ScreenRect(400, 400, 20, 20), []);

        Assert.Equal(new ScreenRect(10, 10, 20, 20), onScreen);
        Assert.Equal(new ScreenRect(80, 80, 20, 20), offScreen);
        Assert.Equal(new ScreenRect(400, 400, 20, 20), empty);
    }

    private static SavedWindow Window(string process, string title, int left, int top, int width, int height) =>
        new()
        {
            ProcessName = process,
            Title = title,
            Left = left,
            Top = top,
            Width = width,
            Height = height
        };

    private static WindowSnapshot Snapshot(string process, string title, int left) =>
        new(process, title, left, 0, 10, 10, false, false);
}