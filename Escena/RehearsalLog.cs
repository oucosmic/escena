using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Escena.Model;

namespace Escena;

/// <summary>Què és cada línia del registre.</summary>
public enum LogKind { Cue, Event, Note }

/// <summary>Una línia del registre d'assaig: una cue disparada, un fet de la passada (pausa, aturada…) o una nota.</summary>
public sealed class LogEntry
{
    public required DateTime Time { get; init; }
    public LogKind Kind { get; init; } = LogKind.Cue;
    public Guid CueId { get; init; }
    public string Number { get; init; } = "";
    /// <summary>Nom de la cue (o el text del fet o de la nota).</summary>
    public required string Name { get; init; }
    /// <summary>GO, auto, grup, botonera, tecla, des de… (o «passada», «nota»…).</summary>
    public required string Source { get; init; }
    /// <summary>Segons des de la cue anterior (buit a la primera i a les línies que no són cues).</summary>
    public double? SincePrevious { get; init; }
    /// <summary>Temps de passada (sense les pauses) quan ha passat; buit si no hi havia cap passada en marxa.</summary>
    public double? RunTime { get; init; }

    public string TimeText => Time.ToString("HH:mm:ss.f", CultureInfo.InvariantCulture);
    public string SincePreviousText => SincePrevious is { } s ? $"+{s:0.0} s" : "";
    public string RunTimeText => RunTime is { } r ? RehearsalLog.FormatRun(r) : "";
}

/// <summary>Una nota presa durant l'assaig (tecla N), lligada a una cue i al moment de la passada.</summary>
public sealed class RehearsalNote : INotifyPropertyChanged
{
    private bool _done;
    public required DateTime Time { get; init; }
    public double? RunTime { get; init; }
    public Guid? CueId { get; init; }
    public string CueLabel { get; init; } = "";
    public required string Text { get; init; }
    /// <summary>Ja s'ha resolt (es pot marcar a la llista de notes).</summary>
    public bool Done { get => _done; set { if (_done == value) return; _done = value; OnPropertyChanged(); } }

    public string TimeText => Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    public string RunTimeText => RunTime is { } r ? RehearsalLog.FormatRun(r) : "";

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// Registre de quan es dispara cada cue, per ajustar les esperes amb dades reals.
/// Les cues també es desen a %APPDATA%\Escena\registre\AAAA-MM-DD.csv. Mentre hi ha una passada en marxa,
/// tot (cues, pauses, aturades i notes) s'afegeix també al fitxer de la passada (<see cref="RunFile"/>).
/// </summary>
public sealed class RehearsalLog
{
    public const string RunHeader = "temps_passada;hora;tipus;numero;nom;origen;segons_des_de_l_anterior";

    public ObservableCollection<LogEntry> Entries { get; } = new();

    /// <summary>Notes d'assaig preses amb la tecla N.</summary>
    public ObservableCollection<RehearsalNote> Notes { get; } = new();

    /// <summary>Desa cada entrada al fitxer del dia (les proves automàtiques ho desactiven).</summary>
    public static bool SaveToDisk { get; set; } = true;

    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Escena", "registre");

    /// <summary>Temps de la passada en marxa (null si no n'hi ha cap).</summary>
    public Func<double?> RunTime { get; set; } = () => null;

    /// <summary>Fitxer CSV de la passada en marxa (null si no n'hi ha cap).</summary>
    public string? RunFile { get; set; }

    /// <summary>0:12:34 (o 1:02:03 si passa d'una hora).</summary>
    public static string FormatRun(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Floor(seconds)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }

    public void Add(Cue cue, string source)
    {
        var now = DateTime.Now;
        var previous = Entries.LastOrDefault(e => e.Kind == LogKind.Cue);
        var entry = new LogEntry
        {
            Time = now, CueId = cue.Id, Number = cue.Number, Name = cue.Name, Source = source,
            SincePrevious = previous != null ? (now - previous.Time).TotalSeconds : null,
            RunTime = RunTime(),
        };
        Append(entry);
        if (!SaveToDisk) return;
        try
        {
            Directory.CreateDirectory(Folder);
            string file = Path.Combine(Folder, now.ToString("yyyy-MM-dd") + ".csv");
            bool header = !File.Exists(file);
            using var w = new StreamWriter(file, append: true, System.Text.Encoding.UTF8);
            if (header) w.WriteLine("hora;numero;nom;origen;segons_des_de_l_anterior");
            w.WriteLine(ToDailyCsv(entry));
        }
        catch { /* el registre no ha de molestar mai l'espectacle */ }
    }

    /// <summary>Un fet de la passada: comença, pausa, continua, acaba, s'atura tot, pànic…</summary>
    public void AddEvent(string text, string source = "passada") =>
        Append(new LogEntry { Time = DateTime.Now, Kind = LogKind.Event, Name = text, Source = source, RunTime = RunTime() });

    /// <summary>Apunta una nota d'assaig, lligada a la cue que s'indica (o a cap).</summary>
    public RehearsalNote AddNote(string text, Cue? cue)
    {
        var now = DateTime.Now;
        var note = new RehearsalNote
        {
            Time = now, RunTime = RunTime(), CueId = cue?.Id, CueLabel = cue?.DisplayName ?? "", Text = text.Trim(),
        };
        Notes.Add(note);
        Append(new LogEntry
        {
            Time = now, Kind = LogKind.Note, CueId = cue?.Id ?? Guid.Empty, Number = cue?.Number ?? "",
            Name = note.Text, Source = "nota", RunTime = note.RunTime,
        });
        return note;
    }

    private void Append(LogEntry entry)
    {
        Entries.Add(entry);
        if (Entries.Count > 5000) Entries.RemoveAt(0);
        if (RunFile == null || !SaveToDisk) return;
        try
        {
            bool header = !File.Exists(RunFile);
            using var w = new StreamWriter(RunFile, append: true, System.Text.Encoding.UTF8);
            if (header) w.WriteLine(RunHeader);
            w.WriteLine(ToRunCsv(entry));
        }
        catch { /* el registre no ha de molestar mai l'espectacle */ }
    }

    public void Clear()
    {
        Entries.Clear();
        Notes.Clear();
    }

    public static string KindName(LogKind kind) => kind switch { LogKind.Event => "fet", LogKind.Note => "nota", _ => "cue" };

    private static string ToDailyCsv(LogEntry e) =>
        string.Join(";", e.TimeText, Quote(e.Number), Quote(e.Name), e.Source,
            e.SincePrevious?.ToString("0.00", CultureInfo.InvariantCulture) ?? "");

    public static string ToRunCsv(LogEntry e) =>
        string.Join(";", e.RunTimeText, e.TimeText, KindName(e.Kind), Quote(e.Number), Quote(e.Name), e.Source,
            e.SincePrevious?.ToString("0.00", CultureInfo.InvariantCulture) ?? "");

    private static string Quote(string s) =>
        s.Contains(';') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    public void Export(string path)
    {
        using var w = new StreamWriter(path, append: false, System.Text.Encoding.UTF8);
        w.WriteLine(RunHeader);
        foreach (var e in Entries) w.WriteLine(ToRunCsv(e));
    }
}
