using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Escena.Model;

namespace Escena;

/// <summary>
/// Editar directament a la llista de cues: doble clic a #, Nom, Pre, Post, Després, Tecla o Notes obre un camp just a
/// sobre de la cel·la (Retorn desa, Esc cancel·la; a Notes, Ctrl+Retorn desa i Retorn fa salt de línia). «Després» és un
/// desplegable i «Tecla» espera la tecla. En mode funció no s'edita res (el doble clic posa la cue en espera, com sempre).
/// </summary>
public partial class MainWindow
{
    /// <summary>Camps de la llista que es poden editar al lloc (pel camí de la columna).</summary>
    private static readonly HashSet<string> InlineFields = new() { "Number", "Name", "PreWait", "PostWait", "NextActionText", "Hotkey", "Notes" };

    private Popup? _inlinePopup;

    /// <summary>Doble clic a la llista: si és una cel·la editable, obre l'editor i retorna cert.</summary>
    private bool TryStartInlineEdit(MouseButtonEventArgs e)
    {
        if (_show.IsShowMode) return false;
        var cell = FindAncestor<DataGridCell>(e.OriginalSource as DependencyObject);
        if (cell?.DataContext is not Cue cue || cell.Column is null) return false;
        // Al triangle de plegar i a la icona del nom no s'edita.
        if (e.OriginalSource is FrameworkElement { Name: "Toggle" }) return false;
        string field = cell.Column.SortMemberPath ?? "";
        if (!InlineFields.Contains(field)) return false;
        if (field == "Hotkey")
        {
            StartHotkeyCapture(cell, cue);
            return true;
        }
        OpenInlineEditor(cell, cue, field);
        return true;
    }

    private Cue? _hotkeyTarget;
    private Popup? _hotkeyHint;

    /// <summary>
    /// Tecla directa: Escena queda esperant la propera tecla (el focus no es mou, així les tecles arriben segur) i
    /// sobre la cel·la surt «Prem una tecla…». Supr la treu i Esc cancel·la. Canviar de cue també cancel·la.
    /// </summary>
    private void StartHotkeyCapture(DataGridCell cell, Cue cue)
    {
        EndHotkeyCapture();
        _show.SelectedCue = cue;
        _hotkeyTarget = cue;
        _hotkeyHint = new Popup
        {
            PlacementTarget = cell, Placement = PlacementMode.Relative, StaysOpen = true, IsHitTestVisible = false,
            Child = new Border
            {
                Background = Ui.Brush("AccentBrush"), Padding = new Thickness(6, 2, 6, 2),
                Child = new TextBlock { Text = L.T("Prem una tecla… (Esc cancel·la)"), Foreground = System.Windows.Media.Brushes.White },
            },
        };
        _hotkeyHint.IsOpen = true;
        _show.Status = $"{cue.DisplayName}: " + L.T("prem la tecla o combinació (F1, Ctrl+1…). Supr la treu, Esc cancel·la.");
        FocusCues();
    }

    private void EndHotkeyCapture()
    {
        _hotkeyTarget = null;
        if (_hotkeyHint != null) _hotkeyHint.IsOpen = false;
        _hotkeyHint = null;
    }

