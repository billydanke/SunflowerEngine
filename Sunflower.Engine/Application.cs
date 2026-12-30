using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Sunflower.Engine.Diagnostics;
using Sunflower.Engine.Graphics;

namespace Sunflower.Engine;

public abstract class Application
{
    private IWindow? _window;
    private FixedTimestep? _timestep;

    public void Run(ApplicationOptions settings)
    {
        if (_window is not null) throw new InvalidOperationException("This application is already running.");

        _timestep = new FixedTimestep(settings.TickRate);

        var options = WindowOptions.Default;
        options.Title = settings.Title;
        options.Size = new Vector2D<int>(settings.Width, settings.Height);
        options.WindowBorder = WindowBorder.Resizable;
        options.VSync = settings.VSync;
        options.PreferredDepthBufferBits = 24;
        var flags = ContextFlags.ForwardCompatible;
        if (settings.GraphicsDebugging) flags |= ContextFlags.Debug;
        options.API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, flags, new APIVersion(4, 6));

        using var window = Window.Create(options);
        _window = window;

        try
        {
            InitializeWindow(window);

            using var input = window.CreateInput();
            using var gl = GL.GetApi(window);
            using var debug = settings.GraphicsDebugging ? new GraphicsDebug(gl) : null;
            using var renderer = new Renderer(gl);

            Log.Info($"OpenGL {gl.GetStringS(StringName.Version)}");
            Log.Info($"GPU: {gl.GetStringS(StringName.Renderer)}");

            try
            {
                OnInitialize(renderer, input);
                RunLoop(window, renderer, _timestep);
            }
            finally
            {
                // Dispose application-owned resources while the OpenGL context is current.
                OnShutdown();
            }
        }
        finally
        {
            _window = null;
        }
    }

    protected void RequestExit() => _window?.Close();

    protected bool VSync { get => _window!.VSync; set => _window!.VSync = value; }

    protected void SetWindowTitle(string title) => _window!.Title = title;

    /// <summary>CPU time for each stage of the loop. Add scopes of your own from the application thread.</summary>
    protected CpuProfiler Profiler { get; } = new CpuProfiler();

    /// <summary>Total seconds the simulation skipped because frames took too long.</summary>
    protected double DroppedTime => _timestep?.DroppedTime ?? 0;

    protected IView View => _window!;

    protected Vector2D<int> ClientSize => View.Size;

    protected virtual void OnInitialize(Renderer renderer, IInputContext input) { }
    protected virtual void OnUpdate(float deltaTime) { }
    protected virtual void OnFixedUpdate(float fixedDeltaTime) { }
    protected abstract void OnRender(Renderer renderer, float interpolation);
    protected virtual void OnShutdown() { }

    private static void InitializeWindow(IWindow window)
    {
        try
        {
            window.Initialize();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException("Could not open an OpenGL 4.6 core window. Check the graphics driver and OpenGL support.", exception);
        }
    }

    private void RunLoop(IWindow window, Renderer renderer, FixedTimestep timestep)
    {
        void Update(double elapsed)
        {
            Profiler.CompleteFrame();
            double delta = timestep.Advance(elapsed);
            using (Profiler.Measure("Update"))
            {
                OnUpdate((float)delta);
            }

            using (Profiler.Measure("Fixed update"))
            {
                while (!window.IsClosing && timestep.TryStep())
                {
                    OnFixedUpdate((float)timestep.Step);
                }
            }
        }

        void Render(double elapsed)
        {
            var size = window.FramebufferSize;
            if (size.X <= 0 || size.Y <= 0) return;

            renderer.Resize(size.X, size.Y);
            using (Profiler.Measure("Upload"))
            {
                renderer.BeginFrame();
            }

            using (Profiler.Measure("Render"))
            {
                OnRender(renderer, timestep.Interpolation);
            }
        }

        window.Update += Update;
        window.Render += Render;

        try
        {
            window.Run(() =>
            {
                window.DoEvents();

                if (!window.IsClosing)
                {
                    window.DoUpdate();
                }

                // This is in its own if statement to prevent a render call at close.
                if (!window.IsClosing)
                {
                    window.DoRender();
                }
            });
        }
        finally
        {
            window.Render -= Render;
            window.Update -= Update;
        }
    }
}
