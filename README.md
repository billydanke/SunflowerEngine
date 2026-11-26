# SunflowerEngine

Open `SunflowerEngine.slnx` and run `Sunflower.Sandbox` with .NET 10 and an OpenGL 4.6 driver.

| Key | Action |
| --- | --- |
| `0` | Show the rotating cube |
| `1`, `2`, `3` | Show 1,000, 10,000, or 100,000 instances |
| `M` | Toggle motion in the instance field |
| `V` | Toggle VSync |
| `R` | Reset the camera |
| `WASD`, `Space`, `Left Ctrl` | Fly, rise, or descend |
| Hold right mouse | Look around |
| `Esc` | Exit |

The window title shows the current scene, draw calls, average frame time, and latest completed GPU measurement.

## 1440p benchmark

From the solution directory, run:

```powershell
dotnet run --project Sunflower.Sandbox -c Release -- --benchmark
```

The benchmark draws 100,000 cubes with one instanced scene draw call. It uses a fixed camera and a 2560 × 1440 render target with VSync disabled. Each case warms up for two seconds and collects timings for approximately four seconds. The moving case updates and uploads the instance transforms each frame.

Frame time includes the application loop and presentation. GPU scene time brackets the clear, transform upload when applicable, and scene draw. The preview is presented outside the GPU scene measurement.

### Initial Release baseline

One run on Intel Iris Xe Graphics with OpenGL driver 30.0.101.2079.

| Case | Median frame | P95 frame | Median GPU scene | P95 GPU scene |
| --- | ---: | ---: | ---: | ---: |
| Static | 3.64 ms | 4.29 ms | 3.26 ms | 3.92 ms |
| Moving | 5.16 ms | 6.34 ms | 4.69 ms | 5.76 ms |
