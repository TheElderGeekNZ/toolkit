using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Regex;

public sealed class RegexViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private string _pattern;
    private string _subject = "";
    private bool _ignoreCase;
    private bool _multiline;
    private bool _singleline;
    private IReadOnlyList<RegexMatch> _matches = [];

    public RegexViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _pattern = settings.LastRegexPattern;
        _ignoreCase = settings.RegexIgnoreCase;
        _multiline = settings.RegexMultiline;
        _singleline = settings.RegexSingleline;
    }

    public string Pattern
    {
        get => _pattern;
        set
        {
            if (Set(ref _pattern, value))
                Retest();
        }
    }

    public string Subject
    {
        get => _subject;
        set
        {
            if (Set(ref _subject, value))
                Retest();
        }
    }

    public bool IgnoreCase
    {
        get => _ignoreCase;
        set
        {
            if (Set(ref _ignoreCase, value))
                Retest();
        }
    }

    public bool Multiline
    {
        get => _multiline;
        set
        {
            if (Set(ref _multiline, value))
                Retest();
        }
    }

    public bool Singleline
    {
        get => _singleline;
        set
        {
            if (Set(ref _singleline, value))
                Retest();
        }
    }

    public IReadOnlyList<RegexMatch> Matches
    {
        get => _matches;
        private set => Set(ref _matches, value);
    }

    private void Retest()
    {
        var result = RegexService.Test(Pattern, Subject, IgnoreCase, Multiline, Singleline);
        if (!result.Ok)
        {
            Matches = [];
            Status = result.Error!;
            return;
        }

        var matches = result.Value!.Matches;
        Status = matches.Count switch
        {
            0 => "No matches.",
            1 => "1 match.",
            _ => $"{matches.Count} matches."
        };
        _store.Current.LastRegexPattern = Pattern.Trim();
        _store.Current.RegexIgnoreCase = IgnoreCase;
        _store.Current.RegexMultiline = Multiline;
        _store.Current.RegexSingleline = Singleline;
        if (!_store.Save())
            Status = "Settings could not be saved.";
        Matches = matches;
    }
}
