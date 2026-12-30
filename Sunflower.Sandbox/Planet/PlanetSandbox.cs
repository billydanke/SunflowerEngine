using System.Numerics;
using ImGuiNET;
using Silk.NET.Input;
using Sunflower.Engine;
using Sunflower.Engine.Graphics;
using Sunflower.Planets.Rendering;
using Sunflower.Sandbox.Solar;

namespace Sunflower.Sandbox.Planet;

internal sealed class PlanetSandbox(int? systemSeed = null) : Application
{
    private static readonly Vector3 DefaultSun = Vector3.Normalize(new Vector3(0.6f, 0.7f, 1));

    private IKeyboard? _keyboard;
    private IMouse? _mouse;
    private EditorOverlay? _overlay;
    private SolarSystemOverview? _overview;
    private OrbitingPlanet? _editingPlanet;
    private PlanetScene? _planet;
    private PlanetAtmosphere? _atmosphere;
    private Vector2? _pendingPick;
    private bool _orbitButtonDown;
    private bool _dragging;
    private Vector2 _lastMousePosition;

    protected override void OnInitialize(Renderer renderer, IInputContext input)
    {
        _keyboard = input.Keyboards.FirstOrDefault() ?? throw new InvalidOperationException("The sandbox requires a keyboard.");
        _mouse = input.Mice.FirstOrDefault() ?? throw new InvalidOperationException("The sandbox requires a mouse.");
        _overlay = new EditorOverlay(renderer.OpenGL, View, input);

        if (systemSeed is int seed)
        {
            _overview = new SolarSystemOverview(seed);
            Console.WriteLine("Click a planet or list entry, then choose Edit Planet. Esc returns to the solar system.");
        }
        else
        {
            _planet = new PlanetScene(new PlanetDefinition(PlanetSettings.Default, AtmosphereSettings.Default),
                DefaultSun, PlanetSurface.Landmark);
        }

        _keyboard.KeyDown += OnKeyDown;
        _mouse.MouseDown += OnMouseDown;
        _mouse.Scroll += OnScroll;

        Console.WriteLine("Right-drag or WASD to orbit | Scroll to zoom | R: reset camera");
        Console.WriteLine("In the planet editor, left click to place a marker and press F to center on it.");
    }

    protected override void OnUpdate(float deltaTime)
    {
        var mouse = _mouse!;
        _orbitButtonDown &= mouse.IsButtonPressed(MouseButton.Right);
        if (_orbitButtonDown != _dragging)
        {
            _dragging = _orbitButtonDown;
            mouse.Cursor.CursorMode = _dragging ? CursorMode.Disabled : CursorMode.Normal;
            _lastMousePosition = mouse.Position;
        }

        Vector2 orbit = _overlay!.CapturesKeyboard
            ? Vector2.Zero
            : new Vector2(Axis(Key.D, Key.A), Axis(Key.W, Key.S)) * (deltaTime * 1.6f);
        if (_dragging)
        {
            Vector2 pointer = mouse.Position;
            Vector2 delta = pointer - _lastMousePosition;
            _lastMousePosition = pointer;
            orbit += new Vector2(-delta.X, delta.Y) * 0.004f;
        }

        if (_planet is not null)
        {
            _planet.Update(deltaTime, orbit);
        }
        else
        {
            _overview!.Update(deltaTime, orbit);
        }
    }

    protected override void OnFixedUpdate(float fixedDeltaTime)
    {
        // Planets wait while one of them is being edited, so its sunlight stays put.
        if (_planet is null) _overview!.Advance(fixedDeltaTime);
    }