    private void OpenInlineEditor(DataGridCell cell, Cue cue, string field)
    {
        CloseInlineEditor(commit: false);
        _show.SelectedCue = cue;
        bool cancelled = false, done = false;
        Action commit = () => { };
        FrameworkElement editor;
        double width = cell.ActualWidth;

        void Finish(bool save)
        {
            if (done) return;
            done = true;
            if (save && !cancelled) commit();
            if (_inlinePopup != null) _inlinePopup.IsOpen = false;
            _inlinePopup = null;
            FocusCues();
        }

        switch (field)
        {
            case "NextActionText":
            {
                var combo = new ComboBox
                {
                    ItemsSource = Options.NextActions, DisplayMemberPath = "Label", SelectedValuePath = "Value",
                    SelectedValue = cue.NextAction, Tag = "inline",
                };
                combo.SelectionChanged += (_, _) =>
                {
                    if (combo.SelectedValue is NextAction a && a != cue.NextAction) cue.NextAction = a;
                };
                combo.DropDownClosed += (_, _) => Finish(save: true);
                combo.Loaded += (_, _) => { combo.Focus(); combo.IsDropDownOpen = true; };
                editor = combo;
                width = Math.Max(width, 360);
                break;
            }
            default:
            {
                bool notes = field == "Notes";
                var box = new TextBox
                {
                    Text = field switch
                    {
                        "Number" => cue.Number,
                        "Name" => cue.Name,
                        "PreWait" => Seconds(cue.PreWait),
                        "PostWait" => Seconds(cue.PostWait),
                        _ => cue.Notes,
                    },
                    Tag = "inline",
                    AcceptsReturn = notes,
                    TextWrapping = notes ? TextWrapping.Wrap : TextWrapping.NoWrap,
                    MinHeight = notes ? 70 : cell.ActualHeight,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    ToolTip = notes ? L.T("Ctrl+Retorn desa · Esc cancel·la") : L.T("Retorn desa · Esc cancel·la"),
                };
                commit = () => ApplyInlineText(cue, field, box.Text);
                box.PreviewKeyDown += (_, e) =>
                {
                    if (e.Key == Key.Escape) { cancelled = true; e.Handled = true; Finish(save: false); }
                    else if (e.Key == Key.Enter && (!notes || Keyboard.Modifiers.HasFlag(ModifierKeys.Control))) { e.Handled = true; Finish(save: true); }
                    else if (e.Key == Key.Tab) { e.Handled = true; Finish(save: true); }
                };
                box.Loaded += (_, _) => { box.Focus(); Keyboard.Focus(box); box.SelectAll(); };
                editor = box;
                width = field switch { "Notes" => Math.Max(width, 320), "Number" or "PreWait" or "PostWait" => Math.Max(width, 80), _ => width };
                break;
            }
        }

        editor.Width = width;
        _inlinePopup = new Popup
        {
            // El desplegable té la seva pròpia llista emergent: clicar-hi no ha de comptar com «clicar fora».
            // Es tanca sol quan es tria una opció o es clica fora de la llista (DropDownClosed).
            PlacementTarget = cell, Placement = PlacementMode.Relative, StaysOpen = field == "NextActionText",
            Child = editor, AllowsTransparency = false, Focusable = true,
        };
        // Clicar fora tanca l'editor: el que s'ha escrit es desa (com en sortir d'un camp de l'inspector).
        _inlinePopup.Closed += (_, _) => Finish(save: true);
        _inlinePopup.IsOpen = true;
    }

    private void CloseInlineEditor(bool commit)
    {
        if (_inlinePopup == null) return;
        var p = _inlinePopup;
        _inlinePopup = null;
        p.IsOpen = false;
    }

    private static string Seconds(double s) => s == 0 ? "0" : s.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Desa el text d'un camp editat a la llista. Els temps han de ser números de 0 o més (accepta coma o punt).</summary>
    private void ApplyInlineText(Cue cue, string field, string text)
    {
        switch (field)
        {
            case "Number":
                cue.Number = text.Trim();
                break;
            case "Name":
                if (text.Trim().Length > 0) cue.Name = text.Trim();
                break;
            case "PreWait":
            case "PostWait":
                if (string.IsNullOrWhiteSpace(text)) text = "0";
                if (!BulkField.TryParseNumber(text, out double s) || s < 0)
                {
                    _show.Status = L.T("Escriu un temps en segons (0 o més).");
                    return;
                }
                if (field == "PreWait") cue.PreWait = s; else cue.PostWait = s;
                break;
            case "Notes":
                cue.Notes = text;
                break;
        }
    }
}
