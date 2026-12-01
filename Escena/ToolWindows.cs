using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Escena.Model;
using Escena.Video;
using Microsoft.Win32;

namespace Escena;

/// <summary>«Comença des de…»: tria la cue i el temps dins d'aquella cue.</summary>
public sealed class StartFromWindow : Window
{
    private readonly ComboBox _cue = new() { DisplayMemberPath = nameof(Cue.DisplayName) };
    private readonly TextBox _time = new() { Text = "0:00", Width = 120, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly CheckBox _earlier = new() { Content = "Engega també les cues anteriors que encara sonarien (bucles, imatges fixes, micròfons)", IsChecked = true };

    public Cue? ChosenCue => _cue.SelectedItem as Cue;
    public double Seconds { get; private set; }
    public bool IncludeEarlier => _earlier.IsChecked == true;

    public StartFromWindow(ShowController show)
    {
        Ui.StyleWindow(this, "Comença des de…", 560);
        ResizeMode = ResizeMode.NoResize;
        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(Ui.Header("COMENÇA DES DE… (ASSAIG)"));
        root.Children.Add(Ui.Note("Posa l'espectacle com estaria un temps després del GO d'una cue: les cues encadenades que ja sonarien comencen a mitges, les foses ja fetes s'apliquen i queda en espera la cue que tocaria."));
        root.Children.Add(Ui.Label("Cue"));
        _cue.ItemsSource = show.Cues;
        _cue.SelectedItem = show.SelectedCue ?? show.StandbyCue ?? show.Cues.FirstOrDefault();
        root.Children.Add(_cue);
        root.Children.Add(Ui.Label("Temps des del GO d'aquesta cue (m:ss o segons)"));
        root.Children.Add(_time);
        root.Children.Add(_earlier);
        root.Children.Add(Ui.Buttons(Ui.Button("Comença", Ok, 110), Ui.Button("Cancel·la", (_, _) => DialogResult = false, 100)));
        Content = root;
        Loaded += (_, _) => { _time.Focus(); _time.SelectAll(); };
    }

    public static bool TryParseTime(string text, out double seconds)
    {
        text = text.Trim().Replace(',', '.');
        seconds = 0;
        var parts = text.Split(':');
        double total = 0;
        foreach (var p in parts)
        {
            if (!double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || v < 0) return false;
            total = total * 60 + v;
        }
        seconds = total;
        return parts.Length is >= 1 and <= 3;
    }

    private void Ok(object sender, RoutedEventArgs e)
    {
        if (ChosenCue == null) return;
        if (!TryParseTime(_time.Text, out double s))
        {
            MessageBox.Show(this, "Escriu el temps com 2:30 o 150.", "Escena");
            return;
        }
        Seconds = s;
        DialogResult = true;
    }
}

/// <summary>
/// Registre d'assaig: passades (comença, pausa, acaba, temps acumulat), cada cue disparada amb l'hora i el temps des
/// de l'anterior, els fets de la passada i les notes d'assaig (tecla N).
/// </summary>
public sealed class LogWindow : Window
{
    private readonly ShowController _show;
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single,
        CanUserSortColumns = false, RowHeight = 26,
    };
    private readonly DataGrid _notes = new()
    {
        AutoGenerateColumns = false, SelectionMode = DataGridSelectionMode.Single, CanUserAddRows = false,
        CanUserDeleteRows = false, CanUserSortColumns = false, RowHeight = 26,
    };
    private readonly TextBlock _status = new() { Foreground = Ui.Brush("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };

    public LogWindow(ShowController show)
    {
        _show = show;
        DataContext = show;
        Ui.StyleWindow(this, "Registre d'assaig", 860, 600);
        ShowInTaskbar = true;
        var root = new DockPanel { Margin = new Thickness(14) };
        var top = new StackPanel();
        top.Children.Add(Ui.Header("REGISTRE D'ASSAIG"));
        top.Children.Add(Ui.Note("Fes una passada per comptar-ne el temps (sense les pauses) i desar-la a la carpeta «Assajos» de l'espectacle. Amb la tecla N apuntes una nota lligada a la cue que sona. Per fer automàtic un GO que sempre ve al mateix temps, selecciona'l i prem «Encadena amb l'anterior»."));
        top.Children.Add(RunBar());
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var bottom = new StackPanel();
        bottom.Children.Add(_status);
        bottom.Children.Add(Ui.Buttons(
            Ui.Button("Exporta CSV…", Export),
            Ui.Button("Obre la carpeta", OpenFolder),
            Ui.Button("Buida", (_, _) => _show.Log.Clear()),
            Ui.Button("Tanca", (_, _) => Close(), 90)));
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);

        // Pestanya «Registre»: tot el que ha passat
        _grid.Columns.Add(new DataGridTextColumn { Header = "Passada", Binding = new Binding(nameof(LogEntry.RunTimeText)), Width = 80 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Hora", Binding = new Binding(nameof(LogEntry.TimeText)), Width = 90 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "#", Binding = new Binding(nameof(LogEntry.Number)), Width = 50 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Cue / fet / nota", Binding = new Binding(nameof(LogEntry.Name)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Com", Binding = new Binding(nameof(LogEntry.Source)), Width = 80 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Des de l'anterior", Binding = new Binding(nameof(LogEntry.SincePreviousText)), Width = 120 });
        _grid.RowStyle = KindStyle();
        _grid.ItemsSource = show.Log.Entries;
        var logPanel = new DockPanel();
        var logButtons = Ui.Buttons(Ui.Button("Encadena amb l'anterior", ApplyTiming));
        DockPanel.SetDock(logButtons, Dock.Bottom);
        logPanel.Children.Add(logButtons);
        logPanel.Children.Add(_grid);


        // Pestanya «Notes»: les notes d'assaig, per resoldre-les
        _notes.Columns.Add(new DataGridCheckBoxColumn
        {
            Header = "Feta", Width = 50,
            Binding = new Binding(nameof(RehearsalNote.Done)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged },
        });
        _notes.Columns.Add(new DataGridTextColumn { Header = "Passada", Binding = new Binding(nameof(RehearsalNote.RunTimeText)), Width = 80, IsReadOnly = true });
        _notes.Columns.Add(new DataGridTextColumn { Header = "Hora", Binding = new Binding(nameof(RehearsalNote.TimeText)), Width = 80, IsReadOnly = true });
        _notes.Columns.Add(new DataGridTextColumn { Header = "Cue", Binding = new Binding(nameof(RehearsalNote.CueLabel)), Width = 200, IsReadOnly = true });
        _notes.Columns.Add(new DataGridTextColumn
        {
            Header = "Nota", Binding = new Binding(nameof(RehearsalNote.Text)), IsReadOnly = true,
            Width = new DataGridLength(1, DataGridLengthUnitType.Star),
            ElementStyle = new Style(typeof(TextBlock)) { Setters = { new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap) } },
        });
        _notes.RowHeight = double.NaN;
        _notes.ItemsSource = show.Log.Notes;
        var notesPanel = new DockPanel();
        var noteButtons = Ui.Buttons(
            Ui.Button("Nota nova (N)", (_, _) => (Application.Current.MainWindow as MainWindow)?.TakeNote()),
            Ui.Button("Afegeix a les notes de la cue", CopyToCue),
            Ui.Button("Esborra la nota", DeleteNote));
        DockPanel.SetDock(noteButtons, Dock.Bottom);
        notesPanel.Children.Add(noteButtons);
        notesPanel.Children.Add(_notes);
        // Pestanyes com les de l'inspector: «Registre» i «Notes (n)»
        var tabStyle = (Style)Application.Current.FindResource("TabRadio");
        var logTab = new RadioButton { Content = L.T("Registre"), GroupName = "logtabs", Style = tabStyle, IsChecked = true, Height = 28 };
        var notesHeader = new TextBlock();
        notesHeader.SetBinding(TextBlock.TextProperty, new Binding("Log.Notes.Count") { StringFormat = L.T("Notes") + " ({0})" });
        var notesTab = new RadioButton { Content = notesHeader, GroupName = "logtabs", Style = tabStyle, Height = 28 };
        notesPanel.Visibility = Visibility.Collapsed;
        logTab.Checked += (_, _) => { logPanel.Visibility = Visibility.Visible; notesPanel.Visibility = Visibility.Collapsed; };
        notesTab.Checked += (_, _) => { logPanel.Visibility = Visibility.Collapsed; notesPanel.Visibility = Visibility.Visible; };
        var tabBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 6) };
        tabBar.Children.Add(logTab);
        tabBar.Children.Add(notesTab);
        DockPanel.SetDock(tabBar, Dock.Top);
        root.Children.Add(tabBar);
        var pages = new Grid();
        pages.Children.Add(logPanel);
        pages.Children.Add(notesPanel);

        show.Log.Entries.CollectionChanged += OnEntries;
        Closed += (_, _) => show.Log.Entries.CollectionChanged -= OnEntries;
        root.Children.Add(pages);
        Content = root;
        PreviewKeyDown += (_, e) =>
        {
            // Espai, Esc, N… continuen controlant l'espectacle encara que aquesta finestra tingui el focus.
            if (Keyboard.FocusedElement is not TextBox) (Application.Current.MainWindow as MainWindow)?.HandleShortcut(e);
        };
    }

