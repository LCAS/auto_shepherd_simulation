# AutoShepherd Exhibition Dashboard

## Persistent architecture

`Assets/Scenes/Field Simulation.unity` remains the source of truth. No dashboard generation command is required.

`ProjectSettings/EditorBuildSettings.asset` now lists `Field Simulation.unity` first, so standalone builds launch the scene that actually contains the simulation and dashboard. `SampleScene` remains available as a secondary scene.

`DashboardRoot` contains the persistent `DashboardCanvas`, six serialized presentation modes, the `PresentationController`, `TelemetryProvider`, `DisplayConfiguration`, and the Display 2/3 feed canvases. The existing tracking cameras and RenderTextures are unchanged as simulation capture sources.

Runtime responsibilities are separated across:

- `AutoShepherdPresentationController`: unscaled mode timing, crossfades, and progress-bar synchronization.
- `AutoShepherdModeView`: compact summaries and analytical metric bindings.
- `AutoShepherdFlockAnalysis`: one shared sheep/dog sampling pass, clustering, measured flock statistics, target metrics, and bounded dispersion history.
- `AutoShepherdTelemetryProvider`: serialized facade exposing shared flock analysis and estimated platform energy to presentation code.
- `AutoShepherdPlatformEnergyTelemetry`: simulation-time energy estimates, planar distance proxies, and once-only objective energy records.
- `AutoShepherdDispersionGraph`: native clipped uGUI mesh graph used only by Dual Perspective.
- `AutoShepherdTargetObjectiveController`: recurring target completion and valid relocation.
- `AutoShepherdGoalVisual`: flat, non-colliding yellow ground disk using the objective radius.
- `AutoShepherdExhibitionRuntime`: Display 1/2/3, fullscreen startup, background execution, and F11.
- `AutoShepherdBrandingController`: optional supplied branding sprites; missing assets leave immersive logo targets hidden.

## Presentation refinement

The five active modes and their default durations are preserved:

- Dual Perspective Dashboard: 20 seconds.
- Aerial Immersive View: 20 seconds.
- Ground Immersive View: 20 seconds.
- Aerial Analytical View: 20 seconds.
- Ground Analytical View: 20 seconds.

The progress bar is a 5-pixel non-interactive uGUI fill at the bottom of the canvas. It uses `Time.unscaledDeltaTime`, resets at mode activation, reaches full during the crossfade, and never shows a handle, percentage, or countdown.

Typography is serialized at larger exhibition sizes: project title 48, presentation titles 34, camera titles 30, descriptions 20, analytical labels 20, values 24, and graph labels 16-22. The bundled Liberation Sans SDF asset is used consistently. Auto-sizing is disabled.

The Dual Perspective mode contains both camera feeds, a compact summary, and three 120-second flock-statistic graphs. Analytical modes use distinct metric sets rather than repeating the old telemetry table. Immersive modes remain camera-only apart from optional corner branding and the global progress and energy footer.

If `Assets/branding/` is populated later, assign light/dark Sprite assets to `DashboardRoot/AutoShepherdBrandingController`. The current repository did not contain that folder or official AutoShepherd artwork, so no fabricated logo was added.

## Dispersion graph

`AutoShepherdDispersionGraph` generates native UI geometry through `MaskableGraphic` and `VertexHelper`. It does not create PNGs or screenshots. The plot is inside a `RectMask2D`, has internal padding, grid lines, a green line, and a restrained area fill. Every point is clamped to the plot rectangle before geometry is emitted.

The history is collected continuously by `AutoShepherdFlockAnalysis`, even while another mode is active. It samples at 2 Hz and retains approximately 120 seconds. The displayed value is the root-mean-square horizontal distance from the global flock centroid:

`dispersion = sqrt((1/N) * sum((x_i - x_bar)^2 + (z_i - z_bar)^2))`

The graph maximum uses a stable rounded upper bound derived from the current rolling window, rather than a per-frame pixel or image redraw.

## Flock statistics

The shared analysis uses the same spatial intent as `Control`:

- Clusters are connected components of sheep whose horizontal separation is at most `clusterJoinDistance` (4 m by default), seeded by a minimum neighbourhood of `clusterMinimumCorePoints` (3 by default). Isolated sheep count as singleton clusters when no dense cluster is found.
- **Cohesion radius** is the mean horizontal distance from sheep to the global flock centroid. It is a measured spatial statistic, not the configured boid cohesion weight.
- **Separation gap** is the mean nearest-neighbour horizontal distance for sheep that have a neighbour.
- **Global alignment** is the magnitude of the sum of normalized sampled sheep velocity directions divided by the number of velocity samples, bounded to 0-1.
- **Mean sheep velocity** is sampled horizontal displacement divided by sample interval.
- **Proximity speed multiplier** is the mean of each sheep's bounded robot-proximity movement multiplier.
- Target percentages use actual horizontal distances to the target centre.

