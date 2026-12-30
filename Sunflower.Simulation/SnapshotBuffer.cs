namespace Sunflower.Simulation;

/// <summary>
/// Passes the newest value from one writing thread to one reading thread without either waiting.
/// Values the reader doesn't get to in time are skipped. The three instances are reused.
/// </summary>
public sealed class SnapshotBuffer<T> where T : class
{
    private const int NewValue = 4;
    private readonly T[] _values;
    private int _writing;
    private int _shared = 1;
    private int _reading = 2;

    public SnapshotBuffer(Func<T> create) => _values = [create(), create(), create()];

    /// <summary>The instance the writer may fill. It holds old data until it is overwritten.</summary>
    public T Writable => _values[_writing];

    /// <summary>Makes <see cref="Writable"/> available to the reader.</summary>
    public void Publish() => _writing = Interlocked.Exchange(ref _shared, _writing | NewValue) & ~NewValue;

    /// <summary>Returns the newest value. It stays unchanged until the reader calls this again.</summary>
    public T Read()
    {
        if ((Volatile.Read(ref _shared) & NewValue) != 0) _reading = Interlocked.Exchange(ref _shared, _reading) & ~NewValue;

        return _values[_reading];
    }
}
