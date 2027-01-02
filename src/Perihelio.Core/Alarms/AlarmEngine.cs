namespace Perihelio.Core.Alarms;

/// <summary>
/// Guarda las alarmas y decide cuándo suenan. No tiene temporizador propio: quien lo usa llama a
/// <see cref="Tick"/> cada segundo, así las pruebas controlan la hora.
/// </summary>
public sealed class AlarmEngine
{
    public static readonly TimeSpan SnoozeLength = TimeSpan.FromMinutes(9);

    /// <summary>
    /// Una alarma que se descubre más tarde que esto ya no suena. Pasa cuando el reloj, que no tiene
    /// batería, corrige la hora de golpe: no debe ponerse a sonar por algo de hace horas.
    /// </summary>
    public static readonly TimeSpan LateLimit = TimeSpan.FromMinutes(5);

    private readonly TimeProvider _time;
    private readonly IAlarmStore _store;
    private readonly List<Alarm> _alarms;
    private DateTimeOffset _lastTick;

    public AlarmEngine(TimeProvider time, IAlarmStore store)
    {
        _time = time;
        _store = store;
        _alarms = [.. store.Load()];
        _lastTick = time.GetUtcNow();
    }

    public event EventHandler? Changed;

    public IReadOnlyList<Alarm> Alarms => _alarms;

    public bool IsRinging { get; private set; }

    /// <summary>La que suena o está pospuesta. Sigue siendo ella aunque mientras se cambie o se borre.</summary>
    public Alarm? Current { get; private set; }

    public DateTimeOffset? SnoozedUntil { get; private set; }

    /// <summary>Lo próximo que va a sonar, contando una alarma pospuesta.</summary>
    public DateTimeOffset? NextRing
    {
        get
        {
            var next = AlarmSchedule.Next(_alarms, _time.GetUtcNow(), _time.LocalTimeZone);
            return next is null || SnoozedUntil < next ? SnoozedUntil ?? next : next;
        }
    }

    public void Tick()
    {
        var now = _time.GetUtcNow();
        var since = _lastTick;
        _lastTick = now;

        // La hora ha ido hacia atrás (se ha corregido): se empieza a contar desde aquí.
        if (now <= since)
        {
            return;
        }

        var ring = false;
        var alarmsChanged = false;

        for (var i = 0; i < _alarms.Count; i++)
        {
            // Se busca desde el límite de retraso, para que tras un salto largo cuente la hora más reciente.
            var from = now - since > LateLimit ? now - LateLimit : since;
            if (AlarmSchedule.Next(_alarms[i], from, _time.LocalTimeZone) is not { } due || due > now)
            {
                continue;
            }

            ring = true;
            Current = _alarms[i];
            if (_alarms[i].IsOneShot)
            {
                _alarms[i] = _alarms[i] with { Enabled = false };
                alarmsChanged = true;
            }
        }

        if (SnoozedUntil <= now)
        {
            ring = true;
        }

        if (alarmsChanged)
        {
            _store.Save(_alarms);
        }

        if (ring)
        {
            Ring();
        }
    }

    public void Ring()
    {
        SnoozedUntil = null;
        IsRinging = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Snooze()
    {
        if (!IsRinging)
        {
            return;
        }

        IsRinging = false;
        SnoozedUntil = _time.GetUtcNow() + SnoozeLength;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Apaga la alarma que suena o la que está pospuesta.</summary>
    public void Stop()
    {
        IsRinging = false;
        SnoozedUntil = null;
        Current = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Añade la alarma, o cambia la que tenga el mismo identificador.</summary>
    public void Save(Alarm alarm)
    {
        var index = _alarms.FindIndex(existing => existing.Id == alarm.Id);
        if (index < 0)
        {
            _alarms.Add(alarm);
        }
        else
        {
            _alarms[index] = alarm;
        }

        _alarms.Sort((a, b) => a.Time.CompareTo(b.Time));
        Persist();
    }

    public void Delete(Guid id)
    {
        if (_alarms.RemoveAll(alarm => alarm.Id == id) > 0)
        {
            Persist();
        }
    }

    private void Persist()
    {
        _store.Save(_alarms);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
