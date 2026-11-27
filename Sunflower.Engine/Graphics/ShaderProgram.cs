using System.Numerics;
using Silk.NET.OpenGL;

namespace Sunflower.Engine.Graphics;

public sealed class ShaderProgram : IDisposable
{
    private readonly GL _gl;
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
            if (linked == 0)
            {
                throw new InvalidOperationException($"Could not link the shader program:\n{gl.GetProgramInfoLog(_handle)}");
            }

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
            if (fragment != 0)
            {
                gl.DeleteShader(fragment);
            }

            gl.DeleteShader(vertex);
        }
    }

    public void Use() => _gl.UseProgram(_handle);

    public int GetUniformLocation(string name) => _gl.GetUniformLocation(_handle, name);

    public unsafe void SetMatrix(int location, Matrix4x4 matrix)
    {
        // GLSL reads the row-major System.Numerics data as the corresponding column-vector matrix.
        _gl.UniformMatrix4(location, 1, false, &matrix.M11);
    }

    public void SetVector(int location, Vector3 value) => _gl.Uniform3(location, value.X, value.Y, value.Z);

    public void SetBoolean(int location, bool value) => _gl.Uniform1(location, value ? 1 : 0);

    public void SetFloat(int location, float value) => _gl.Uniform1(location, value);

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
            if (compiled == 0)
            {
                throw new InvalidOperationException($"Could not compile {type}:\n{gl.GetShaderInfoLog(shader)}");
            }

            return shader;
        }
        catch
        {
            gl.DeleteShader(shader);
            throw;
        }
    }
}
