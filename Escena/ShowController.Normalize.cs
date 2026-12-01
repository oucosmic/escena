using Escena.Audio;

namespace Escena;

public sealed partial class ShowController
{
    /// <summary>
    /// Aplica el resultat d'igualar el volum (els volums nous de les cues que s'han pogut mesurar) i retorna el resum per
    /// a la barra d'estat. Es desfà amb Ctrl+Z com qualsevol canvi de propietats.
    /// </summary>
    public string ApplyNormalize(IReadOnlyList<NormalizeResult> plan, double targetDb)
    {
        foreach (var r in plan.Where(r => r.Error == null)) r.Cue.VolumeDb = r.NewVolumeDb;
        int ok = plan.Count(r => r.Error == null), limited = plan.Count(r => r.Error == null && r.Limited);
        var failed = plan.Where(r => r.Error != null).ToList();
        string msg = $"{L.T("Volum igualat a")} {ok} {L.T("cues")} ({targetDb:0.#} dB).";
        if (limited > 0) msg += $" {limited} {L.T("han quedat més baixes per no saturar.")}";
        if (failed.Count > 0) msg += $" {L.T("No s'han pogut mesurar:")} " + string.Join(", ", failed.Select(f => $"{f.Cue.DisplayName} ({f.Error})"));
        Status = msg;
        return msg;
    }
}
