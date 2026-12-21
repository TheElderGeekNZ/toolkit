namespace Toolkit.Core;

public sealed class ClipboardCatalog
{
    public const int MaxTextLength = 32 * 1024;
    public const int MaxUnpinned = 50;

    private readonly List<ClipboardItem> _items = [];

    public ClipboardCatalog(IEnumerable<ClipboardItem>? pinned)
    {
        if (pinned is null)
            return;

        foreach (var item in pinned)
        {
            if (item is null)
                continue;
            var text = item.Text ?? "";
            if (text.Length == 0 || text.Length > MaxTextLength)
                continue;
            if (_items.Any(existing => existing.Text == text))
                continue;
            _items.Add(new ClipboardItem
            {
                Text = text,
                Pinned = true,
                CopiedAt = item.CopiedAt
            });
        }
    }

    public IReadOnlyList<ClipboardItem> Items => Search("");

    public void Add(string text, DateTimeOffset copiedAt)
    {
        if (text.Length == 0 || text.Length > MaxTextLength)
            return;

        var existing = _items.Find(item => item.Text == text);
        if (existing is not null)
        {
            existing.CopiedAt = copiedAt;
            return;
        }

        _items.Add(new ClipboardItem
        {
            Text = text,
            Pinned = false,
            CopiedAt = copiedAt
        });
        DropOldestUnpinned();
    }

    public IReadOnlyList<ClipboardItem> Search(string search)
    {
        IEnumerable<ClipboardItem> rows = _items;
        if (search.Length > 0)
            rows = rows.Where(item => item.Text.Contains(search, StringComparison.OrdinalIgnoreCase));

        return rows
            .OrderByDescending(item => item.Pinned)
            .ThenByDescending(item => item.CopiedAt)
            .ThenBy(item => item.Text, StringComparer.Ordinal)
            .ToList();
    }

    public CoreResult<bool> TogglePin(string text)
    {
        var item = _items.Find(row => row.Text == text);
        if (item is null)
            return CoreResult<bool>.Fail("Select an item.");

        item.Pinned = !item.Pinned;
        if (!item.Pinned)
            DropOldestUnpinned();
        return CoreResult<bool>.Success(true);
    }

    public CoreResult<bool> Delete(string text)
    {
        var removed = _items.RemoveAll(item => item.Text == text);
        if (removed == 0)
            return CoreResult<bool>.Fail("Select an item.");
        return CoreResult<bool>.Success(true);
    }

    public void ClearUnpinned() =>
        _items.RemoveAll(item => !item.Pinned);

    public IReadOnlyList<ClipboardItem> PinnedItems() =>
        Search("").Where(item => item.Pinned).ToList();

    private void DropOldestUnpinned()
    {
        while (_items.Count(item => !item.Pinned) > MaxUnpinned)
        {
            var oldest = _items
                .Where(item => !item.Pinned)
                .OrderBy(item => item.CopiedAt)
                .ThenByDescending(item => item.Text, StringComparer.Ordinal)
                .First();
            _items.Remove(oldest);
        }
    }
}
