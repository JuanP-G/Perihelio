using Perihelio.Core.Alarms;
using Perihelio.Core.Audio;
using Perihelio.Core.Hardware;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;

namespace Perihelio.UI.ViewModels;

/// <summary>Lo que se oye cuando salta una alarma: su tono, o su emisora mientras de verdad suene.</summary>
public sealed class AlarmRinger(TimeProvider time, IClockHardware hardware, IRadio radio, Preferences preferences)
{
    /// <summary>Si en este tiempo la radio no suena, suena el tono: quien duerme no puede esperar a internet.</summary>
    public static readonly TimeSpan RadioLimit = TimeSpan.FromSeconds(12);

    private Alarm? _alarm;
    private bool _isRinging;
    private Station? _station;
    private long _startedAt;
    private long _lastHeard;

    /// <summary>Lo que se está oyendo, para enseñarlo. Vacío si es un tono.</summary>
    public string Source => !_isRinging ? "" : _station?.Name ?? (_alarm?.Station is { } wanted ? $"{wanted} no conecta" : "");

    public void Start(Alarm? alarm)
    {
        if (_isRinging && alarm == _alarm)
        {
            return;
        }

        (_isRinging, _alarm) = (true, alarm);
        _startedAt = _lastHeard = time.GetTimestamp();
        if (Station.Find(alarm?.Station) is { } station)
        {
            hardware.StopAlarm();
            _station = station;
            radio.Volume = preferences.Current.AlarmVolume * AlarmSound.Rise(0);
            radio.Play(station);
        }
        else
        {
            _station = null;
            PlayTone();
        }
    }

    public void Tick()
    {
        if (_station is null)
        {
            return;
        }

        if (radio.State == RadioState.Playing)
        {
            _lastHeard = time.GetTimestamp();
            radio.Volume = preferences.Current.AlarmVolume * AlarmSound.Rise(time.GetElapsedTime(_startedAt).TotalSeconds);
        }
        else if (radio.State != RadioState.Connecting || time.GetElapsedTime(_lastHeard) >= RadioLimit)
        {
            // Lo primero: parar la radio avisa de que ha cambiado, y se volvería a entrar aquí.
            _station = null;
            radio.Stop();
            PlayTone();
        }
    }

    public void Stop()
    {
        if (!_isRinging)
        {
            return;
        }

        _isRinging = false;
        if (_station is not null)
        {
            _station = null;
            radio.Stop();
        }

        radio.Volume = preferences.Current.Volume;
        hardware.StopAlarm();
    }

    private void PlayTone() => hardware.StartAlarm(AlarmTone.Find(_alarm?.Tone), preferences.Current.AlarmVolume);
}
