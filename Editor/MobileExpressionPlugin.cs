// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (c) 2026 CQMHV

using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

[assembly: ExportsPlugin(typeof(MobileExpressionConverter.Editor.MobileExpressionPlugin))]

namespace MobileExpressionConverter.Editor
{
    internal sealed class BuildState
    {
        internal MobileExpressionSettings Settings;
        internal readonly List<ExpressionSource> Sources = new List<ExpressionSource>();
        internal readonly Dictionary<(Material, ExpressionProcessingMode), Material> ConvertedMaterials =
            new Dictionary<(Material, ExpressionProcessingMode), Material>();
        internal readonly HashSet<(Material, ExpressionProcessingMode)> FailedMaterials =
            new HashSet<(Material, ExpressionProcessingMode)>();
        internal readonly Dictionary<Material, Texture2D> PreparedTextures = new Dictionary<Material, Texture2D>();
    }

    internal sealed class ExpressionSource
    {
        internal SkinnedMeshRenderer Renderer;
        internal string RendererPath;
        internal int MaterialSlot;
        internal Material Material;
    }

    internal sealed class MobileExpressionPlugin : Plugin<MobileExpressionPlugin>
    {
        internal static string OutputShaderName(ExpressionProcessingMode mode) =>
            mode == ExpressionProcessingMode.Additive
                ? "VRChat/Mobile/Particles/Additive"
                : "VRChat/Mobile/Particles/Multiply";

        public override string QualifiedName => "com.mobile-expression-converter";
        public override string DisplayName => "Mobile Expression Converter";

        protected override void Configure()
        {
            InPhase(BuildPhase.Resolving).Run("Locate transparent expressions", Resolve);
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("nadena.dev.modular-avatar")
                .AfterPlugin("jp.lilxyzw.lilycalinventory")
                .BeforePlugin("com.github.kurotu.vrc-quest-tools")
                .Run("Convert particle expressions", Convert)
                .PreviewingWith(new MobileExpressionPreview());
            // Generate static and animated textures before optimizers collect materials. VQT
            // preserves supported mobile shaders; a late pass would restore cached materials
            // and discard textures or material copies produced by downstream optimizers.
        }

        internal static bool IsMobileTarget(BuildTarget target) =>
            target == BuildTarget.Android || target == BuildTarget.iOS;

        private static bool IsMobile => IsMobileTarget(EditorUserBuildSettings.activeBuildTarget);

        private static void Resolve(BuildContext context)
        {
            if (!IsMobile) return;
            var settings = context.AvatarRootObject.GetComponent<MobileExpressionSettings>();
            if (settings == null || !settings.enabled) return;
            var state = context.GetState<BuildState>();
            state.Settings = settings;
            var selectionError = GetSelectionError(settings);
            if (selectionError != null)
            {
                Fail(settings, selectionError);
                return;
            }
            foreach (var renderer in FindTargetRenderers(settings))
            {
                if (renderer.sharedMesh == null) continue;
                var slotError = GetMaterialSlotError(settings, renderer);
                if (slotError != null)
                {
                    Fail(settings, slotError);
                    continue;
                }
                var materials = renderer.sharedMaterials;
                for (var slot = 0; slot < materials.Length; slot++)
                {
                    ExpressionProcessingMode mode;
                    if (!settings.TryGetProcessingMode(renderer, slot, out mode)) continue;
                    if (!ParticleTextureConverter.IsTransparentExpression(materials[slot])) continue;
                    state.Sources.Add(new ExpressionSource
                    {
                        Renderer = renderer,
                        RendererPath = AnimationUtility.CalculateTransformPath(renderer.transform, context.AvatarRootObject.transform),
                        MaterialSlot = slot,
                        Material = materials[slot]
                    });
                }
            }
        }

        internal static bool IsBodyRenderer(SkinnedMeshRenderer renderer) =>
            renderer != null && string.Equals(renderer.name, "Body", StringComparison.OrdinalIgnoreCase);

