using System.Numerics;

namespace Sunflower.Sandbox;

internal sealed class InstanceField
{
    public const int MaximumCount = 100_000;
    private const float Spacing = 1.6f;
    private const float RestHeight = 0.5f;
    private readonly Matrix4x4[] _transforms = new Matrix4x4[MaximumCount];
    private int _columns;
    private int _rows;

    public int Count { get; private set; }
    public float Extent => _columns * Spacing;
    public ReadOnlySpan<Matrix4x4> Transforms => _transforms.AsSpan(0, Count);

    public void SetCount(int count)
    {
        Count = count;
        _columns = (int)Math.Ceiling(Math.Sqrt(count));
        _rows = (count + _columns - 1) / _columns;

        for (int index = 0; index < count; index++)
        {
            int column = index % _columns;
            int row = index / _columns;
            float x = (column - (_columns - 1) * 0.5f) * Spacing;
            float z = (row - (_rows - 1) * 0.5f) * Spacing;
            _transforms[index] = Matrix4x4.CreateTranslation(x, RestHeight, z);
        }
    }

    public void UpdateMotion(double seconds)
    {
        for (int row = 0; row < _rows; row++)
        {
            float height = RestHeight + 0.4f * MathF.Sin((float)(seconds * 3 % Math.Tau) + row * 0.25f);
            int start = row * _columns;
            int end = Math.Min(start + _columns, Count);
            for (int index = start; index < end; index++)
            {
                _transforms[index].M42 = height;
            }
        }
    }
}
