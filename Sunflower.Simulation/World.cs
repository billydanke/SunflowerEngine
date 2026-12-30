using System.Runtime.InteropServices;

namespace Sunflower.Simulation;

public readonly record struct PlanetBody(float Radius);

/// <summary>All state that the simulation reads and changes. Only the thread running the tick may use it.</summary>
public sealed class World
{
    private readonly PlanetBody[] _planets;
    private readonly Dictionary<Type, IComponentStore> _storesByType = [];

    // Keeps a fixed order for checksums.
    private readonly List<IComponentStore> _stores = [];
    private readonly List<int> _generations = [];
    private readonly Stack<int> _freeIndices = new();

    public World(params ReadOnlySpan<PlanetBody> planets)
    {
        foreach (var planet in planets)
        {
            if (!float.IsFinite(planet.Radius) || planet.Radius <= 0) throw new ArgumentOutOfRangeException(nameof(planets), "A planet needs a positive radius.");
        }

        _planets = planets.ToArray();
    }

    public ReadOnlySpan<PlanetBody> Planets => _planets;

    public int EntityCount => _generations.Count - _freeIndices.Count;

    /// <summary>Adds a component type. Register types in the same order every time, because the order affects checksums.</summary>
    public ComponentStore<T> Register<T>() where T : unmanaged
    {
        var store = new ComponentStore<T>(this);
        _storesByType.Add(typeof(T), store);
        _stores.Add(store);
        return store;
    }

    public ComponentStore<T> Components<T>() where T : unmanaged =>
        _storesByType.TryGetValue(typeof(T), out var store)
            ? (ComponentStore<T>)store
            : throw new InvalidOperationException($"{typeof(T).Name} is not registered.");

    public Entity Create()
    {
        ThrowIfInsideJob();
        if (_freeIndices.TryPop(out int index)) return new Entity(index, _generations[index]);

        _generations.Add(1);
        return new Entity(_generations.Count - 1, 1);
    }

    public bool IsAlive(Entity entity) =>
        entity.Generation > 0 && (uint)entity.Index < (uint)_generations.Count && _generations[entity.Index] == entity.Generation;

    /// <summary>Removes an entity and its components. Returns false if it was already gone.</summary>
    public bool Destroy(Entity entity)
    {
        ThrowIfInsideJob();
        if (!IsAlive(entity)) return false;

        foreach (var store in _stores)
        {
            store.Remove(entity);
        }

        _generations[entity.Index]++;
        _freeIndices.Push(entity.Index);
        return true;
    }

    internal void AddTo(ref StateHash hash)
    {
        hash.Add<PlanetBody>(_planets);
        hash.Add<int>(CollectionsMarshal.AsSpan(_generations));

        // The order of free indices decides which one the next entity gets.
        foreach (int index in _freeIndices)
        {
            hash.Add((ulong)index);
        }

        foreach (var store in _stores)
        {
            store.AddTo(ref hash);
        }
    }

    internal static void ThrowIfInsideJob()
    {
        if (JobPool.IsInsideJob) throw new InvalidOperationException("Entities and components can't be added or removed inside a parallel job.");
    }
}