    /// <summary>Barra de la passada: «Comença la passada» o el temps acumulat amb «Pausa» / «Continua» i «Acaba».</summary>
    private FrameworkElement RunBar()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        var start = Ui.Button("Comença la passada", (_, _) => _show.StartRun());
        start.SetBinding(VisibilityProperty, new Binding(nameof(ShowController.IsRunIdle)) { Converter = new BooleanToVisibilityConverter() });
        bar.Children.Add(start);

        var active = new StackPanel { Orientation = Orientation.Horizontal };
        active.SetBinding(VisibilityProperty, new Binding(nameof(ShowController.IsRunActive)) { Converter = new BooleanToVisibilityConverter() });
        var clock = new TextBlock { FontFamily = new FontFamily("Consolas"), FontSize = 26, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        clock.SetBinding(TextBlock.TextProperty, new Binding(nameof(ShowController.RunClock)));
        active.Children.Add(clock);
        var pause = Ui.Button("", (_, _) => _show.ToggleRunPause(), 100);
        pause.SetBinding(ContentProperty, new Binding(nameof(ShowController.RunPauseLabel)));
        active.Children.Add(pause);
        active.Children.Add(Ui.Button("Acaba la passada", (_, _) =>
        {
            if (MessageBox.Show(this, L.T("Vols acabar la passada? Es desarà el resum amb la durada i les notes."), "Escena",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                _show.EndRun();
        }));
        bar.Children.Add(active);

        var summary = new TextBlock { Foreground = Ui.Brush("MutedBrush"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        summary.SetBinding(TextBlock.TextProperty, new Binding(nameof(ShowController.RunSummary)));
        summary.SetBinding(VisibilityProperty, new Binding(nameof(ShowController.IsRunIdle)) { Converter = new BooleanToVisibilityConverter() });
        bar.Children.Add(summary);
        return bar;
    }

    /// <summary>Els fets de la passada en groc i les notes en blau, perquè es distingeixin de les cues.</summary>
    private static Style KindStyle()
    {
        var style = new Style(typeof(DataGridRow));
        style.Triggers.Add(new DataTrigger
        {
            Binding = new Binding(nameof(LogEntry.Kind)), Value = LogKind.Event,
            Setters = { new Setter(ForegroundProperty, new SolidColorBrush(Color.FromRgb(0xF0, 0xB4, 0x29))) },
        });
        style.Triggers.Add(new DataTrigger
        {
            Binding = new Binding(nameof(LogEntry.Kind)), Value = LogKind.Note,
            Setters = { new Setter(ForegroundProperty, new SolidColorBrush(Color.FromRgb(0x7F, 0xB8, 0xFF))) },
        });
        return style;
    }

    private void OnEntries(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (_show.Log.Entries.Count > 0) _grid.ScrollIntoView(_show.Log.Entries[^1]);
    }

    private void ApplyTiming(object sender, RoutedEventArgs e)
    {
        if (_grid.SelectedItem is not LogEntry entry)
        {
            _status.Text = L.T("Selecciona primer la cue que vols que es dispari sola.");
            return;
        }
        _status.Text = _show.ApplyLoggedTiming(entry);
    }

    private void CopyToCue(object sender, RoutedEventArgs e)
    {
        if (_notes.SelectedItem is not RehearsalNote note)
        {
            _status.Text = L.T("Selecciona primer una nota.");
            return;
        }
        if (_show.IsShowMode)
        {
            _status.Text = L.T("Mode funció: l'edició està bloquejada. F9 per tornar a editar.");
            return;
        }
        _status.Text = _show.CopyNoteToCue(note);
    }

    private void DeleteNote(object sender, RoutedEventArgs e)
    {
        if (_notes.SelectedItem is RehearsalNote note) _show.Log.Notes.Remove(note);
    }

    private void OpenFolder(object sender, RoutedEventArgs e)
    {
        string folder = Directory.Exists(_show.RunFolder) ? _show.RunFolder : RehearsalLog.Folder;
        Directory.CreateDirectory(folder);
        System.Diagnostics.Process.Start("explorer.exe", folder);
    }

    private void Export(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"registre-{DateTime.Now:yyyy-MM-dd-HHmm}.csv" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            _show.Log.Export(dialog.FileName);
            _status.Text = L.T("Exportat:") + " " + dialog.FileName;
        }
        catch (Exception ex) { _status.Text = L.T("No s'ha pogut exportar:") + " " + ex.Message; }
    }
}

/// <summary>Quadre de la tecla N: apunta una nota d'assaig. L'espectacle continua sonant mentre s'escriu.</summary>
public sealed class NoteWindow : Window
{
    private readonly TextBox _text = new() { AcceptsReturn = false, TextWrapping = TextWrapping.Wrap, MinHeight = 60, FontSize = 16 };

    public string NoteText => _text.Text.Trim();

    public NoteWindow(Cue? cue, string? runClock)
    {
        Ui.StyleWindow(this, "Nota d'assaig", 520);
        ResizeMode = ResizeMode.NoResize;
        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(Ui.Header("NOTA D'ASSAIG"));
        string where = cue != null ? L.T("Cue:") + " " + cue.DisplayName : L.T("Sense cue");
        if (runClock is { Length: > 0 }) where += " · " + L.T("passada") + " " + runClock;
        root.Children.Add(Ui.Note(where));
        root.Children.Add(_text);
        root.Children.Add(Ui.Note("Enter desa · Esc cancel·la · Maj+Esc és el pànic. Mentre escrius, l'espectacle continua sonant."));
        root.Children.Add(Ui.Buttons(Ui.Button("Desa", (_, _) => Save(), 100), Ui.Button("Cancel·la", (_, _) => DialogResult = false, 100)));
        Content = root;
        Loaded += (_, _) => _text.Focus();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { Save(); e.Handled = true; }
            else if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.Shift)
            {
                (Application.Current.MainWindow as MainWindow)?.HandleShortcut(e); // el pànic funciona sempre
                e.Handled = true;
            }
            else if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
        };
    }

    private void Save()
    {
        if (NoteText.Length == 0) { DialogResult = false; return; }
        DialogResult = true;
    }
}

/// <summary>
/// Vista de regidor: finestra simplificada amb lletra gran (cue en curs, temps que li queda, següent i notes).
/// F11 = pantalla completa · la tecla Pantalla canvia de monitor. Les altres tecles van a Escena (Espai = GO).
/// </summary>
public sealed class StageWindow : Window
{
    private int _monitorIndex = -1;
    private WindowState _restoreState;

