# Changelog

## [1.4.0] - 2026-10-26

- Hide the component from Unity's Add Component menu; install it from Mobile Expression Converter → Install Component in the avatar's Hierarchy context menu.
- Control NDMF preview with a start/stop button. Repurpose the existing checkbox as automatic preview on Android/iOS targets, enabled by default; automatic preview locks the button until unchecked. Manual preview is available on every build target.
- Select material slots independently on each mesh and assign Multiply or Additive to each selected slot. The default remains all supported slots using the mesh mode.
- Apply the same renderer-and-slot selection to static materials, material-switching animations and NDMF preview, preserving unselected slots even when they share a Material asset.
- Start selected-slot mode with all slots unchecked. List zero-based slot numbers, current material names and source shaders, including empty slots, and report missing selected slots. Mesh removal and replacement clean up unused slot settings.

## [1.3.0] - 2026-10-18

- Group component installation and update checks under the Mobile Expression Converter menu. Reuse an existing component without resetting its settings.
- Use one VPM update channel for every installation, including BOOTH imports, with VCC / ALCOM repository registration from the update window.
- Add NDMF Scene view preview, enabled by default, for selected face meshes and their individual processing modes, on Android/iOS editor targets; PC targets display the original appearance.
- Add an NDMF Preview toggle to NDMF preview controls and refresh the preview when settings or source resources change.
- Share texture preparation across preview modes and dispose generated preview resources without changing source assets.

## [1.2.0] - 2026-10-18

- Add a unified Face renderers list with one slot by default and controls to add or remove meshes.
- Select Multiply (recommended) or Additive independently for each mesh, including static materials and material-switching animations. New entries default to Multiply.
- Keep mesh/mode pairs together when removing entries and preserve older configurations' existing modes.
- Cache converted materials by source and mode so meshes sharing a material can use different shaders while reusing the prepared texture.
- Preserve existing single-renderer selections and allow the additional list to be used independently.
- Ignore empty and duplicate entries and validate every selected renderer. Automatic detection selects one mesh by default; additional meshes are added manually.

## [1.1.1] - 2026-10-11

- Convert static and animated expression materials together in the Transforming phase, before texture optimizers collect generated textures.
- Register generated build textures with NDMF's asset saver so optimizers that skip anonymous runtime textures can process them.
- Remove the late material restoration pass, which could reintroduce uncompressed textures after optimizers had cloned and compressed the materials.

## [1.1.0] - 2026-10-06

- Add a processing-mode selector: Multiply (recommended, default) or Additive.
- Apply the selected mode to static face materials and material-switching animations.
- Preserve Multiply behavior for existing components and keep Windows builds unchanged.
- Explain the selected mode in the English, Simplified Chinese, and Japanese Inspector.

## [1.0.0] - 2026-10-02

- Initial VPM release of Mobile Expression Converter.
- Convert supported lilToon / Poiyomi face materials to mobile Multiply materials during NDMF builds.
- Process face material-switching animations while preserving mesh and material-slot structure.
- Support automatic or manual face renderer selection and English, Simplified Chinese, and Japanese Inspector text.
- Declare VRChat SDK Avatars and NDMF dependencies and legacy Assets migration metadata.
- Publish a VPM repository listing and installation page through GitHub Pages.
- License the source under AGPL-3.0-only.

Known limitation: white tears and highlights may become faint or disappear. iOS device behavior has not been tested.
