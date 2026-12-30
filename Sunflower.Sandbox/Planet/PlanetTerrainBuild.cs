using System.Diagnostics;
using Sunflower.Planets.Rendering;

namespace Sunflower.Sandbox.Planet;

internal sealed record BuiltPlanet(PlanetSettings Settings, PlanetMesh Mesh);

internal sealed class PlanetTerrainBuild(PlanetSettings initialSettings) : IDisposable
{
    private static readonly TimeSpan EditDelay = TimeSpan.FromMilliseconds(120);
    private readonly CancellationTokenSource _shutdown = new();
    private Task<BuiltPlanet>? _build;
    private PlanetSettings _buildingSettings;
    private long _requestedAt;

    public PlanetSettings Requested { get; private set; } = initialSettings;
    public string? Error { get; private set; }

    public void Request(PlanetSettings settings)
    {
        if (settings != Requested)
        {
            Requested = settings;
            _requestedAt = Stopwatch.GetTimestamp();
            Error = null;
        }
    }

    public BuiltPlanet? Poll(PlanetSettings? applied)
    {
        if (_build is { IsCompleted: true } finished)
        {
            _build = null;
            try
            {
                BuiltPlanet result = finished.GetAwaiter().GetResult();
                if (result.Settings == Requested && result.Settings != applied)
                {
                    return result;
                }
            }
            catch (Exception exception)
            {
                if (_buildingSettings == Requested)
                {
                    ReportError(exception);
                }
            }
        }

        if (_build is null && Requested != applied && Error is null &&
            Stopwatch.GetElapsedTime(_requestedAt) >= EditDelay)
        {
            PlanetSettings settings = Requested;
            CancellationToken cancellation = _shutdown.Token;
            _buildingSettings = settings;
            _build = Task.Run(() => new BuiltPlanet(settings, PlanetSurface.Build(settings, cancellation)), cancellation);
        }

        return null;
    }

    public void ReportError(Exception exception)
    {
        Console.Error.WriteLine(exception);
        Error = exception.Message;
    }

    public void Dispose()
    {
        _shutdown.Cancel();
        try
        {
            _build?.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
        }
        finally
        {
            _shutdown.Dispose();
        }
    }
}
