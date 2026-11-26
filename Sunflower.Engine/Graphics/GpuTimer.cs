using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

public sealed class GpuTimer : IDisposable
{
    private const int QueryCount = 16;
    private readonly GL _gl;
    private readonly uint[] _queries = new uint[QueryCount];
    private readonly long[] _frames = new long[QueryCount];
    private int _next;
    private int _pending;
    private bool _active;
    private bool _disposed;

    internal GpuTimer(GL gl)
    {
        _gl = gl;
        gl.GenQueries(_queries.AsSpan());
    }

    public void Begin(long frame)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_active)
        {
            throw new InvalidOperationException("The GPU timer is already measuring a frame.");
        }

        // Skip a sample when the GPU is behind so reading timings never stalls rendering.
        if (_pending == QueryCount)
        {
            return;
        }

        _frames[_next] = frame;
        _gl.BeginQuery(QueryTarget.TimeElapsed, _queries[_next]);
        _active = true;
    }

    public void End()
    {
        if (_active)
        {
            _gl.EndQuery(QueryTarget.TimeElapsed);
            _next = (_next + 1) % QueryCount;
            _pending++;
            _active = false;
        }
    }

    public bool TryRead(out long frame, out double milliseconds)
    {
        frame = 0;
        milliseconds = 0;
        if (_pending == 0)
        {
            return false;
        }

        int oldest = (_next - _pending + QueryCount) % QueryCount;
        uint query = _queries[oldest];
        _gl.GetQueryObject(query, QueryObjectParameterName.ResultAvailable, out int available);
        if (available == 0)
        {
            return false;
        }

        _gl.GetQueryObject(query, QueryObjectParameterName.Result, out ulong nanoseconds);
        _pending--;
        frame = _frames[oldest];
        milliseconds = nanoseconds / 1_000_000.0;
        return true;
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            End();
            _gl.DeleteQueries(_queries.AsSpan());
            _pending = 0;
            _disposed = true;
        }
    }
}
