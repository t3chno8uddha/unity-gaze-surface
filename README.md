# Gaze Surface Placement for Unity

Put something on a table using nothing but where the user is looking: no camera, no plane detection, no touch.
Made for Android AR glasses and phones that only have a motion sensor to go on.

The table is an **imaginary surface** a set distance below the eyes (about 0.4 m seated, 0.9 m standing). The
user looks down at a spot on it and holds still; a ring draws itself round on that spot, and when it's full the
placer fires `onPlaced` with a pose there, turned to face them. Put your content at that pose.

Also included: **3DoF head tracking** from Android's rotation-vector sensor, ready to drive a camera.

## Install

**Package Manager → + → Add package from git URL…**

```
https://github.com/t3chno8uddha/unity-gaze-surface.git
```

or add it to `Packages/manifest.json`:

```json
"com.t3chno8uddha.gaze-surface": "https://github.com/t3chno8uddha/unity-gaze-surface.git"
```

Needs the Input System package (`com.unity.inputsystem`), with Player Settings → Active Input Handling set to
*Input System Package* or *Both*, and uGUI (`com.unity.ugui`).

## Set up

1. **Head rig:** an empty object (the neck pivot) at eye height, with a **Gyro Head Pose** on it. Optionally add
   an **External Head Pose** too, with the gyro as its fallback, if the device's SDK can supply the head rotation.
2. **Camera:** a child of the rig, with a **Head Pose Driver** whose Source is the head pose.
3. **Placer:** a **Gaze Surface Placer** anywhere. Set Surface Below Eyes for how the user sits or stands, then
   hook up its events:
   - `onPlaced(Pose)`: move your content to the pose and show it. +Z points away from the user.
   - `onCleared()`: hide it again (after `Clear()`, e.g. from a "move it" button).
   - `onHint(string)`: show the text to the user (null means show nothing).

**Without code:** add a **Place Target** next to the placer and drop your object into Target. It's hidden until
placed, then put on the spot (its pivot on the surface; use Lift if the pivot is in its middle) and grown in.

**Reticle:** a **Gaze Reticle** shows a dot in the middle of the view, a ring that fills while the user holds
still, and the placer's hints in a Text. `GazeReticle.Create(placer, sprite, font)` builds one; or read
`PlaceProgress` (0..1) for your own.

## How it works

- **Head tracking:** `GyroHeadPose` reads Unity's `AttitudeSensor` (Android's fused gyro + accelerometer
  rotation vector) and converts it to Unity's left-handed, Y-up frame: `Euler(90,0,0) * (x, y, -z, -w)`.
  It waits for readings to settle (`settleSeconds`) before reporting Ready and takes "straight ahead" from the
  first settled one; with no sensor after `sensorTimeout` it reports Unavailable, with a message to show.
- **Screen rotation:** the Input System rotates attitude readings for the screen orientation on its own, but
  assumes every device is portrait by nature, so landscape-first devices (most AR glasses) come out a quarter
  turn off. `GyroHeadPose` switches that off on the device and uses Android's actual display rotation instead.
- **Placement:** the gaze ray from the camera is intersected with the surface plane; the hit counts while it
  stays within `holdRadius` for `dwellSeconds`.

## Limits

3DoF only: rotation, not position. Placed content stays put as the head turns, but moves with the user if they
lean or walk, and slow yaw drift can turn it over time; call `Clear()` and let them place it again. The surface
height is a guess: if the real table is higher or lower, the content floats above it or sinks into it.

## In the Editor

No sensor there: hold the **right mouse button** and move the mouse (or use the arrow keys) to look around. The
placer puts the content down on Play (`placeOnPlayInEditor`) and draws a faint surface; **R** clears, **P** places
straight ahead.
