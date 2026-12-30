using System.Numerics;
using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

public sealed class ShaderProgram : IDisposable
{
    private readonly GL _gl;
    private readonly Dictionary<string, uint> _textureUnits = [];
    private uint _handle;

    internal ShaderProgram(GL gl, string vertexSource, string fragmentSource)
    {
        _gl = gl;
        uint vertex = Compile(gl, ShaderType.VertexShader, vertexSource);
        uint fragment = 0;

        try
        {
            fragment = Compile(gl, ShaderType.FragmentShader, fragmentSource);
            _handle = gl.CreateProgram();

            gl.AttachShader(_handle, vertex);
            gl.AttachShader(_handle, fragment);
            gl.LinkProgram(_handle);
            gl.GetProgram(_handle, ProgramPropertyARB.LinkStatus, out int linked);
            if (linked == 0) throw new InvalidOperationException($"Could not link the shader program:\n{gl.GetProgramInfoLog(_handle)}");

            gl.DetachShader(_handle, vertex);
            gl.DetachShader(_handle, fragment);
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            if (fragment != 0) gl.DeleteShader(fragment);
            gl.DeleteShader(vertex);
        }
    }

    internal void Use() => _gl.UseProgram(_handle);

    public int GetUniformLocation(string name) => _gl.GetUniformLocation(_handle, name);

    /// <summary>Returns the texture unit reserved for a sampler, reserving one on first use.</summary>
    internal uint GetTextureUnit(string sampler)
    {
        if (_textureUnits.TryGetValue(sampler, out uint unit)) return unit;

        int location = GetUniformLocation(sampler);
        if (location < 0) throw new ArgumentException($"The shader doesn't use a sampler named {sampler}.", nameof(sampler));

        unit = (uint)_textureUnits.Count;
        _gl.ProgramUniform1(_handle, location, (int)unit);
        _textureUnits.Add(sampler, unit);
        return unit;
    }

    public unsafe void SetMatrix(int location, Matrix4x4 matrix)
    {
        // GLSL reads the row-major System.Numerics data as the corresponding column-vector matrix.
        _gl.ProgramUniformMatrix4(_handle, location, 1, false, &matrix.M11);
    }

    /// <summary>Sets a mat3 from the upper-left part of a matrix.</summary>
    internal unsafe void SetMatrix3(int location, in Matrix4x4 matrix)
    {
        float* values = stackalloc float[9]
        {
            matrix.M11, matrix.M12, matrix.M13,
            matrix.M21, matrix.M22, matrix.M23,
            matrix.M31, matrix.M32, matrix.M33
        };
        _gl.ProgramUniformMatrix3(_handle, location, 1, false, values);
    }

    public void SetVector(int location, Vector3 value) => _gl.ProgramUniform3(_handle, location, value.X, value.Y, value.Z);

    public void SetBoolean(int location, bool value) => _gl.ProgramUniform1(_handle, location, value ? 1 : 0);

    public void SetFloat(int location, float value) => _gl.ProgramUniform1(_handle, location, value);

    public void Dispose()
    {
        if (_handle != 0)
        {
            _gl.DeleteProgram(_handle);
            _handle = 0;
        }
    }

    private static uint Compile(GL gl, ShaderType type, string source)
    {
        uint shader = gl.CreateShader(type);

        try
        {
            gl.ShaderSource(shader, source);
            gl.CompileShader(shader);
            gl.GetShader(shader, ShaderParameterName.CompileStatus, out int compiled);
            if (compiled == 0) throw new InvalidOperationException($"Could not compile {type}:\n{gl.GetShaderInfoLog(shader)}");

            return shader;
        }
        catch
        {
            gl.DeleteShader(shader);
            throw;
        }
    }
}
