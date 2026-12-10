using System.Windows.Controls;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using Toolkit.Core;

namespace Toolkit.App.Tools.Regex;

public partial class RegexView : UserControl
{
    private readonly RegexViewModel _model;
    private readonly MatchColorizer _colorizer = new();

    public RegexView(RegexViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
        SubjectEditor.TextArea.TextView.LineTransformers.Add(_colorizer);
        SubjectEditor.TextChanged += SubjectEditor_TextChanged;
        _model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(RegexViewModel.Matches))
                ApplyHighlights();
        };
        ApplyHighlights();
    }

    private void SubjectEditor_TextChanged(object? sender, EventArgs e)
    {
        _model.Subject = SubjectEditor.Text;
    }

    private void ApplyHighlights()
    {
        try
        {
            _colorizer.Matches = _model.Matches;
            SubjectEditor.TextArea.TextView.Redraw();
        }
        catch (Exception ex)
        {
            _colorizer.Matches = [];
            _model.Status = ex.Message;
        }
    }

    private sealed class MatchColorizer : DocumentColorizingTransformer
    {
        public IReadOnlyList<RegexMatch> Matches { get; set; } = [];

        protected override void ColorizeLine(DocumentLine line)
        {
            foreach (var match in Matches)
            {
                if (match.Length <= 0)
                    continue;
                var start = Math.Max(match.Index, line.Offset);
                var end = Math.Min(match.Index + match.Length, line.EndOffset);
                if (start >= end)
                    continue;
                ChangeLinePart(start, end, element => element.TextRunProperties.SetBackgroundBrush(Brushes.Yellow));
            }
        }
    }
}