    protected override void OnRender(Renderer renderer, float interpolation)
    {
        Vector2? pick = TakePick();
        if (_planet is PlanetScene planet)
        {
            _atmosphere ??= new PlanetAtmosphere(renderer);
            var size = View.FramebufferSize;
            planet.Render(renderer, _atmosphere, size.X, size.Y, pick);

            bool back = false;
            if (_overlay!.Begin("Planet Editor"))
            {
                if (_editingPlanet is OrbitingPlanet body)
                {
                    ImGui.TextUnformatted(body.Name);
                    ImGui.SameLine();
                    back = ImGui.Button("Back to System");
                    ImGui.Separator();
                }

                PlanetEditorPanel.Draw(planet);
            }
            _overlay.End();

            if (back)
            {
                ReturnToSystem();
            }
        }
        else
        {
            var framebuffer = View.FramebufferSize;
            _overview!.Render(renderer, ClientSize.X, framebuffer.X, framebuffer.Y, pick, interpolation);

            OrbitingPlanet? selected = null;
            if (_overlay!.Begin("Solar System", system: true))
            {
                selected = _overview.DrawPanel();
            }
            _overlay.End();

            if (selected is not null)
            {
                OpenPlanet(selected);
            }
        }
    }

    private void OpenPlanet(OrbitingPlanet body)
    {
        ReleasePointer();
        Vector3 sunDirection = Vector3.Normalize(-_overview!.GetPosition(body));
        Vector3 initialRadial = Vector3.Normalize(sunDirection + Vector3.UnitY * 0.45f);
        _planet = new PlanetScene(body.Definition, sunDirection, initialRadial);
        _editingPlanet = body;
        SetWindowTitle($"Sunflower Sandbox | {body.Name}");
    }

    private void ReturnToSystem()
    {
        ReleasePointer();
        _planet?.Dispose();
        _planet = null;
        _editingPlanet = null;
        SetWindowTitle("Sunflower Sandbox | Solar System");
    }

    private void ReleasePointer()
    {
        if (_dragging)
        {
            _mouse!.Cursor.CursorMode = CursorMode.Normal;
        }

        _dragging = _orbitButtonDown = false;
        _pendingPick = null;
    }

    private Vector2? TakePick()
    {
        Vector2? pick = _pendingPick;
        _pendingPick = null;
        var size = ClientSize;
        if (pick is not Vector2 point || size.X <= 0 || size.Y <= 0 ||
            point.X < 0 || point.Y < 0 || point.X >= size.X || point.Y >= size.Y)
        {
            return null;
        }

        return new Vector2(2 * point.X / size.X - 1, 1 - 2 * point.Y / size.Y);
    }

    private float Axis(Key positive, Key negative) =>
        (_keyboard!.IsKeyPressed(positive) ? 1f : 0f) - (_keyboard.IsKeyPressed(negative) ? 1f : 0f);

    private void OnScroll(IMouse mouse, ScrollWheel wheel)
    {
        if (!_dragging && _overlay!.CapturesMouse(mouse.Position))
        {
            return;
        }

        if (_planet is not null)
        {
            _planet.Zoom(wheel.Y);
        }
        else
        {
            _overview!.Zoom(wheel.Y);
        }
    }

    private void OnMouseDown(IMouse mouse, MouseButton button)
    {
        Vector2 pointer = mouse.Position;
        if (_overlay!.CapturesMouse(pointer))
        {
            return;
        }

        if (button == MouseButton.Right)
        {
            _orbitButtonDown = true;
        }
        else if (button == MouseButton.Left && !_orbitButtonDown)
        {
            _pendingPick = pointer;
        }
    }

    private void OnKeyDown(IKeyboard keyboard, Key key, int scanCode)
    {
        if (_overlay!.CapturesKeyboard)
        {
            return;
        }

        switch (key)
        {
            case Key.Escape when _editingPlanet is not null:
                ReturnToSystem();
                break;
            case Key.Escape:
                RequestExit();
                break;
            case Key.R when _planet is not null:
                _planet.ResetCamera();
                break;
            case Key.R:
                _overview!.FrameSystem();
                break;
            case Key.F:
                _planet?.FocusMarker();
                break;
        }
    }

    protected override void OnShutdown()
    {
        if (_keyboard is not null)
        {
            _keyboard.KeyDown -= OnKeyDown;
        }

        if (_mouse is not null)
        {
            _mouse.MouseDown -= OnMouseDown;
            _mouse.Scroll -= OnScroll;
        }

        _planet?.Dispose();
        _overview?.Dispose();
        _overlay?.Dispose();
        _atmosphere?.Dispose();
    }
}
