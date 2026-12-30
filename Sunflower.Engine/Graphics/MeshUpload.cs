using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

/// <summary>A group of meshes uploading over several frames. Disposing it cancels the rest and deletes meshes that weren't taken.</summary>
public sealed class MeshUpload : IUploadJob, IDisposable
{
    private readonly GL _gl;
    private readonly IReadOnlyList<Vertex[]> _vertices;
    private readonly IndexBuffer _indices;
    private List<Mesh> _meshes;
    private int _next;
    private bool _disposed;

    internal MeshUpload(GL gl, IReadOnlyList<Vertex[]> vertices, IndexBuffer indices)
    {
        _gl = gl;
        _vertices = vertices;
        _indices = indices;
        _meshes = new List<Mesh>(vertices.Count);
    }

    /// <summary>True once every mesh is ready or the upload has failed or been canceled.</summary>
    public bool IsCompleted => _disposed || Error is not null || _next == _vertices.Count;

    public Exception? Error { get; private set; }

    /// <summary>Hands the finished meshes to the caller, who then disposes them.</summary>
    public List<Mesh> TakeMeshes()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Error is not null) throw new InvalidOperationException("The mesh upload failed.", Error);
        if (!IsCompleted) throw new InvalidOperationException("The mesh upload hasn't finished.");

        var meshes = _meshes;
        _meshes = [];
        return meshes;
    }

    long IUploadJob.UploadNext()
    {
        try
        {
            var mesh = new Mesh(_gl, _vertices[_next], _indices);
            _meshes.Add(mesh);
            _next++;
            return mesh.VertexBytes;
        }
        catch (Exception exception)
        {
            Error = exception;
            return 0;
        }
    }

    public void Dispose()
    {
        foreach (var mesh in _meshes)
        {
            mesh.Dispose();
        }

        _meshes.Clear();
        _disposed = true;
    }
}
