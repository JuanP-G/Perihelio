using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Perihelio.Core.Audio;
using Perihelio.Core.Hardware;

namespace Perihelio.Device;

/// <summary>
/// El sensor, el wifi, el brillo y el sonido del reloj. Lo que falte no lo para: sin sensor no se ajusta el brillo solo,
/// y nada más.
/// </summary>
/// <param name="post">Lleva un aviso al hilo de la interfaz.</param>
public sealed partial class DeviceHardware : IClockHardware, IDisposable
{
    private const string LightValue = "in_illuminance_raw";

    private static readonly TimeSpan ReadEvery = TimeSpan.FromSeconds(1);

    /// <summary>Cada cuántas lecturas del sensor se miran el wifi y la hora, que cambian poco.</summary>
    private const int NetworkEvery = 20;

    private readonly DeviceFiles _files;
    private readonly AlarmSound _alarm;
    private readonly Action<Action> _post;
    private readonly string? _backlight;
    private readonly int _brightest;
    private readonly Timer _timer;
    private string? _sensor;
    private int _reading;
    private int _isReading;

    public DeviceHardware(DeviceFiles files, DeviceInput input, AlarmSound alarm, Action<Action> post)
    {
        (_files, _alarm, _post) = (files, alarm, post);
        _backlight = files.Find("class/backlight", "max_brightness");
        _brightest = _backlight is null ? 0 : (int)(Number(DeviceFiles.ReadFile(Path.Combine(_backlight, "max_brightness"))) ?? 0);
        input.ButtonPressed += button => post(() => ButtonPressed?.Invoke(this, button));
        _timer = new Timer(_ => Read());
    }

    public event EventHandler? SensorsChanged;

    public event EventHandler<HardwareButton>? ButtonPressed;

    public double? Lux { get; private set; }

    public bool IsTimeSynced { get; private set; }

    public string? WifiName { get; private set; }

    /// <summary>Empieza a mirar el sensor, el wifi y la hora cada poco.</summary>
    public void Start() => _timer.Change(TimeSpan.Zero, ReadEvery);

    public void SetBrightness(double level)
    {
        if (_backlight is not null)
        {
            // El reloj solo tiene 16 niveles, y el 0 la apaga: por poco que se pida, se tiene que ver.
            var step = level <= 0 ? 0 : Math.Max(1, (int)Math.Round(level * _brightest));
            DeviceFiles.Write(Path.Combine(_backlight, "brightness"), step.ToString(CultureInfo.InvariantCulture));
        }
    }

    public void SetAlarmSound(bool playing, double volume)
    {
        if (playing)
        {
            _alarm.Start(volume);
        }
        else
        {
            _alarm.Stop();
        }
    }

    public void Dispose() => _timer.Dispose();

    /// <summary>La red a la que está conectado, según lo que contesta «iw dev».</summary>
    public static string? NetworkIn(string answer)
    {
        if (NetworkName().Match(answer).Groups[1].Value.Trim() is not { Length: > 0 } name)
        {
            return null;
        }

        // Las letras que no son inglesas vienen como \xc3\xb1.
        var bytes = EscapedByte().Replace(name, escaped => ((char)Convert.ToByte(escaped.Groups[1].Value, 16)).ToString());
        return Encoding.UTF8.GetString(Encoding.Latin1.GetBytes(bytes));
    }

    /// <summary>Lee el sensor, sin tocar nada más. Null si no hay o no contesta.</summary>
    public double? ReadLight()
    {
        if (_sensor is null)
        {
            _sensor = _files.Find("bus/iio/devices", LightValue);
            if (_sensor is null)
            {
                return null;
            }

            // El de este reloj arranca apagado y, mientras lo está, dice siempre lo mismo.
            var power = Path.Combine(_sensor, "in_illuminance_en");
            if (File.Exists(power))
            {
                DeviceFiles.Write(power, "1");
            }
        }

        var light = Number(DeviceFiles.ReadFile(Path.Combine(_sensor, LightValue)));
        if (light is null)
        {
            // Puede haberse reiniciado: se busca y se enciende otra vez.
            _sensor = null;
            return null;
        }

        return light * (Number(DeviceFiles.ReadFile(Path.Combine(_sensor, "in_illuminance_scale"))) ?? 1);
    }

    private static double? Number(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static string? AskNetwork()
    {
        try
        {
            using var program = Process.Start(new ProcessStartInfo("iw", "dev") { RedirectStandardOutput = true });
            return program is null ? null : NetworkIn(program.StandardOutput.ReadToEnd());
        }
        catch (Win32Exception)
        {
            return null;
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
            Lux = ReadLight();
            if (_reading++ % NetworkEvery != 0)
            {
                return;
            }

            // Una vez en hora, sigue en hora: Linux lo da por perdido si pasa unas horas sin internet.
            var isSynced = IsTimeSynced || Linux.IsClockSynced();
            var wifi = AskNetwork();
            if ((isSynced, wifi) != (IsTimeSynced, WifiName))
            {
                _post(() =>
                {
                    (IsTimeSynced, WifiName) = (isSynced, wifi);
                    SensorsChanged?.Invoke(this, EventArgs.Empty);
                });
            }
        }
        finally
        {
            Volatile.Write(ref _isReading, 0);
        }
    }

    [GeneratedRegex(@"^\s*ssid (.+)$", RegexOptions.Multiline)]
    private static partial Regex NetworkName();

    [GeneratedRegex(@"\\x([0-9a-f]{2})")]
    private static partial Regex EscapedByte();
}
