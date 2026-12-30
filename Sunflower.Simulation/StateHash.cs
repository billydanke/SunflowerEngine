using System.Numerics;
using System.Runtime.InteropServices;

namespace Sunflower.Simulation;

/// <summary>A fast checksum that gives the same result in every process. Not suitable for security.</summary>
public struct StateHash()
{
    private ulong _value = 0xCBF29CE484222325;

    public readonly ulong Value
    {
        get
        {
            ulong value = _value;
            value ^= value >> 32;
            value *= 0x9E3779B97F4A7C15;
            return value ^ value >> 29;
        }
    }

    public void Add(ulong value) => _value = BitOperations.RotateLeft((_value ^ value) * 0x9E3779B97F4A7C15, 29);

    public void Add<T>(ReadOnlySpan<T> values) where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes(values);
        Add((ulong)bytes.Length);
        var words = MemoryMarshal.Cast<byte, ulong>(bytes);
        foreach (ulong word in words)
        {
            Add(word);
        }

        ulong tail = 0;
        foreach (byte value in bytes[(words.Length * sizeof(ulong))..])
        {
            tail = tail << 8 | value;
        }

        Add(tail);
    }
}
