using Avalonia.Interactivity;
using LemmaPlusPlus.Desktop.Formulas;
using LemmaPlusPlus.Desktop.ViewModels;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class DrawingView
{
    private bool _inlineFormula;
    private (int Start, int End) _insertRange;

    private void InitializeFormulas()
    {
        BrowseFormulas.Click += (_, _) =>
        {
            if (DataContext is DrawingViewModel model)
                OpenFormulas(model, inline: true);
        };
        Catalog.CancelRequested += () => ReturnFromLibrary();
        Catalog.InsertRequested += (entry, edit) =>
        {
            if (DataContext is not DrawingViewModel model)
                return;
            if (_inlineFormula)
            {
                ReturnFromLibrary();
                AddMath(entry.Source);
            }
            else if (edit)
            {
                OpenLabel(model);
                LabelInput.Text = entry.Label;
                LabelInput.SelectAll();
            }
            else
            {
                SetOverlay(null);
                Insert(model, [StampFactory.CreateText(entry.Label, default, LabelSize.Value, model.SelectedColor)]);
            }
        };
    }

    private void OpenFormulas(DrawingViewModel model, bool inline = false)
    {
        FinishStroke();
        _inlineFormula = inline;
        _insertRange = (LabelInput.SelectionStart, LabelInput.SelectionEnd);
        SetOverlay(FormulaOverlay);
        Catalog.Begin(model.Preferences, inline);
    }

    private void ReturnFromLibrary()
    {
        if (!_inlineFormula)
        {
            SetOverlay(null);
            return;
        }
        SetOverlay(LabelOverlay);
        UpdateLayout();
        LabelInput.Focus();
        LabelInput.SelectionStart = _insertRange.Start;
        LabelInput.SelectionEnd = _insertRange.End;
    }

    private void Snippet_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Avalonia.Controls.Button button)
            return;
        AddMath(button.Tag switch
        {
            "0" => @"\frac{a}{b}",
            "1" => @"\sqrt{x}",
            "2" => "x^{2}",
            _ => "x_{1}"
        });
    }

    private void AddMath(string math)
    {
        string text = LabelInput.Text ?? "";
        int start = Math.Min(LabelInput.SelectionStart, LabelInput.SelectionEnd);
        int end = Math.Max(LabelInput.SelectionStart, LabelInput.SelectionEnd);
        // Delimiters pair within one line. Preserve either delimiter outside the selection.
        bool insideLeft = text[..start].Split('\n')[^1].Count(c => c == '$') % 2 == 1;
        bool insideRight = text[end..].Split('\n')[0].Count(c => c == '$') % 2 == 1;
        string snippet = (insideLeft ? "" : "$") + math + (insideRight ? "" : "$");
        if (text.Length - (end - start) + snippet.Length > LabelInput.MaxLength)
        {
            MathHint.Text = "Not enough space. Shorten this label before inserting.";
            return;
        }
        LabelInput.Focus();
        LabelInput.SelectedText = snippet;
        LabelInput.SelectionStart = LabelInput.SelectionEnd = LabelInput.CaretIndex = start + snippet.Length;
    }

    private void RefreshPreview()
    {
        MathHint.Text = Preview.ShowText(LabelInput.Text, LabelSize.Value)
            ? "Use $…$ for inline math. Preview"
            : "Incomplete or unsupported math will appear as typed.";
    }
}
