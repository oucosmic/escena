using System.Diagnostics;
using System.Globalization;
using System.Text;
using Escena.Model;

namespace Escena;

/// <summary>Estat de la passada d'assaig.</summary>
public enum RunState { Idle, Running, Paused }

/// <summary>
/// Passades d'assaig: «Comença», «Pausa» / «Continua» i «Acaba». El comptador acumula només el temps en marxa
/// (sense les pauses) i es veu a la barra, al mode funció i a la vista de regidor. Mentre dura, tot el que passa
/// (cues, pauses, aturades i notes) es desa a «Assajos\» al costat de l'espectacle; en acabar s'hi afegeix un resum
/// (.md) amb la durada i les notes.
/// </summary>
public sealed partial class ShowController
{
    private readonly Stopwatch _runWatch = new();
    private RunState _runState = RunState.Idle;
    private string _runClock = "", _runSummary = "";
    private DateTime _runStarted, _runPausedAt;
    private int _runPauses, _runNumber;
    private TimeSpan _runPausedTotal;
    private string? _runBasePath;

    public RunState RunState
    {
        get => _runState;
        private set
        {
            if (!Set(ref _runState, value)) return;
            OnPropertyChanged(nameof(IsRunActive));
            OnPropertyChanged(nameof(IsRunIdle));
            OnPropertyChanged(nameof(IsRunPaused));
            OnPropertyChanged(nameof(RunPauseLabel));
            OnPropertyChanged(nameof(RunPauseGlyph));
            UpdateRunClock();
        }
    }

    public bool IsRunActive => _runState != RunState.Idle;
    public bool IsRunIdle => _runState == RunState.Idle;
    public bool IsRunPaused => _runState == RunState.Paused;
    public string RunPauseLabel => _runState == RunState.Paused ? L.T("Continua") : L.T("Pausa");

    /// <summary>Icona del botó de pausa de la passada: ▶ (continua) si està en pausa, ⏸ si no.</summary>
    public string RunPauseGlyph => _runState == RunState.Paused ? "" : "";

    private string _runTime = "";

    /// <summary>Només el temps de la passada («0:12:34»), per a la barra de dalt (el color ja diu si està en pausa).</summary>
    public string RunTime { get => _runTime; private set => Set(ref _runTime, value); }

    /// <summary>Temps acumulat de la passada en marxa, sense les pauses (segons).</summary>
    public double RunElapsed => _runWatch.Elapsed.TotalSeconds;

    /// <summary>Text del comptador: «Passada 2 · 0:12:34» (amb «en pausa» si cal); buit si no n'hi ha cap.</summary>
    public string RunClock { get => _runClock; private set => Set(ref _runClock, value); }

    /// <summary>Resum de l'última passada acabada (per a la barra d'estat i el registre).</summary>
    public string RunSummary { get => _runSummary; private set => Set(ref _runSummary, value); }

    /// <summary>Fitxer CSV de la passada en marxa o de l'última (null si encara no n'hi ha hagut cap).</summary>
    public string? RunFile => _runBasePath == null ? null : _runBasePath + ".csv";

    /// <summary>Carpeta on es desen les passades: «Assajos» al costat del .show (o a la carpeta del registre si no s'ha desat).</summary>
    public string RunFolder => FilePath is { } p && Path.GetDirectoryName(p) is { Length: > 0 } dir
        ? Path.Combine(dir, "Assajos")
        : Path.Combine(RehearsalLog.Folder, "assajos");

    public void StartRun()
    {
        if (IsRunActive) return;
        _runWatch.Reset();
        _runStarted = DateTime.Now;
        _runPauses = 0;
        _runPausedTotal = TimeSpan.Zero;
        string showName = FilePath != null ? Path.GetFileNameWithoutExtension(FilePath) : L.T("sense desar");
        _runNumber = NextRunNumber();
        _runBasePath = null;
        if (RehearsalLog.SaveToDisk)
        {
            try
            {
                Directory.CreateDirectory(RunFolder);
                _runBasePath = Path.Combine(RunFolder, $"{_runStarted:yyyy-MM-dd HH.mm} {showName} · {L.T("passada")} {_runNumber}");
            }
            catch { /* sense carpeta, la passada continua (només a la memòria) */ }
        }
        Log.RunFile = RunFile;
        Log.RunTime = () => IsRunActive ? RunElapsed : null;
        _runWatch.Start();
        RunState = RunState.Running;
        Log.AddEvent(L.T("Comença la passada") + $" {_runNumber}");
        Status = L.T("Passada en marxa.") + (RunFile != null ? " " + L.T("Es desa a") + " " + RunFolder : "");
    }

    public void ToggleRunPause()
    {
        if (_runState == RunState.Running)
        {
            _runWatch.Stop();
            _runPausedAt = DateTime.Now;
            _runPauses++;
            RunState = RunState.Paused;
            Log.AddEvent(L.T("Passada en pausa"));
        }
        else if (_runState == RunState.Paused)
        {
            _runPausedTotal += DateTime.Now - _runPausedAt;
            Log.AddEvent(L.T("Continua la passada"));
            _runWatch.Start();
            RunState = RunState.Running;
        }
    }

