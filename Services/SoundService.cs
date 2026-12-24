using System.Media;

namespace Catty.Services;

public sealed class SoundService
{
    private readonly SettingsService _settings;

    public SoundService(SettingsService settings)
    {
        _settings = settings;
    }

    public void PlayWarning()
    {
        if (!_settings.Current.SoundEnabled) return;
        try { SystemSounds.Exclamation.Play(); } catch { }
    }

    public void PlaySwat()
    {
        if (!_settings.Current.SoundEnabled) return;
        try { SystemSounds.Asterisk.Play(); } catch { }
    }

    public void PlayTimerDone()
    {
        if (!_settings.Current.SoundEnabled) return;
        try { SystemSounds.Beep.Play(); } catch { }
    }
}
