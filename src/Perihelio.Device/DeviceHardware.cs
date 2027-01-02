using System.Globalization;
using Perihelio.Core.Audio;
using Perihelio.Core.Hardware;

namespace Perihelio.Device;

/// <summary>
/// El sensor, el brillo y el sonido del reloj. Lo que falte no lo para: sin sensor no se ajusta el brillo solo,
/// y nada más.
/// </summary>
/// <param name="post">Lleva un aviso al hilo de la interfaz.</param>
public sealed class DeviceHardware : IClockHardware, IDisposable
{
    private const string LightValue = "in_illuminance_raw";

    /// <summary>El mismo sensor con el núcleo de Xiaomi, que no lo enseña como los demás.</summary>
    private const string OriginalLightValue = "als";

    private static readonly TimeSpan ReadEvery = TimeSpan.FromSeconds(1);

    /// <summary>Cada cuántas lecturas del sensor se mira si el reloj está en hora.</summary>
    private const int ClockEvery = 20;

    /// <summary>Cada cuántas lecturas se apuntan la luz y el brillo, si han cambiado.</summary>
    private const int NoteEvery = 10;

    /// <summary>Recién encendido, el sensor dice que está a oscuras aunque no sea verdad.</summary>
    private const int WarmUpReadings = 2;

    private readonly DeviceFiles _files;
    private readonly AlarmSound _alarm;
    private readonly Action<Action> _post;
    private readonly string? _backlight;
    private readonly int _brightest;
    private readonly int _dimmest;
    private readonly Timer _timer;
    private string? _sensor;
    private int _warmingUp;
    private int _step = -1;
    private (double?, int) _noted;
    private int _reading;
    private int _isReading;

    public DeviceHardware(DeviceFiles files, DeviceInput input, AlarmSound alarm, Action<Action> post)
    {
        (_files, _alarm, _post) = (files, alarm, post);
        _backlight = files.Find("class/backlight", "max_brightness") ?? files.Folder("class/leds/lcd-backlight", "max_brightness");
        _brightest = _backlight is null ? 0 : (int)(Number(DeviceFiles.ReadFile(Path.Combine(_backlight, "max_brightness"))) ?? 0);
        // Con 16 niveles el primero ya se ve; con 255, los primeros no se distinguen de tenerla apagada.
        _dimmest = Math.Max(1, _brightest / 50);
        input.ButtonPressed += button => post(() => ButtonPressed?.Invoke(this, button));
        _timer = new Timer(_ => Read());
    }

    public event EventHandler? SensorsChanged;

    public event EventHandler<HardwareButton>? ButtonPressed;

    public double? Light { get; private set; }

    public bool IsTimeSynced { get; private set; }

    /// <summary>Empieza a mirar el sensor y la hora cada poco.</summary>
    public void Start() => _timer.Change(TimeSpan.Zero, ReadEvery);

    public void SetBrightness(double level)
    {
        if (_backlight is not null)
        {
            // El 0 la apaga: por poco que se pida, se tiene que ver.
            var step = level <= 0 ? 0 : Math.Max(_dimmest, (int)Math.Round(level * _brightest));
            _step = step;
            DeviceFiles.Write(Path.Combine(_backlight, "brightness"), step.ToString(CultureInfo.InvariantCulture));
        }
    }

    public void StartAlarm(AlarmTone tone, double volume) => _alarm.Start(tone, volume);

    public void StopAlarm() => _alarm.Stop();

    public void Dispose() => _timer.Dispose();

    /// <summary>Lee el sensor, sin tocar nada más. Null si no hay, no contesta o se acaba de encender.</summary>
    public double? ReadLight()
    {
        if (_sensor is null)
        {
            _sensor = FindLight();
            if (_sensor is null)
            {
                return null;
            }

            _warmingUp = WarmUpReadings;
        }

        if (_warmingUp > 0)
        {
            _warmingUp--;
            return null;
        }

        var light = Number(DeviceFiles.ReadFile(_sensor));
        if (light is null)
        {
            // Puede haberse reiniciado: se busca y se enciende otra vez.
            _sensor = null;
            return null;
        }

        return light * (Number(DeviceFiles.ReadFile(Path.Combine(Path.GetDirectoryName(_sensor)!, "in_illuminance_scale"))) ?? 1);
    }

    /// <summary>
    /// Busca el archivo del sensor y lo enciende: el de este reloj arranca apagado y, mientras lo está, dice siempre lo mismo.
    /// </summary>
    private string? FindLight()
    {
        if (_files.Find("bus/iio/devices", LightValue) is { } sensor)
        {
            DeviceFiles.WriteIfExists(Path.Combine(sensor, "in_illuminance_en"), "1");
            return Path.Combine(sensor, LightValue);
        }

        if ((_files.Find("bus/platform/drivers", OriginalLightValue) ?? _files.Find("bus/i2c/drivers", OriginalLightValue)) is { } driver)
        {
            if (_files.Folder("class/sensor/m_als_misc", "alsactive") is { } power)
            {
                DeviceFiles.WriteIfExists(Path.Combine(power, "alsactive"), "1");
            }

            return Path.Combine(driver, OriginalLightValue);
        }

        return null;
    }

    private static double? Number(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>Queda en el registro, para poder ajustar <see cref="RoomLight"/> con lo que mide el reloj de verdad.</summary>
    private void NoteLight()
    {
        if (_reading % NoteEvery == 0 && _noted != (Light, _step))
        {
            _noted = (Light, _step);
            Console.WriteLine($"Luz {Light?.ToString(CultureInfo.InvariantCulture) ?? "?"}, brillo {_step} de {_brightest}");
        }
    }

    private void Read()
    {
        if (Interlocked.Exchange(ref _isReading, 1) == 1)
        {
            return;
        }

        try
        {
            // La luz no avisa: la interfaz la mira cada segundo de todas formas.
            Light = ReadLight();
            NoteLight();
            if (_reading++ % ClockEvery != 0)
            {
                return;
            }

            // Una vez en hora, sigue en hora: Linux lo da por perdido si pasa unas horas sin internet.
            if (!IsTimeSynced && Linux.IsClockSynced())
            {
                Console.WriteLine("En hora por internet");
                _post(() =>
                {
                    IsTimeSynced = true;
                    SensorsChanged?.Invoke(this, EventArgs.Empty);
                });
            }
        }
        finally
        {
            Volatile.Write(ref _isReading, 0);
        }
    }
}