    public StageWindow(ShowController show)
    {
        Ui.StyleWindow(this, "Escena — Regidor", 1000, 640);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        DataContext = show;
        Background = Brushes.Black;

        var root = new Grid { Margin = new Thickness(30) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new DockPanel();
        var clock = Big(nameof(ShowController.StageClock), 34, "#9BA0A8");
        DockPanel.SetDock(clock, Dock.Right);
        top.Children.Add(clock);
        var regidor = new TextBlock { Text = "REGIDOR", Foreground = Ui.Brush("MutedBrush"), FontSize = 20, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(regidor, Dock.Left);
        top.Children.Add(regidor);
        // Passada d'assaig en marxa: el temps acumulat, al mig (verd en marxa, groc en pausa)
        var run = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 2, 14, 2), HorizontalAlignment = HorizontalAlignment.Center };
        var runStyle = new Style(typeof(Border));
        runStyle.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(0x1E, 0x56, 0x31))));
        runStyle.Triggers.Add(new DataTrigger
        {
            Binding = new Binding(nameof(ShowController.IsRunPaused)), Value = true,
            Setters = { new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(0x5C, 0x4B, 0x12))) },
        });
        run.Style = runStyle;
        run.SetBinding(VisibilityProperty, new Binding(nameof(ShowController.IsRunActive)) { Converter = new BooleanToVisibilityConverter() });
        var runText = new StackPanel { Orientation = Orientation.Horizontal };
        runText.Children.Add(new TextBlock { Text = "PASSADA", Foreground = Brushes.White, FontSize = 18, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
        runText.Children.Add(Big(nameof(ShowController.RunClock), 34, "#FFFFFF", mono: true));
        run.Child = runText;
        top.Children.Add(run);
        root.Children.Add(top);

        var now = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        now.Children.Add(Caption("ARA"));
        now.Children.Add(Fit(Big(nameof(ShowController.StageCurrent), 80, "#FFFFFF")));
        now.Children.Add(Big(nameof(ShowController.StageRemaining), 90, "#7BE495", mono: true));
        Grid.SetRow(now, 1);
        root.Children.Add(now);

        var next = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        next.Children.Add(Caption("SEGÜENT (GO)"));
        var nextName = Big("StandbyCue.DisplayName", 64, "#F0B429");
        nextName.SetBinding(TextBlock.TextProperty, new Binding("StandbyCue.DisplayName") { FallbackValue = "— final de la llista —", TargetNullValue = "— final de la llista —" });
        next.Children.Add(Fit(nextName));
        var notes = Big("StandbyCue.Notes", 34, "#D8DCE2");
        notes.TextWrapping = TextWrapping.Wrap;
        next.Children.Add(notes);
        Grid.SetRow(next, 2);
        root.Children.Add(next);

        var hint = new TextBlock
        {
            Text = "Espai: GO · F11: pantalla completa · F10: canvia de pantalla · les altres tecles d'Escena funcionen igual",
            Foreground = Ui.Brush("MutedBrush"), FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center,
        };
        Grid.SetRow(hint, 3);
        root.Children.Add(hint);
        Content = root;

        PreviewKeyDown += OnKey;
    }

    private static TextBlock Caption(string text) =>
        new() { Text = text, Foreground = Ui.Brush("MutedBrush"), FontSize = 22, FontWeight = FontWeights.Bold };

    private static TextBlock Big(string path, double size, string color, bool mono = false)
    {
        var t = new TextBlock
        {
            FontSize = size, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),
        };
        if (mono) t.FontFamily = new FontFamily("Consolas");
        t.SetBinding(TextBlock.TextProperty, new Binding(path));
        return t;
    }

    /// <summary>Els noms llargs s'encongeixen en lloc de tallar-se.</summary>
    private static Viewbox Fit(TextBlock t)
    {
        t.TextTrimming = TextTrimming.None;
        return new Viewbox { Child = t, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left };
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.F11)
        {
            ToggleFullscreen();
            e.Handled = true;
        }
        else if (key == Key.F10)
        {
            NextMonitor();
            e.Handled = true;
        }
        else (Application.Current.MainWindow as MainWindow)?.HandleShortcut(e);
    }

    private void ToggleFullscreen()
    {
        if (WindowStyle == WindowStyle.None)
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            WindowState = _restoreState;
            Topmost = false;
        }
        else
        {
            _restoreState = WindowState;
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
        }
    }

    /// <summary>Mou la finestra a la pantalla següent (útil per posar-la al monitor del regidor).</summary>
    private void NextMonitor()
    {
        var monitors = Monitors.List();
        if (monitors.Count == 0) return;
        _monitorIndex = (_monitorIndex + 1) % monitors.Count;
        var m = monitors[_monitorIndex];
        bool full = WindowStyle == WindowStyle.None;
        WindowState = WindowState.Normal;
        var dpi = VisualTreeHelper.GetDpi(this);
        Left = m.Left / dpi.DpiScaleX + 40;
        Top = m.Top / dpi.DpiScaleY + 40;
        if (full) WindowState = WindowState.Maximized;
    }
}