        internal static IEnumerable<SkinnedMeshRenderer> FindBodyRenderers(GameObject avatar) =>
            avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(IsBodyRenderer);

        internal static string GetSelectionError(MobileExpressionSettings settings)
        {
            if (FindSelectedRenderers(settings).Any(renderer => !renderer.transform.IsChildOf(settings.transform)))
                return Texts.T("All selected face renderers must belong to this Avatar.",
                    "所有指定的脸部网格都必须位于当前 Avatar 根对象下。",
                    "指定するすべての顔レンダラーは、このアバター内にある必要があります。");
            return null;
        }

        internal static IEnumerable<SkinnedMeshRenderer> FindSelectedRenderers(MobileExpressionSettings settings) =>
            new[] { settings.faceRenderer }
                .Concat(settings.additionalFaceRenderers ?? Array.Empty<SkinnedMeshRenderer>())
                .Where(renderer => renderer != null)
                .Distinct();

        internal static string GetMaterialSlotError(MobileExpressionSettings settings, SkinnedMeshRenderer renderer)
        {
            var selection = settings.GetMaterialSlotSelection(renderer);
            if (selection == null || selection.slots == null) return null;
            var count = renderer.sharedMaterials.Length;
            foreach (var entry in selection.slots)
                if (entry != null && (entry.slot < 0 || entry.slot >= count))
                    return Texts.T("The selected material slot does not exist: ",
                        "指定的材质槽不存在：", "指定したマテリアルスロットが存在しません: ") + renderer.name + " [" + entry.slot + "]";
            return null;
        }

        internal static IEnumerable<SkinnedMeshRenderer> FindTargetRenderers(MobileExpressionSettings settings)
        {
            if (GetSelectionError(settings) != null) return Enumerable.Empty<SkinnedMeshRenderer>();
            var selected = FindSelectedRenderers(settings).ToArray();
            if (selected.Length != 0) return selected;
            var descriptor = settings.GetComponent<VRCAvatarDescriptor>();
            var face = descriptor != null ? descriptor.VisemeSkinnedMesh : null;
            if (face != null && face.sharedMesh != null && face.transform.IsChildOf(settings.transform))
                return new[] { face };
            return FindBodyRenderers(settings.gameObject).Where(renderer => renderer.sharedMesh != null).Take(1);
        }

        private static void Convert(BuildContext context)
        {
            if (!IsMobile) return;
            var state = context.GetState<BuildState>();
            if (state.Settings == null) return;
            ConvertAnimations(context);
            foreach (var source in state.Sources)
            {
                var renderer = source.Renderer;
                if (renderer == null || renderer.sharedMesh == null ||
                    !renderer.transform.IsChildOf(context.AvatarRootObject.transform) ||
                    !FindTargetRenderers(state.Settings).Contains(renderer))
                {
                    Fail(state.Settings, Texts.T("The selected face renderer changed during build: ",
                        "构建期间选定的脸部网格发生变化：", "ビルド中に選択した顔レンダラーが変更されました: ") + source.RendererPath);
                    continue;
                }
                var materials = renderer.sharedMaterials;
                var slot = source.MaterialSlot;
                if (slot >= materials.Length)
                {
                    Fail(renderer, Texts.T("The expression material slot changed during build: ",
                        "构建期间表情材质槽发生变化：", "ビルド中に表情マテリアルのスロットが変更されました: ") + slot);
                    continue;
                }
                Material replacement;
                ExpressionProcessingMode mode;
                if (!state.Settings.TryGetProcessingMode(renderer, slot, out mode)) continue;
                if (!TryConvertMaterial(context, state, source.Material, renderer,
                        mode, out replacement)) continue;
                // Replace exactly one existing slot; never assign a Mesh or change the array length.
                materials[slot] = replacement;
                renderer.sharedMaterials = materials;
            }
            if (state.ConvertedMaterials.Count == 0 && state.FailedMaterials.Count == 0)
                Warn(state.Settings, Texts.T("No supported transparent lilToon or Poiyomi material was found on the face renderer or its material animations.",
                    "未在脸部网格及其材质切换动画中找到支持转换的 lilToon 或 Poiyomi 透明材质。",
                    "顔メッシュとマテリアル切替アニメーションに変換可能な lilToon または Poiyomi の透過マテリアルが見つかりません。"));
        }

