using System.Reflection;
using System.Runtime.CompilerServices;

namespace Sunflower.Simulation;

internal interface IComponentStore
{
    void Remove(Entity entity);
    void AddTo(ref StateHash hash);
}

/// <summary>
/// Keeps one component type in a packed array. Removing a component moves the last one into its place,
/// so positions in the array only stay valid until the next removal.
/// </summary>
public sealed class ComponentStore<T> : IComponentStore where T : unmanaged
{
    private readonly World _world;
    private T[] _values = new T[64];
    private Entity[] _owners = new Entity[64];

    // Position in the packed arrays plus one for each entity index. Zero means no component.
    private int[] _slots = new int[64];

    internal ComponentStore(World world)
    {
        // Unused bytes between fields hold arbitrary data, which would make checksums unreliable.
        if (FieldBytes(typeof(T)) != Unsafe.SizeOf<T>()) throw new ArgumentException($"{typeof(T).Name} has padding between its fields. Reorder them or add explicit fields to fill the gaps.");

        _world = world;
    }

    public int Count { get; private set; }

    /// <summary>All components. Adding or removing one invalidates the span.</summary>
    public Span<T> Values => _values.AsSpan(0, Count);

    /// <summary>The entity that owns each component in <see cref="Values"/>.</summary>
    public ReadOnlySpan<Entity> Owners => _owners.AsSpan(0, Count);

    public bool Has(Entity entity) => Find(entity) >= 0;

    /// <summary>Returns a component to read or change in place. Adding or removing one invalidates the reference.</summary>
    public ref T Get(Entity entity)
    {
        int position = Find(entity);
        if (position < 0) throw new ArgumentException($"{entity} has no {typeof(T).Name}.", nameof(entity));

        return ref _values[position];
    }

    public bool TryGet(Entity entity, out T value)
    {
        int position = Find(entity);
        value = position >= 0 ? _values[position] : default;
        return position >= 0;
    }

    /// <summary>Adds a component, or replaces the one the entity already has.</summary>
    public void Set(Entity entity, T value)
    {
        World.ThrowIfInsideJob();
        if (!_world.IsAlive(entity)) throw new ArgumentException($"{entity} is not alive.", nameof(entity));

        int position = Find(entity);
        if (position < 0)
        {
            position = Count++;
            if (position == _values.Length)
            {
                Array.Resize(ref _values, position * 2);
                Array.Resize(ref _owners, position * 2);
            }

            if (entity.Index >= _slots.Length) Array.Resize(ref _slots, Math.Max(entity.Index + 1, _slots.Length * 2));

            _owners[position] = entity;
            _slots[entity.Index] = position + 1;
        }

        _values[position] = value;
    }

    public void Remove(Entity entity)
    {
        World.ThrowIfInsideJob();
        int position = Find(entity);
        if (position < 0) return;

        int last = --Count;
        _values[position] = _values[last];
        _owners[position] = _owners[last];
        _slots[_owners[position].Index] = position + 1;
        _slots[entity.Index] = 0;
    }

    void IComponentStore.AddTo(ref StateHash hash)
    {
        hash.Add(Owners);
        hash.Add<T>(Values);
    }

    private int Find(Entity entity)
    {
        if ((uint)entity.Index >= (uint)_slots.Length) return -1;

        int position = _slots[entity.Index] - 1;
        return position >= 0 && _owners[position] == entity ? position : -1;
    }

    private static int FieldBytes(Type type)
    {
        if (type.IsPrimitive || type.IsEnum || type.IsPointer) return RuntimeHelpers.SizeOf(type.TypeHandle);

        return type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Sum(field => FieldBytes(field.FieldType));
    }
}
