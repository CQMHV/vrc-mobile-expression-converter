# Mobile Expression Converter

Adapt transparent facial effects for VRChat Android avatars with NDMF.

Mobile Expression Converter (MEC) converts supported lilToon and Poiyomi face materials to `VRChat/Mobile/Particles/Multiply` (default) or `VRChat/Mobile/Particles/Additive` during the avatar build. It also updates material-switching animations while preserving the mesh, UVs, bone weights, blendshapes, and material slot count and order.

**This is an approximate conversion.** Blush, blue shading, and other dark overlays work well with Multiply. Additive can display white tears and highlights, but brightens the background and cannot reproduce dark overlays.

## Installation with VCC / ALCOM

Open the [VPM installation page](https://cqmhv.github.io/vrc-mobile-expression-converter/) and click **Add to VCC / ALCOM**. You can also add this repository URL manually in the package manager:

```text
https://cqmhv.github.io/vrc-mobile-expression-converter/index.json
```

Add **Mobile Expression Converter** to an Avatar project. The manifest declares the SDK and NDMF dependencies. This repository also lists NDMF from its [official repository](https://vpm.nadena.dev/vpm.json), preserving upstream download URLs and checksums, so a separate NDMF repository is not required for VPM installation. The official VRChat repository supplies the SDK.

For manual installation, download the VPM ZIP from [Releases](https://github.com/CQMHV/vrc-mobile-expression-converter/releases/latest) and extract it to `Packages/com.cqmhv.mobile-expression-converter`. Install the required dependencies first. If upgrading from the old Assets distribution, remove `Assets/MobileExpressionConverter` before manual installation; VPM uses the legacy folder migration metadata to remove it automatically.

Releases also include an embedded `.unitypackage` for **Assets → Import Package → Custom Package**. Like the VPM ZIP, it installs to `Packages/com.cqmhv.mobile-expression-converter` and requires the SDK and NDMF dependencies to be installed first. Use one installation method. Remove the old Assets copy before importing manually.

The package includes the component source, documentation, and license. It does not bundle SDKs, shader packages, or avatar assets. There is no bundled legacy Assets copy.

### Tested environment

| Dependency | Tested version |
| --- | --- |
| Unity | 2022.3.22f1 |
| VRChat SDK Avatars | 3.10.5 |
| NDMF | 1.14.8 |

These are tested versions, not a claim of compatibility with earlier versions. Modular Avatar is not a direct dependency. The source lilToon or Poiyomi shaders must be available in your project; MEC does not directly reference their editor assemblies.

**VRCQuestTools (VQT)** is optional. It can convert the rest of your avatar's materials. MEC only adapts the selected face renderers and does not make the entire avatar Android-compatible by itself.

## Usage

1. In the Hierarchy, right-click the avatar root with a **VRC Avatar Descriptor** and choose **Mobile Expression Converter → Install Component**. You can also use Add Component.
2. Assign a mesh in the **Face renderers** list, which starts with one slot. Click **Add mesh** for more entries, or **−** to remove one. All assigned meshes must belong to the same avatar. Empty entries are ignored; if a mesh is listed more than once, its first entry is used.
3. Choose **Material slots** for each mesh: **All supported slots** uses the mesh's processing mode, while **Selected slots** lists the mesh's zero-based slot numbers, current material names and source shaders. All slots initially remain unchecked. Check the slots to process and choose **Multiply (recommended)** for blush and shadows or **Additive** for bright tears and highlights independently for each checked slot. Unchecked slots remain unchanged. Empty and opaque slots can also be selected for materials that appear only in animations. Unchecking every slot skips that mesh.
4. Select the **Android** build target and build your avatar normally. NDMF processes the build copy automatically.

When no meshes are assigned, MEC detects one mesh: the descriptor's **LipSync → Face Mesh**, or the first valid `Body` SkinnedMeshRenderer, case-insensitively, including inactive children. Add any other meshes manually. An existing manual selection is preserved, and older components keep their original single-mesh selection. Adding the component and editing the renderer list support Undo. The Inspector supports English, Simplified Chinese, and Japanese.

New mesh entries default to Multiply and all supported slots. Switching to selected slots starts with an empty selection. Selection belongs to a specific renderer and slot index, rather than a Material asset: reusing the same material on another slot or mesh does not select it. Material-switching animations follow their target renderer and slot. Slot numbers do not follow materials when you reorder the renderer's material list. Missing selected slots report an error instead of converting another slot. Removing or replacing a mesh removes its unused slot settings.

To check for a newer stable version, choose **Mobile Expression Converter → Check for Updates** from the Hierarchy context menu or GameObject menu. All editions, including BOOTH imports, use the same VPM repository. The window shows installed and latest versions and provides **Add repository to VCC / ALCOM** and **Copy repository URL**. Add the repository once, then select your project in VCC / ALCOM and install or update **Mobile Expression Converter**. The client manages the package update and dependencies.

## NDMF preview

Use the component's **Start NDMF Preview / Stop NDMF Preview** button to toggle the effect on any build target. **Auto preview on mobile targets** is enabled by default: on Android/iOS it automatically starts NDMF preview and disables the button. Uncheck this option to control preview with the button. On PC the button remains available regardless of this option. Manual preview is temporary editor state and resets on script reload; it is not saved to the avatar.

Each selected mesh or material slot uses its own processing mode. Changing mesh selections, slot selections, modes, source materials or textures refreshes the preview. Material switches visible in the editor are converted on the preview proxies; this does not simulate an entire Animator controller. Preview only replaces proxy materials, preserves mesh and material-slot structure, and releases generated materials and textures when disabled or rebuilt. Original assets and Windows builds remain unchanged. With VQT preview enabled, MEC's expression preview runs before VQT material conversion.

## Supported scope

- Transparent lilToon materials and Poiyomi **Fade / Transparent** materials on the selected face renderers and material slots.
- Material-switching animations, including nested BlendTrees, Override Controllers, and materials used only in animations.
- Main texture color and alpha, static alpha masks, and supported UV transforms.
- lilToon alpha mask modes 0–4, strength, and offset.
- Poiyomi Toon 9.3 / 10.0 parameters: default red-channel masks, strength, offset, inversion, ignored main-texture alpha, Alpha Mod, and Cutoff.

Opaque, Cutout, Poiyomi TransClipping, Additive, and Multiply source modes are not converted. MEC does not require specific avatar or blendshape names, or require the mesh to have blendshapes.

The original Prefab, Mesh, Material, Texture, AnimationClip, and AnimatorController assets are preserved. Windows builds skip conversion. Unrelated animation curves, opaque and null material references, and keyframe times are preserved.

Static and animated expression materials are converted together in NDMF's Transforming phase, after Modular Avatar / lilycalInventory and before VQT. Generated textures remain available to downstream texture optimizers, and MEC preserves their optimized material references. VQT 3.0 keeps supported mobile shaders by default. Plugins that create face material-switching animations must run before this conversion pass.

Meshes and individual slots can use different modes even when they share a source material. MEC caches output materials by source and mode, while sharing the prepared texture between modes. Material-switching animations use the mode of the renderer and slot they target.

## Limitations

Multiply uses alpha to control how strongly the texture color multiplies the rendered background. Alpha 0 leaves it unchanged; alpha 1 applies the full multiplication. It can darken the background, but cannot paint a bright white overlay. This is why white tears and highlights may become very faint or disappear. Additive uses `SrcAlpha One` blending to brighten the background. It can show bright white overlays, but cannot darken the background for shadows or dark blush, and bright areas may become overexposed. Both modes preserve the same supported color/alpha inputs; the original lilToon / Poiyomi lighting is not reproduced.

- Unlock Poiyomi materials before conversion.
- Unsupported Poiyomi settings, such as non-UV0 inputs, panning, stochastic sampling, dynamic alpha, special mask channels, and non-periodic mask UV mapping, report build errors.
- Additional color layers, emission, color adjustments, panning, and dissolve effects are not fully reproduced. Detected settings produce approximation warnings.
- Animation of texture, color, and shader parameters is not guaranteed to remain equivalent. Material object switching is supported.
- Inputs must be static Texture2D assets. A renderer outside the avatar or a material slot changed during the build reports an error.
- The code also runs for iOS targets, but **iOS device behavior has not been tested**.

Generated materials do not inherit the source material's `VRCFallback` override tag. The selected output shader must pass the SDK Android avatar shader whitelist check. See [VRChat Android content limitations](https://creators.vrchat.com/platforms/android/quest-content-limitations/) for platform restrictions.

## Validation

Editor checks cover Chocolat, Chiffon, Milk-Re, Shinano, and Mafuyu; full NDMF + VQT processing; material animations; shader whitelist validation; and preservation of source resources.

On October 2, 2026, the project owner reported that one processed avatar worked on an Android device. This confirms a real-device result for that avatar, without claiming that every avatar has been tested on hardware.

See [validation notes](docs/VALIDATION.md) for the verification scope and build stages.

## License

Copyright (c) 2026 CQMHV. Licensed under **GNU Affero General Public License version 3 only** (`AGPL-3.0-only`). See [LICENSE](LICENSE). This is not an "or any later version" grant.

## Releasing

Bump `package.json` and its release URL, update `CHANGELOG.md`, and run the **Release VPM package** workflow. Release assets are a VPM ZIP, an embedded UnityPackage, and `package.json`. Re-running the workflow for an existing version can add a missing UnityPackage using the already published ZIP without replacing published assets.

The Pages workflow uses the official `vrchat-community/template-package` website and `vrchat-community/package-list-action` renderer, following VRCLearn's distribution approach. Listing metadata lives in `.github/source.json`. The listing builder reads published release ZIPs to generate an index with SHA-256 checksums, retaining earlier versions. Checksums are part of the VPM index; there is no separate checksum release asset.

Each listing build also synchronizes the NDMF package entries from the official upstream index. The packages remain hosted upstream; NDMF binaries are not bundled into MEC. Upstream fetch or metadata validation failures stop deployment instead of publishing an incomplete dependency listing.