These calculations are shared by both analytical modes and do not alter the existing `Control` algorithm.

## Recurring target objectives

`Goal` now has `AutoShepherdTargetObjectiveController` and `AutoShepherdGoalVisual`. Defaults are:

- Primary target proportion: `0.60`.
- Extended target proportion: `0.80`.
- Outer tolerance multiplier: `1.50`.
- Target radius: `7.5 m`, one-and-a-half times the previous 5 m radius.
- Completion confirmation: immediate (`0 s`).
- Relocation delay: `0.5 s`.
- Minimum target displacement: `10 m`.
- Fence clearance: `1 m`.
- Maximum relocation samples: `300`.
- Recurring objectives: enabled.

An objective completes only when at least `ceil(0.6 * N)` active sheep are within the primary radius and at least `ceil(0.8 * N)` active sheep are within `1.5 * R`. Distances are horizontal X/Z distances and zero active sheep cannot complete an objective. The target is teleported only after a bounded random sample passes the actual `FenceManager` polygon, clearance, surface projection, minimum displacement, and immediate-satisfaction checks. Sheep and robot dogs are never reset.

`CompletedObjectives` increments once per completion. If a valid relocation cannot be found, the current target is retained and relocation is retried after a cooldown without incrementing the counter again. The overall simulation elapsed time is not reset. Disable `enableRecurringObjectives` on the target component for fixed-target research runs.

The goal visual is a flat X/Z disk with a 0.02 m surface offset, no collider, and the same serialized radius as the completion calculations. It is projected to the configured FenceManager surface at startup and after relocation.

## Estimated platform energy

`AutoShepherdPlatformEnergyTelemetry` is attached to the always-active `TelemetryProvider` in `Field Simulation.unity`. Every presentation mode shares the footer showing run time, robot energy (est.), and drone energy (est.) as separate cumulative Wh values, switching to kWh at 1000 Wh. No combined-energy or mean-per-gathering value is shown. Objective records keep separate robot and drone accumulators and finalize only from the authoritative completion event; replacing an active objective does not add a successful record.

Energy is an illustrative estimate, not electrical telemetry. Each simulation frame independently integrates `energyWh += powerW * Time.deltaTime / 3600`. The robot model is `40 W idle + 200 W * normalizedSpeed^0.8`, with speed normalized to 5 m/s, a maximum of 250 W, and up to 12 W from measured turning rate. It uses dog-transform X/Z displacement and rotation, never target requests or animation state. A physically stationary dog therefore stays near 40 W even when it receives repeated movement commands. One-frame recovery teleports reset the movement baseline.

With no separate drone entity, the aerial model treats `Camera-Drone` as the observation platform and assumes it remains airborne while dashboard views change. Its estimate is `100 W hover + 0.7 W/m altitude + 2 W/(m/s) horizontal speed + 10 W/(m/s) positive climb`, with each activity contribution bounded and total power capped at 220 W. Altitude is measured above a downward-raycast terrain surface (or active Unity Terrain); horizontal transform movement and terrain-relative climb are measured independently. Camera FOV/zoom changes do not affect the estimate. Large artificial repositioning is excluded from movement and climb samples. These defaults are for the exhibition narrative, not battery-life or scientific claims; no battery depletion or charging is modelled.

## Sheep proximity response

`SheepController` now exposes a configurable robot-proximity speed response:

- `enableRobotProximitySpeedResponse`: enabled by default.
- `robotInfluenceRadius`: 20 m.
- `robotCloseProximityRadius`: 5 m.
- `maximumProximitySpeedMultiplier`: 1.35x.
- `proximitySpeedResponse`: 4, used for frame-rate-independent exponential smoothing.
- `proximitySpeedCurve`: editable 0-1 response curve.

The nearest active object tagged `Dog` determines the response. Outside the influence radius, the target multiplier is 1.0. Inside it, the curve produces a bounded multiplier that is smoothly approached and released. It affects actual velocity clamping, not only animation playback, and remains compatible with existing flocking, fence collision, ground following, and animation logic.

## Debug marker projection

`Control` now projects blue cluster-boundary markers and pink candidate/chosen robot markers with a bounded non-allocating downward raycast. Sheep, dog, fence, goal, and debug-root colliders are rejected. A marker is hidden when no valid ground surface is found rather than falling back to an elevated sheep or robot Y coordinate. The existing `debugGroundLayerMask`, probe height/distance, and small surface offset remain Inspector-configurable.

