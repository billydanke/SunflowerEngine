using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Sunflower.Engine.Graphics;

namespace Sunflower.Engine;

public abstract class Application
{
    private const double FixedStep = 1.0 / 60.0;
    private const double MaximumFrameTime = 0.1;
    private IWindow? _window;

    public void Run(string title, int width = 1280, int height = 720, bool vSync = true)
    {
        if (_window is not null)
        {
            throw new InvalidOperationException("This application is already running.");
        }

        var options = WindowOptions.Default;
        options.Title = title;
        options.Size = new Vector2D<int>(width, height);
        options.WindowBorder = WindowBorder.Resizable;
        options.VSync = vSync;
        options.PreferredDepthBufferBits = 24;
        options.API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core,
            ContextFlags.ForwardCompatible, new APIVersion(4, 6));

        using var window = Window.Create(options);
        _window = window;
        try
        {
            InitializeWindow(window);

            using var input = window.CreateInput();
            using var gl = GL.GetApi(window);
            using var renderer = new Renderer(gl);
            Console.WriteLine($"OpenGL {gl.GetStringS(StringName.Version)}");
            Console.WriteLine($"GPU: {gl.GetStringS(StringName.Renderer)}");

            try
            {
                OnInitialize(renderer, input);
                RunLoop(window, renderer);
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

    protected bool VSync
    {
        get => _window!.VSync;
        set => _window!.VSync = value;
    }

    protected void SetWindowTitle(string title) => _window!.Title = title;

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
            throw new InvalidOperationException(
                "Could not open an OpenGL 4.6 core window. Check the graphics driver and OpenGL support.",
                exception);
        }
    }

    private void RunLoop(IWindow window, Renderer renderer)
    {
        double accumulator = 0;

        void Update(double elapsed)
        {
            // Bound catch-up work after a stall such as resizing or a debugger pause.
            double delta = Math.Min(elapsed, MaximumFrameTime);
            OnUpdate((float)delta);
            accumulator += delta;
            while (!window.IsClosing && accumulator >= FixedStep)
            {
                OnFixedUpdate((float)FixedStep);
                accumulator -= FixedStep;
            }
        }

        void Render(double elapsed)
        {
            var size = window.FramebufferSize;
            if (size.X <= 0 || size.Y <= 0)
            {
                return;
            }

            renderer.Resize(size.X, size.Y);
            renderer.BeginFrame();
            OnRender(renderer, (float)(accumulator / FixedStep));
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
