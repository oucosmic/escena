using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Escena.Audio;
using Escena.Model;

namespace Escena;

/// <summary>
/// «Iguala el volum de l'espectacle…»: tria quines cues d'àudio i vídeo (totes, les seleccionades o les que marquis a
/// la llista) i a quin nivell en dB, i Escena posa a cada una el volum que la deixa a aquell nivell sense saturar.
/// </summary>
public sealed class NormalizeWindow : Window
{
    /// <summary>Nivells proposats (el camp també accepta qualsevol valor entre -60 i 0).</summary>
    public static readonly (double Db, string Text)[] Presets =
    {
        (-23, "-23 dB · suau (com la tele)"),
        (-20, "-20 dB · còmode per a música i efectes"),
        (-16, "-16 dB · més fort"),
        (-14, "-14 dB · fort"),
    };

    /// <summary>L'últim nivell triat (durant la sessió): la propera vegada es proposa el mateix.</summary>
    public static double LastTarget { get; set; } = -20;

    private sealed class Row : INotifyPropertyChanged
    {
        private bool _checked;
        private string _result = "";
        public required PlayableCue Cue { get; init; }
        public bool Checked { get => _checked; set { _checked = value; On(); } }
        public string Label => Cue.DisplayName;
        public string Type => Cue.TypeName;
        public string Volume => $"{Cue.VolumeDb:0.0} dB";
        public string Result { get => _result; set { _result = value; On(); } }
        public void RefreshVolume() => On(nameof(Volume));
        public event PropertyChangedEventHandler? PropertyChanged;
        private void On([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }

    private readonly ShowController _show;
    private readonly ObservableCollection<Row> _rows = new();
    private readonly ComboBox _target = new() { IsEditable = true, Width = 300, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _status = new() { Foreground = Ui.Brush("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly Button _go;

    public NormalizeWindow(ShowController show, IEnumerable<Cue> selected)
    {
        _show = show;
        Ui.StyleWindow(this, "Iguala el volum", 640, 620);
        var root = new DockPanel { Margin = new Thickness(16) };

        var top = new StackPanel();
        top.Children.Add(Ui.Header("IGUALA EL VOLUM"));
        top.Children.Add(Ui.Note("Escena mesura cada fitxer (entre l'inici i el final de la cue, sense comptar els silencis) i posa a cada cue el volum que la deixa al nivell triat. Si una cue saturaria, es queda més baixa. Es pot desfer amb Ctrl+Z."));
        top.Children.Add(Ui.Label("Nivell (dB): tria'n un o escriu-lo"));
        foreach (var p in Presets) _target.Items.Add(L.T(p.Text));
        _target.Text = FormatTarget(LastTarget);
        top.Children.Add(_target);
        top.Children.Add(Ui.Label("Cues"));
        var pick = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        pick.Children.Add(SmallButton("Totes", (_, _) => SetAll(_ => true)));
        pick.Children.Add(SmallButton("Cap", (_, _) => SetAll(_ => false)));
        var selectedSet = new HashSet<Cue>(selected);
        pick.Children.Add(SmallButton("Les seleccionades", (_, _) => SetAll(r => selectedSet.Contains(r.Cue))));
        top.Children.Add(pick);
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var bottom = new StackPanel();
        bottom.Children.Add(_status);
        _go = Ui.Button("Iguala", Normalize, 110);
        bottom.Children.Add(Ui.Buttons(_go, Ui.Button("Tanca", (_, _) => Close(), 90)));
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);

        // Totes les cues d'àudio i vídeo amb fitxer, en l'ordre de la llista. Marcades: les seleccionades (si n'hi ha
        // més d'una d'àudio o vídeo) o, si no, totes.
        var playable = show.Cues.OfType<PlayableCue>().Where(c => c is AudioCue or VideoCue && !string.IsNullOrWhiteSpace(c.FilePath)).ToList();
        bool useSelection = playable.Count(selectedSet.Contains) > 1;
        foreach (var c in playable) _rows.Add(new Row { Cue = c, Checked = !useSelection || selectedSet.Contains(c) });

        var grid = new DataGrid
        {
            AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, CanUserSortColumns = false,
            SelectionMode = DataGridSelectionMode.Single, RowHeight = 26, ItemsSource = _rows,
        };
        grid.Columns.Add(new DataGridCheckBoxColumn
        {
            Header = "", Width = 34,
            Binding = new Binding(nameof(Row.Checked)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged },
        });
        grid.Columns.Add(new DataGridTextColumn { Header = "Cue", Binding = new Binding(nameof(Row.Label)), IsReadOnly = true, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "Tipus", Binding = new Binding(nameof(Row.Type)), IsReadOnly = true, Width = 70 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Volum", Binding = new Binding(nameof(Row.Volume)), IsReadOnly = true, Width = 80 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Resultat", Binding = new Binding(nameof(Row.Result)), IsReadOnly = true, Width = 150 });
        root.Children.Add(grid);
        Content = root;

        if (_rows.Count == 0) _status.Text = L.T("L'espectacle no té cap cue d'àudio o vídeo amb fitxer.");
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && Keyboard.FocusedElement is not TextBox) { Close(); e.Handled = true; }
        };
    }

    private static Button SmallButton(string text, RoutedEventHandler click)
    {
        var b = Ui.Button(text, click);
        b.Padding = new Thickness(10, 2, 10, 2);
        b.Margin = new Thickness(0, 0, 6, 0);
        return b;
    }

    private void SetAll(Func<Row, bool> check)
    {
        foreach (var r in _rows) r.Checked = check(r);
    }

    private static string FormatTarget(double db) =>
        Presets.FirstOrDefault(p => Math.Abs(p.Db - db) < 0.01).Text is { } t ? L.T(t) : db.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Llegeix el nivell del camp: «-20», «-20 dB», «-20 dB · còmode…» o «-20,5».</summary>
    public static bool TryParseTarget(string text, out double db)
    {
        db = 0;
        var m = System.Text.RegularExpressions.Regex.Match(text ?? "", @"[-−]?\s*\d+(?:[.,]\d+)?");
        if (!m.Success) return false;
        string num = m.Value.Replace('−', '-').Replace(" ", "").Replace(',', '.');
        if (!double.TryParse(num, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out db)) return false;
        if (db > 0) db = -db; // «20» vol dir -20 dB
        return db >= -60 && db <= 0;
    }

    private async void Normalize(object sender, RoutedEventArgs e)
    {
        if (!TryParseTarget(_target.Text, out double target))
        {
            _status.Text = L.T("Escriu un nivell entre -60 i 0 dB.");
            return;
        }
        var chosen = _rows.Where(r => r.Checked).ToList();
        if (chosen.Count == 0)
        {
            _status.Text = L.T("Marca almenys una cue.");
            return;
        }
        LastTarget = target;
        _go.IsEnabled = false;
        foreach (var r in _rows) r.Result = r.Checked ? L.T("mesurant…") : "";
        _status.Text = L.T("Mesurant el volum dels fitxers…");
        var plan = await Task.Run(() => Loudness.Plan(chosen.Select(r => r.Cue).ToList(), target));
        var summary = _show.ApplyNormalize(plan, target);
        foreach (var r in chosen)
        {
            var res = plan.First(p => p.Cue == r.Cue);
            r.Result = res.Error != null ? "⚠ " + res.Error : res.Limited ? L.T("més baixa (no satura)") : "✓";
            r.RefreshVolume();
        }
        _status.Text = summary;
        _go.IsEnabled = true;
    }
}
