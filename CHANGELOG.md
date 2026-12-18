# Changelog

## [1.1.0]

- PlaceTarget: puts an object on the placed spot (grows it in), hides it when cleared. No code needed.
- GazeReticle: head-locked dot with a ring that fills while holding still, plus an optional hint line;
  GazeReticle.Create() builds one.

## [1.0.0]

- GazeSurfacePlacer: look at a spot on an imaginary surface below the eyes and hold still to place there
  (events for placed / cleared / what to tell the user; progress for a reticle; ring on the surface).
- 3DoF head tracking: GyroHeadPose (Android rotation sensor; settles before use, reports a missing sensor,
  corrects for the real display rotation), ExternalHeadPose (SDK-fed, falls back to the gyro), HeadPoseDriver.
- Editor: mouse look (right button / arrow keys), placed on Play, R to clear, P to place in front.
