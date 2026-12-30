using System.Runtime.InteropServices;
using Silk.NET.OpenGL;
using Sunflower.Engine.Diagnostics;

namespace Sunflower.Engine.Graphics;

/// <summary>Forwards OpenGL driver messages to the log.</summary>
internal sealed unsafe class GraphicsDebug : IDisposable
{
    private readonly GL _gl;

    // The driver keeps a pointer to this delegate, so it has to outlive the callback.
    private readonly DebugProc _callback = OnMessage;

    public GraphicsDebug(GL gl)
    {
        _gl = gl;
        gl.Enable(EnableCap.DebugOutput);

        // Reports errors during the call that caused them.
        gl.Enable(EnableCap.DebugOutputSynchronous);
        gl.DebugMessageCallback(_callback, null);
    }

    public void Dispose()
    {
        _gl.Disable(EnableCap.DebugOutput);
        _gl.Disable(EnableCap.DebugOutputSynchronous);
        _gl.DebugMessageCallback(null!, null);
    }

    private static void OnMessage(GLEnum source, GLEnum type, int id, GLEnum severity, int length, nint message, nint userParameter)
    {
        if (severity == GLEnum.DebugSeverityNotification) return;

        string text = $"OpenGL {id}: {Marshal.PtrToStringUTF8(message, length)}";
        if (type == GLEnum.DebugTypeError)
        {
            Log.Error(text);
        }
        else
        {
            Log.Warning(text);
        }
    }
}
