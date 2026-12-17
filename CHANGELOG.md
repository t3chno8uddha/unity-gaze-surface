# Changelog

## [1.0.0]

- GazeSurfacePlacer: look at a spot on an imaginary surface below the eyes and hold still to place there
  (events for placed / cleared / what to tell the user; progress for a reticle; ring on the surface).
- 3DoF head tracking: GyroHeadPose (Android rotation sensor; settles before use, reports a missing sensor,
  corrects for the real display rotation), ExternalHeadPose (SDK-fed, falls back to the gyro), HeadPoseDriver.
- Editor: mouse look (right button / arrow keys), placed on Play, R to clear, P to place in front.