        private static bool TryConvertMaterial(BuildContext context, BuildState state, Material source, UnityEngine.Object owner,
            ExpressionProcessingMode mode, out Material replacement)
        {
            var key = (source, mode);
            if (state.ConvertedMaterials.TryGetValue(key, out replacement)) return true;
            if (state.FailedMaterials.Contains(key)) return false;
            var shaderName = OutputShaderName(mode);
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                state.FailedMaterials.Add(key);
                Fail(owner, Texts.T("The selected mobile particle shader is unavailable: ",
                    "所选移动端粒子 Shader 不可用：", "選択したモバイル用パーティクルシェーダーが使用できません: ") + shaderName);
                return false;
            }
            Texture2D texture;
            if (!state.PreparedTextures.TryGetValue(source, out texture))
            {
                string reason;
                if (!ParticleTextureConverter.TryPrepareTexture(source, out texture, out reason))
                {
                    state.FailedMaterials.Add(key);
                    Fail(owner, source.name + ": " + reason);
                    return false;
                }
                // Both modes share the prepared texture. Persist it so downstream texture
                // optimizers can process it instead of treating it as anonymous runtime data.
                context.AssetSaver.SaveAsset(texture);
                state.PreparedTextures.Add(source, texture);
                var approximation = ParticleTextureConverter.GetApproximationWarning(source);
                if (approximation != null) Warn(owner, source.name + ": " + approximation);
            }
            replacement = CreateMaterial(source, shader, texture);
            state.ConvertedMaterials.Add(key, replacement);
            return true;
        }

        private static void ConvertAnimations(BuildContext context)
        {
            // Activate animator services only after the platform/component checks. Requiring the extension
            // unconditionally in Configure would clone Windows controllers even when the pass does nothing.
            if (!IsMobile) return;
            var state = context.GetState<BuildState>();
            if (state.Settings == null || !state.Settings.enabled || GetSelectionError(state.Settings) != null) return;
            var targets = new HashSet<SkinnedMeshRenderer>(FindTargetRenderers(state.Settings));
            if (targets.Count == 0) return;
            var services = context.ActivateExtensionContextRecursive<AnimatorServicesContext>();
            try
            {
                foreach (var controller in services.ControllerContext.Controllers)
                {
                    var animator = controller.Key as Animator;
                    var animationRoot = animator != null ? animator.transform : context.AvatarRootTransform;
                    foreach (var clip in controller.Value.AllReachableNodes().OfType<VirtualClip>().ToArray())
                    {
                        foreach (var binding in clip.GetObjectCurveBindings().ToArray())
                        {
                            int slot;
                            if (!TryGetMaterialSlot(binding, out slot)) continue;
                            var obj = animationRoot == context.AvatarRootTransform
                                ? services.ObjectPathRemapper.GetObjectForPath(binding.path)
                                : (binding.path.Length == 0 ? animationRoot : animationRoot.Find(binding.path))?.gameObject;
                            var renderer = obj != null ? obj.GetComponent<SkinnedMeshRenderer>() : null;
                            if (renderer == null || !targets.Contains(renderer) || renderer.sharedMesh == null) continue;
                            ExpressionProcessingMode mode;
                            if (GetMaterialSlotError(state.Settings, renderer) != null ||
                                !state.Settings.TryGetProcessingMode(renderer, slot, out mode)) continue;
                            var frames = clip.GetObjectCurve(binding);
                            if (frames == null) continue;
                            // VirtualClip's arrays are cached. Copy before editing, then commit via SetObjectCurve.
                            var rewritten = (ObjectReferenceKeyframe[])frames.Clone();
                            var changed = false;
                            for (var index = 0; index < rewritten.Length; index++)
                            {
                                var material = rewritten[index].value as Material;
                                if (material == null) continue;
                                var source = material;
                                if (!ParticleTextureConverter.IsTransparentExpression(source))
                                    source = ObjectRegistry.GetReference(material).Object as Material;
                                if (!ParticleTextureConverter.IsTransparentExpression(source)) continue;
                                if (slot >= renderer.sharedMaterials.Length)
                                {
                                    Fail(renderer, Texts.T("The animated expression material slot does not exist: ",
                                        "材质切换动画引用的表情材质槽不存在：",
                                        "マテリアル切替アニメーションのスロットが存在しません: ") + binding.propertyName);
                                    break;
                                }
                                Material replacement;
                                if (!TryConvertMaterial(context, state, source, renderer,
                                        mode, out replacement)) continue;
                                if (rewritten[index].value == replacement) continue;
                                rewritten[index].value = replacement;
                                changed = true;
                            }
                            if (changed) clip.SetObjectCurve(binding, rewritten);
                        }
                    }
                }
            }
            finally
            {
                context.DeactivateExtensionContext<AnimatorServicesContext>();
                context.DeactivateExtensionContext<VirtualControllerContext>();
            }
        }

