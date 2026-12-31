using System.Buffers.Binary;
using Avalonia;
using Avalonia.Input.Raw;
using Perihelio.Core.Hardware;

namespace Perihelio.Device;

/// <summary>
/// Entiende lo que mandan la pantalla táctil y los botones: movimientos sueltos de cada eje y, al final, un aviso de
/// que ya están todos.
/// </summary>
/// <param name="toScreen">De los números del aparato a un punto de la pantalla.</param>
public sealed class InputEvents(Func<int, int, Point> toScreen)
{
    /// <summary>Cada aviso: la hora (dos números del tamaño del procesador), qué es, cuál y cuánto.</summary>
    public static readonly int Size = (2 * IntPtr.Size) + 8;

    private const int Finished = 0;
    private const int Key = 1;
    private const int Axis = 3;
    private const int AxisX = 0;
    private const int AxisY = 1;
    private const int Finger = 0x14A;

    private int _x;
    private int _y;
    private bool _isDown;
    private bool _wasDown;
    private bool _hasMoved;

    public event Action<RawPointerEventType, Point>? Touched;

    public event Action<HardwareButton>? Pressed;

    public void Read(ReadOnlySpan<byte> events)
    {
        for (; events.Length >= Size; events = events[Size..])
        {
            var data = events[(Size - 8)..Size];
            Read(
                BinaryPrimitives.ReadUInt16LittleEndian(data),
                BinaryPrimitives.ReadUInt16LittleEndian(data[2..]),
                BinaryPrimitives.ReadInt32LittleEndian(data[4..]));
        }
    }

    private void Read(int kind, int code, int value)
    {
        switch (kind, code)
        {
            case (Axis, AxisX):
                _x = value;
                _hasMoved = true;
                break;
            case (Axis, AxisY):
                _y = value;
                _hasMoved = true;
                break;
            case (Key, Finger):
                _isDown = value != 0;
                break;
            case (Key, _) when value != 0 && ButtonOf(code) is { } button:
                Pressed?.Invoke(button);
                break;
            case (Finished, 0):
                Report();
                break;
        }
    }

    private void Report()
    {
        if (_isDown != _wasDown)
        {
            Touched?.Invoke(_isDown ? RawPointerEventType.TouchBegin : RawPointerEventType.TouchEnd, toScreen(_x, _y));
        }
        else if (_isDown && _hasMoved)
        {
            Touched?.Invoke(RawPointerEventType.TouchUpdate, toScreen(_x, _y));
        }

        _wasDown = _isDown;
        _hasMoved = false;
    }

    private static HardwareButton? ButtonOf(int code) => code switch
    {
        113 => HardwareButton.Mute,
        114 => HardwareButton.VolumeDown,
        115 => HardwareButton.VolumeUp,
        _ => null,
    };
}