The persistent fence failure was caused by the active `Sheepdog yellow` prefab serializing `CreatureMover.m_Space` as `Space.World`, while `DogController` always supplied axis `(0, 1)`. The mover therefore displaced the dog along world +Z instead of toward the planner's waypoint. The prefab now uses `Space.Self`, so the movement vector follows the target. An additional execution-layer issue was that neither `DogController.SetTarget` nor `CreatureMover` enforced the field boundary; manual input called `CreatureMover.SetInput` directly, and planned paths checked only the robot centre.

The final target gate now checks the padded YAML polygon, direct fence ray, and the scaled dog capsule before `DogController` accepts a destination. `CreatureMover` repeats that validation on every proposed `CharacterController.Move` displacement and blocks unsafe steps, including manual-input movement. The active root is scaled 2x; its 0.5 m capsule radius plus 0.08 m skin width yields about 1.16 m physical radius. Effective padding now includes that live scaled footprint plus the configurable 1 m clearance, rather than the old 1.6 m estimate.

A* validates every route segment against the same polygon, fence ray, and swept capsule. When blocked, `Control` selects an inward-offset point at least 5 m along the ordered boundary toward the targeted cluster, retains that cursor/side, and holds each accepted waypoint until reached. A capsule- or padded-polygon-only rejection can seed from the nearest polygon edge even when the centerline ray misses the fence. Repeated movement rejection or a 1.2 s waypoint timeout increases lookahead, and the other boundary direction remains available if the selected side has no valid candidate. Boundary mode exits only after at least 2 m of actual dog movement and a fully executable route to the shepherding target. Rate-limited diagnostics report the obstructing polygon segment, intended cluster, left/right direction, exact accepted target, fence clearance, progress, remaining route, and segment rejection reason. The red target marker is updated from `DogController.CurrentTarget` only after acceptance.

`Control` also detects insufficient movement progress while a meaningful target is active and selects a reachable recovery point toward the field interior, with configurable sample, duration, distance, and cooldown values. Recovery never teleports the robot.

The robot reliability parameters are `stuckSampleInterval` (0.5 s), `stuckRecoveryDuration` (2 s), `recoveryDistance` (5 m), and `recoveryCooldown` (3 s). The final target is validated against the eroded fence polygon and its direct path is checked for fence intersections before it is sent to `DogController`.

## Displays and standalone operation

- Display 1: enabled no-geometry `PresentationCamera` plus dashboard canvas.
- Display 2: `Camera-Dog-ThirdPerson` RenderTexture and `DogDisplayCanvas`.
- Display 3: `Camera-Drone` RenderTexture and `DroneDisplayCanvas`.

Standalone settings use 1920x1080 fallback dimensions, native fullscreen-window mode, background execution, and F11 for fullscreen/windowed switching. `Field Simulation.unity` is included in `EditorBuildSettings`. Additional displays are activated only when available; one-monitor operation remains valid.

## Verification

Verified:

- Unity `6000.0.76f1` / URP `17.0.4` and the persistent scene were verified before the latest energy and boundary-following edits; those latest changes still require a Unity compile/test pass.
- Five presentation modes remain serialized at 20 seconds each.
- The progress bar, graph, shared analysis, target objective, and analytical metric objects are serialized in the scene.
- Existing camera outputs and Display 1/2/3 architecture remain present.
- No visible pause, reset, speed, fullscreen, settings, or graph-control UI was added.
- The target objective component is attached to the existing Goal prefab instance with the requested defaults.
- `Field Simulation.unity` is the first enabled build scene, correcting the previous “compiled but unchanged” standalone launch path.
- The runtime emits one `[AutoShepherdRuntime]` startup summary containing the active scene, mode count, feed cameras, graph history provider, progress component, and goal thresholds.
- The previous 22-test EditMode suite passed before the activity-model and movement-layer changes.
- New EditMode checks cover independent activity models, command-only stationary behavior, camera zoom/climb, teleport exclusion, objective records, directional boundary following, corners, inaccessible padding, and off-path follower rejection. They still require execution after these changes.

A normal rendered Game-view check at 1280x720, 1920x1080, 2560x1440, 3840x2160, and a non-16:9 window remains unverified. The available headless URP Play-mode path previously produced native render-pass errors and a Unity SIGSEGV, so visual screenshots, long-running objective relocation, and physical multi-display activation still require a normal Unity Editor/player run.