        private static bool TryGetMaterialSlot(EditorCurveBinding binding, out int slot)
        {
            const string prefix = "m_Materials.Array.data[";
            slot = -1;
            return binding.type != null && typeof(Renderer).IsAssignableFrom(binding.type) &&
                binding.propertyName.StartsWith(prefix, StringComparison.Ordinal) &&
                binding.propertyName.EndsWith("]", StringComparison.Ordinal) &&
                int.TryParse(binding.propertyName.Substring(prefix.Length,
                    binding.propertyName.Length - prefix.Length - 1), out slot) && slot >= 0;
        }

        internal static Material CreateMaterial(Material source, Shader shader, Texture2D prepared)
        {
            // Create a fresh material so desktop VRCFallback override tags are not inherited.
            var modeName = shader.name.Substring(shader.name.LastIndexOf('/') + 1);
            var result = new Material(shader) { name = source.name + " (Mobile " + modeName + ")" };
            result.mainTexture = prepared != null ? prepared : FindMainTextureAsset(source);
            if (result.HasProperty("_Color"))
                result.SetColor("_Color", prepared == null ? SourceTint(source) : Color.white);
            var property = source.HasProperty("_MainTex") ? "_MainTex" : "_BaseMap";
            if (source.HasProperty(property))
            {
                result.mainTextureScale = source.GetTextureScale(property);
                result.mainTextureOffset = source.GetTextureOffset(property);
            }
            return result;
        }

        internal static Texture FindMainTextureAsset(Material material)
        {
            if (material == null) return null;
            if (material.HasProperty("_MainTex") && material.GetTexture("_MainTex") != null)
                return material.GetTexture("_MainTex");
            return material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
        }

        internal static Color SourceTint(Material material)
        {
            if (material.HasProperty("_Color")) return material.GetColor("_Color");
            if (material.HasProperty("_BaseColor")) return material.GetColor("_BaseColor");
            return Color.white;
        }

        private static void Warn(UnityEngine.Object context, string message) =>
            Debug.LogWarning("[Mobile Expression Converter] " + message, context);

        private static void Fail(UnityEngine.Object context, string reason)
        {
            const string key = "Mobile particle expression conversion failed for {0}: {1}";
            Texts.T(key, "移动端粒子表情转换失败（{0}）：{1}",
                "モバイル用パーティクル表情の変換に失敗しました（{0}）: {1}");
            ErrorReport.ReportError(Texts.NdmfLocalizer, ErrorSeverity.Error, key, context.name, reason, context);
        }
    }
}
