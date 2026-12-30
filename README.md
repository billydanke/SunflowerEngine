# SunflowerEngine

## About

This is the base 3D rendering engine used for (ideally) a planetary RTS and likely more projects down the road.

## Projects

| Project | Purpose |
| --- | --- |
| `Sunflower.Engine` | Window, rendering, camera and materials |
| `Sunflower.Simulation` | Entities, ticks, commands, threads and replays. No graphics code |
| `Sunflower.Planets` | Optional toolkit for games that take place on spheres |
| `Sunflower.Sandbox` | Demos, benchmarks, sample units and a sample planet recipe |
| `Sunflower.Tests` | All tests |

The engine and the simulation don't know about each other or about planets.

## Engine features

- **Main loop:** a fixed tick rate set through `ApplicationOptions`. `DroppedTime` reports any simulation time lost to slow frames.
- **Diagnostics:** `Log`, named CPU timings through `Profiler`, GPU timers, and OpenGL driver messages when `GraphicsDebugging` is on. The Sandbox turns that on in Debug builds.
- **Camera:** perspective and orthographic views with picking rays. Single draws outside the view are skipped. Instanced draws are not culled yet.
- **Materials:** a shader, textures and render state. Back faces are hidden unless a material is double sided.
- **Full-screen passes:** draw a scene off screen, then redraw it through a fragment shader.
- **Instancing:** position, rotation, uniform scale and color in 32 bytes per instance.
- **Mesh uploads:** `UploadMeshes` spreads large batches over several frames within `UploadBudget`.

Run the tests with `dotnet test`. The renderer tests need an OpenGL 4.6 driver.

## Simulation

`Sunflower.Simulation` has no graphics code, so a dedicated server can use it directly.

- **World:** entities are handles that stop working once the entity is destroyed. Each component type is stored in its own packed array.
- **Ticks:** `GameSimulation` runs commands and then systems, 10 times per second by default. Players change the world only through commands.
- **Threads:** `JobPool` splits a system's work across CPU cores. The result is the same for any number of threads.
- **Real time:** `SimulationRunner` gives the simulation its own thread. If ticks take too long the game slows down and reports the lost time, while rendering continues.
- **Snapshots:** `SnapshotBuffer` hands data to the renderer without either thread waiting.
- **Shared data:** `World.AddResource` attaches data that systems share, such as a map.
- **Nearby search:** `SpatialGrid` finds items around a point, on flat or curved worlds.
- **Replays:** recorded commands lead to the same checksum on the same build and kind of machine.

## Planets

The game supplies the shape through `IHeightSource` and the colors through `IPlanetPalette`. `Sunflower.Planets` does the rest:

- **Terrain:** `PlanetTerrain` stores heights and returns the position, normal and slope of the ground in any direction. The result matches the drawn triangles exactly.
- **Orbits:** `Orbit` and `PlanetSystem` place planets from the current time alone.
- **Rendering:** `PlanetRenderer`, `PlanetAtmosphere` and `PlanetOrbitCamera` are in `Sunflower.Planets.Rendering`. Nothing outside that namespace uses graphics types, so a server can load the same terrain.

`PlanetSurface` in the Sandbox is a sample recipe.

## Simulation demo and benchmark

The sample units follow the terrain in straight lines and search for enemies around them each tick. Pathfinding and collisions are not in place yet.

To time ticks for 10,000 to 100,000 units without opening a window, run:

```powershell
dotnet run --project Sunflower.Sandbox -c Release -- --benchmark-simulation
```

To see 10,000 units, which brighten when enemies are near, select the **Simulation** launch profile or run:

```powershell
dotnet run --project Sunflower.Sandbox -- --simulation
```

| Key or gesture | Action |
| --- | --- |
| Right-drag or `WASD` | Orbit around the planet |
| Scroll | Zoom |
| `L` | Toggle an overload that makes every tick take at least 150 ms |
| `V` | Toggle VSync |
| `Esc` | Exit |

The window title shows the tick, its duration, the time lost to slow ticks and the average frame time.

## Example Base Cube Sandbox

Open `SunflowerEngine.slnx` and run `Sunflower.Sandbox` with .NET 10 and an OpenGL 4.6 driver.

| Key | Action |
| --- | --- |
| `0` | Show the rotating cube |
| `1`, `2`, `3` | Show 1,000, 10,000, or 100,000 instances |
| `M` | Toggle motion in the instance field |
| `V` | Toggle VSync |
| `R` | Reset the camera |
| `WASD`, `Space`, `Left Ctrl` | Fly, rise, or descend |
| `Hold RMB` | Look around |
| `Esc` | Exit |

The window title shows the current scene, draw calls, average frame time, and latest completed GPU measurement.

## Planet sandbox

Select the **Planet** launch profile in Visual Studio or run:

```powershell
dotnet run --project Sunflower.Sandbox -- --planet
```

The camera starts in orbit over a snowy summit. Scroll in to follow the same point down toward the surface. Left-click the terrain to place a marker, and press `F` to center the camera on it before zooming back out.

The **Planet Editor** panel shows altitude, frame time, and terrain triangle count. Enter a seed and press Enter, or adjust mountain height, roughness, and the snow line. The current terrain stays visible while the new mesh builds. The camera and marker keep their surface coordinates when the replacement appears.

Use **Show atmosphere**, **Atmosphere height**, and **Density** to adjust the blue rim from orbit and the sky and haze near the surface. These controls update the atmosphere without regenerating terrain. Orbit toward the boundary between the day and night sides to see the sunset colors.

| Key or gesture | Action |
| --- | --- |
| Right-drag or `WASD` | Orbit around the planet |
| Scroll | Zoom between orbit and the surface |
| Left-click | Place or move the terrain marker |
| `F` | Center the camera on the marker |
| `R` | Reset the camera to the starting view |
| `Esc` | Exit |

## Solar system

Select the **Solar System** launch profile in Visual Studio. To reproduce a specific starting layout, run:

```powershell
dotnet run --project Sunflower.Sandbox -- --system 31415
```

Each system seed generates a star and 3–8 planets, including their terrain, atmospheres, orbit distances, and starting angles. Enter a seed and choose **Generate System**, or choose **Randomize** to generate a new layout.

Select a planet in the viewport or sidebar to center the camera on it. Right-drag or use `WASD` to orbit above, below, and around its orbital plane. Scroll to zoom, or use **Frame System** or `R` to bring the whole system into view. Generated planets start with visible atmospheres, and the central star has a warm halo.

Planets move along their orbits. Clear **Planets orbit** to hold them still. They also wait while one of them is being edited.

Choose **Edit Planet** to open the surface editor. The **Back to System** button and `Esc` return to the overview. Each planet keeps its edits and marker for the current session.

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

## Planet benchmark

```powershell
dotnet run --project Sunflower.Sandbox -c Release -- --benchmark-planet
```

This times the default planet at 1280 × 720 from orbit and from close to the surface. It also reports CPU submission time, skipped draws and the average time for each stage of the main loop.