    /// <summary>Acaba la passada: apunta la durada i escriu el resum amb les notes. Retorna el resum.</summary>
    public string EndRun()
    {
        if (!IsRunActive) return "";
        if (_runState == RunState.Paused) _runPausedTotal += DateTime.Now - _runPausedAt;
        _runWatch.Stop();
        double total = RunElapsed;
        Log.AddEvent(L.T("Acaba la passada") + $" {_runNumber} ({RehearsalLog.FormatRun(total)})");
        WriteRunSummary(total);
        Log.RunFile = null;
        Log.RunTime = () => null;
        RunState = RunState.Idle;
        RunSummary = $"{L.T("Passada")} {_runNumber}: {RehearsalLog.FormatRun(total)}"
                     + (_runPauses > 0 ? $" ({_runPauses} {L.T(_runPauses == 1 ? "pausa" : "pauses")}, {RehearsalLog.FormatRun(_runPausedTotal.TotalSeconds)})" : "");
        Status = RunSummary + (RunFile != null ? " · " + L.T("desada a") + " " + RunFolder : "");
        return RunSummary;
    }

    private void EndRunIfActive()
    {
        if (IsRunActive) EndRun();
    }

    /// <summary>Número de la passada: 1 + les que ja hi ha avui d'aquest espectacle a la carpeta.</summary>
    private int NextRunNumber()
    {
        try
        {
            if (!Directory.Exists(RunFolder)) return 1;
            string showName = FilePath != null ? Path.GetFileNameWithoutExtension(FilePath) : L.T("sense desar");
            return Directory.GetFiles(RunFolder, $"{DateTime.Now:yyyy-MM-dd} *{showName} · *.csv").Length + 1;
        }
        catch { return 1; }
    }

    private void UpdateRunClock()
    {
        RunTime = _runState == RunState.Idle ? "" : RehearsalLog.FormatRun(RunElapsed);
        RunClock = _runState switch
        {
            RunState.Idle => "",
            RunState.Paused => $"{RehearsalLog.FormatRun(RunElapsed)} · {L.T("en pausa")}",
            _ => RehearsalLog.FormatRun(RunElapsed),
        };
    }

    private void WriteRunSummary(double total)
    {
        if (_runBasePath == null) return;
        try
        {
            var end = DateTime.Now;
            var cues = Log.Entries.Where(e => e.Kind == LogKind.Cue && e.RunTime != null && e.Time >= _runStarted).ToList();
            var notes = Log.Notes.Where(n => n.Time >= _runStarted).ToList();
            var sb = new StringBuilder();
            string showName = FilePath != null ? Path.GetFileNameWithoutExtension(FilePath) : L.T("sense desar");
            sb.AppendLine($"# {showName} · {L.T("passada")} {_runNumber}");
            sb.AppendLine();
            sb.AppendLine($"- **{L.T("Data")}:** {_runStarted.ToString("dddd d/M/yyyy", CultureInfo.CurrentCulture)}, {_runStarted:HH:mm}–{end:HH:mm}");
            sb.AppendLine($"- **{L.T("Durada (sense pauses)")}:** {RehearsalLog.FormatRun(total)}");
            if (_runPauses > 0)
                sb.AppendLine($"- **{L.T("Temps en pausa")}:** {RehearsalLog.FormatRun(_runPausedTotal.TotalSeconds)} ({_runPauses} {L.T(_runPauses == 1 ? "pausa" : "pauses")})");
            sb.AppendLine($"- **{L.T("Cues disparades amb GO")}:** {cues.Count(e => e.Source == "GO")}");
            sb.AppendLine();
            sb.AppendLine($"## {L.T("Notes")}");
            sb.AppendLine();
            if (notes.Count == 0) sb.AppendLine(L.T("Cap nota."));
            foreach (var n in notes)
                sb.AppendLine($"- [{(n.Done ? "x" : " ")}] {n.RunTimeText} · {(n.CueLabel.Length > 0 ? n.CueLabel + " — " : "")}{n.Text}");
            sb.AppendLine();
            sb.AppendLine($"{L.T("Registre complet")}: `{Path.GetFileName(RunFile)}`");
            File.WriteAllText(_runBasePath + ".md", sb.ToString(), new UTF8Encoding(true));
        }
        catch { /* el resum no ha de molestar mai l'espectacle */ }
    }

    /// <summary>Apunta una nota d'assaig lligada a la cue que sona (l'última disparada) o, si no, a la cue en espera.</summary>
    public RehearsalNote? AddRehearsalNote(string text, Cue? cue)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var note = Log.AddNote(text, cue);
        Status = L.T("Nota apuntada") + (note.CueLabel.Length > 0 ? $" ({note.CueLabel})" : "") + ".";
        return note;
    }

    /// <summary>La cue a la qual s'apuntarà una nota ara mateix: l'última disparada (amb GO, tecla, botonera o encadenada; d'un grup, el grup), o la cue en espera.</summary>
    private Cue? _noteCue;

    public Cue? NoteTargetCue => _noteCue != null && Cues.Contains(_noteCue) ? _noteCue : StandbyCue;

    /// <summary>Afegeix el text de la nota a les notes de la seva cue (es desfà amb Ctrl+Z).</summary>
    public string CopyNoteToCue(RehearsalNote note)
    {
        var cue = note.CueId is { } id ? Cues.FirstOrDefault(c => c.Id == id) : null;
        if (cue == null) return L.T("Aquesta nota no té cap cue (o la cue ja no hi és).");
        string line = $"{L.T("Assaig")} {note.Time:d/M}: {note.Text}";
        cue.Notes = string.IsNullOrWhiteSpace(cue.Notes) ? line : cue.Notes.TrimEnd() + Environment.NewLine + line;
        note.Done = true;
        return L.T("Afegida a les notes de") + " " + cue.DisplayName + ".";
    }
}
