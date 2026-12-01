using Escena.Model;

namespace Escena;

/// <summary>
/// Saltar dins d'una cue que sona: un clic (o arrossegar) a la barra de progrés de la part de baix «EN CURS» o del
/// panell del mode funció porta el vídeo, l'àudio, la imatge o el text a aquell moment, sense tornar-la a començar
/// (les foses i el volum que té es mantenen).
/// </summary>
public sealed partial class ShowController
{
    /// <summary>Es pot saltar dins d'aquesta cue ara mateix? (de fitxer, sonant, amb durada coneguda; no micròfons).</summary>
    public bool CanSeek(Cue cue) =>
        cue is MediaCue media and not MicCue
        && media.State == CueState.Running
        && media.Duration > 0
        && _playbacks.ContainsKey(media);

    /// <summary>Porta la cue que sona a <paramref name="seconds"/> des del seu inici. Retorna si s'ha pogut.</summary>
    public bool SeekCue(Cue cue, double seconds)
    {
        if (!CanSeek(cue)) return false;
        var media = (MediaCue)cue;
        double target = Math.Clamp(seconds, 0, Math.Max(0, media.Duration - 0.05));
        if (!_playbacks[media].Seek(target)) return false;
        media.Elapsed = target;
        Log.AddEvent($"{media.DisplayName}: {L.T("salta a")} {TimeFormat.Format(target)}", "salt");
        Status = $"{media.DisplayName}: {L.T("salta a")} {TimeFormat.Format(target)}.";
        return true;
    }
}
