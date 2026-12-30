using System.Diagnostics;
using System.Numerics;
using Silk.NET.Input;
using Sunflower.Engine;
using Sunflower.Engine.Graphics;
using Sunflower.Planets.Rendering;

namespace Sunflower.Sandbox.Planet;

/// <summary>Times the default planet from a fixed view in orbit or close to the surface.</summary>
internal sealed class PlanetBenchmark(BenchmarkCapture capture, bool surface) : Application
{
    public const int Width = 1280;
    public const int Height = 720;

    private readonly PlanetScene _planet = new(new PlanetDefinition(PlanetSettings.Default, AtmosphereSettings.Default), Vector3.Normalize(new Vector3(0.6f, 0.7f, 1)), PlanetSurface.Landmark);
    private PlanetAtmosphere? _atmosphere;
    private GpuTimer? _timer;
    private bool _positioned;
    private long _frame;
    private int _lastDrawCalls;
    private int _lastCulledDraws;

    protected override void OnInitialize(Renderer renderer, IInputContext input)
    {
        _atmosphere = new PlanetAtmosphere(renderer);
        _timer = renderer.CreateGpuTimer();
    }

    protected override void OnUpdate(float deltaTime) => _planet.Update(deltaTime, Vector2.Zero);

    protected override void OnRender(Renderer renderer, float interpolation)
    {
        var size = View.FramebufferSize;
        if (_planet.TriangleCount == 0)
        {
            // Sampling starts after the background terrain build finishes.
            _planet.Render(renderer, _atmosphere!, size.X, size.Y, pick: null);
            return;
        }

        if (!_positioned)
        {
            _planet.Zoom(surface ? 100 : 0);
            _positioned = true;
        }

        long now = Stopwatch.GetTimestamp();
        _frame++;
        bool finished = capture.ObserveFrameStart(_frame, now);
        while (_timer!.TryRead(out long frame, out double milliseconds))
        {
            capture.ObserveGpuTime(frame, milliseconds);
        }

        if (finished)
        {
            renderer.CheckGraphicsErrors();
            capture.Report(_lastDrawCalls);
            Console.WriteLine(FormattableString.Invariant($"  Culled draws: {_lastCulledDraws:N0}"));
            foreach (var timing in Profiler.GetTimings())
            {
                Console.WriteLine(FormattableString.Invariant($"  {timing.Name}: average {timing.AverageMilliseconds:F3} ms"));
            }

            RequestExit();
            return;
        }

        _timer.Begin(_frame);
        try
        {
            _planet.Render(renderer, _atmosphere!, size.X, size.Y, pick: null);
        }
        finally
        {
            _timer.End();
        }

        _lastDrawCalls = renderer.DrawCalls;
        _lastCulledDraws = renderer.CulledDraws;
        capture.ObserveCpuTime(_frame, Stopwatch.GetElapsedTime(now).TotalMilliseconds);
    }

    protected override void OnShutdown()
    {
        _planet.Dispose();
        _atmosphere?.Dispose();
        _timer?.Dispose();
    }
}
