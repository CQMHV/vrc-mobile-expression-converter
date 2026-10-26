// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (c) 2026 CQMHV

using System;
using nadena.dev.ndmf;
using UnityEngine;

namespace MobileExpressionConverter
{
    public enum ExpressionProcessingMode
    {
        Multiply = 0,
        Additive = 1
    }

    [Serializable]
    public sealed class MaterialSlotSettings
    {
        public int slot;
        public ExpressionProcessingMode processingMode = ExpressionProcessingMode.Multiply;
    }

    [Serializable]
    public sealed class MaterialSlotSelection
    {
        public SkinnedMeshRenderer renderer;
        public MaterialSlotSettings[] slots = new MaterialSlotSettings[0];
    }

    [AddComponentMenu("Mobile Expression Converter")]
    [DisallowMultipleComponent]
    public sealed class MobileExpressionSettings : MonoBehaviour, INDMFEditorOnly
    {
        [Tooltip("First entry in the Face renderers list. Leave all entries empty for Avatar Descriptor / Body detection.")]
        public SkinnedMeshRenderer faceRenderer;

        [Tooltip("Remaining entries in the Face renderers list. Each mesh uses its material slot selection; empty and duplicate entries are ignored.")]
        public SkinnedMeshRenderer[] additionalFaceRenderers = new SkinnedMeshRenderer[0];

        [Tooltip("Processing mode for the first mesh. Also preserves the mode of older mesh entries without a saved per-mesh mode.")]
        public ExpressionProcessingMode processingMode = ExpressionProcessingMode.Multiply;

        [Tooltip("Automatically enable NDMF preview on Android/iOS build targets and lock the preview button while automatic preview is active.")]
        public bool previewInEditor = true;

        [NonSerialized]
        public bool manualPreviewInEditor;

        public bool IsPreviewAutomatic(bool isMobileTarget) => previewInEditor && isMobileTarget;

        public bool ShouldPreview(bool isMobileTarget) => IsPreviewAutomatic(isMobileTarget) || manualPreviewInEditor;

        [HideInInspector]
        public ExpressionProcessingMode[] additionalProcessingModes = new ExpressionProcessingMode[0];

        [HideInInspector]
        [Tooltip("Explicit slot selections keyed by renderer. A mesh without an entry processes all supported slots using its mesh mode.")]
        public MaterialSlotSelection[] materialSlotSelections = new MaterialSlotSelection[0];

        public MaterialSlotSelection GetMaterialSlotSelection(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || materialSlotSelections == null) return null;
            foreach (var selection in materialSlotSelections)
                if (selection != null && selection.renderer == renderer) return selection;
            return null;
        }

        public bool TryGetProcessingMode(SkinnedMeshRenderer renderer, int slot, out ExpressionProcessingMode mode)
        {
            mode = GetProcessingMode(renderer);
            if (renderer == null || slot < 0) return false;
            var selection = GetMaterialSlotSelection(renderer);
            if (selection == null) return true;
            if (selection.slots == null) return false;
            foreach (var entry in selection.slots)
            {
                if (entry == null || entry.slot != slot) continue;
                mode = entry.processingMode;
                return true;
            }
            return false;
        }

        public ExpressionProcessingMode GetProcessingMode(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || renderer == faceRenderer || additionalFaceRenderers == null) return processingMode;
            for (var index = 0; index < additionalFaceRenderers.Length; index++)
            {
                if (additionalFaceRenderers[index] != renderer) continue;
                return additionalProcessingModes != null && index < additionalProcessingModes.Length
                    ? additionalProcessingModes[index] : processingMode;
            }
            return processingMode;
        }
    }
}
