// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (c) 2026 CQMHV

using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf.localization;
using nadena.dev.ndmf.ui;
using UnityEditor;
using UnityEngine;

namespace MobileExpressionConverter.Editor
{
    [CustomEditor(typeof(MobileExpressionSettings))]
    internal sealed class MobileExpressionSettingsEditor : UnityEditor.Editor
    {
        private void OnEnable()
        {
            LanguagePrefs.RegisterLanguageChangeCallback(this, editor => editor.Repaint());
            FillDetectedRenderer((MobileExpressionSettings)target);
        }

        internal static void FillDetectedRenderer(MobileExpressionSettings settings)
        {
            if (settings == null || MobileExpressionPlugin.FindSelectedRenderers(settings).Any() || EditorUtility.IsPersistent(settings)
                || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var candidates = MobileExpressionPlugin.FindTargetRenderers(settings)
                .Where(r => r.sharedMesh != null).ToArray();
            if (candidates.Length == 0) return;
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("faceRenderer").objectReferenceValue = candidates[0];
            var additional = serialized.FindProperty("additionalFaceRenderers");
            additional.arraySize = candidates.Length - 1;
            for (var index = 1; index < candidates.Length; index++)
                additional.GetArrayElementAtIndex(index - 1).objectReferenceValue = candidates[index];
            EnsureProcessingModes(serialized);
            serialized.ApplyModifiedProperties();
        }

        internal static void EnsureProcessingModes(SerializedObject serialized)
        {
            var modes = serialized.FindProperty("additionalProcessingModes");
            var previousSize = modes.arraySize;
            var count = serialized.FindProperty("additionalFaceRenderers").arraySize;
            if (modes.arraySize != count) modes.arraySize = count;
            for (var index = previousSize; index < modes.arraySize; index++)
                modes.GetArrayElementAtIndex(index).intValue = serialized.FindProperty("processingMode").intValue;
        }

        internal static void AddFaceRenderer(SerializedObject serialized)
        {
            EnsureProcessingModes(serialized);
            var additional = serialized.FindProperty("additionalFaceRenderers");
            var index = additional.arraySize;
            additional.arraySize++;
            additional.GetArrayElementAtIndex(index).objectReferenceValue = null;
            var modes = serialized.FindProperty("additionalProcessingModes");
            modes.arraySize = additional.arraySize;
            modes.GetArrayElementAtIndex(index).intValue = (int)ExpressionProcessingMode.Multiply;
        }

        internal static void RemoveFaceRenderer(SerializedObject serialized, int index)
        {
            EnsureProcessingModes(serialized);
            var additional = serialized.FindProperty("additionalFaceRenderers");
            var modes = serialized.FindProperty("additionalProcessingModes");
            if (additional.arraySize == 0) return;
            if (index == 0)
            {
                serialized.FindProperty("faceRenderer").objectReferenceValue =
                    additional.GetArrayElementAtIndex(0).objectReferenceValue;
                serialized.FindProperty("processingMode").intValue = modes.GetArrayElementAtIndex(0).intValue;
            }
            var additionalIndex = index == 0 ? 0 : index - 1;
            for (var next = additionalIndex + 1; next < additional.arraySize; next++)
            {
                additional.GetArrayElementAtIndex(next - 1).objectReferenceValue =
                    additional.GetArrayElementAtIndex(next).objectReferenceValue;
                modes.GetArrayElementAtIndex(next - 1).intValue = modes.GetArrayElementAtIndex(next).intValue;
            }
            additional.arraySize--;
            modes.arraySize--;
            RemoveUnusedSlotSelections(serialized);
        }

        internal static int FindSlotSelection(SerializedObject serialized, SkinnedMeshRenderer renderer)
        {
            var selections = serialized.FindProperty("materialSlotSelections");
            for (var index = 0; index < selections.arraySize; index++)
                if (selections.GetArrayElementAtIndex(index).FindPropertyRelative("renderer").objectReferenceValue == renderer)
                    return index;
            return -1;
        }

        internal static void SetSpecificSlots(SerializedObject serialized, SkinnedMeshRenderer renderer,
            bool specific)
        {
            if (renderer == null) return;
            var selections = serialized.FindProperty("materialSlotSelections");
            var index = FindSlotSelection(serialized, renderer);
            if (!specific)
            {
                if (index >= 0) selections.DeleteArrayElementAtIndex(index);
                return;
            }
            if (index >= 0) return;
            index = selections.arraySize++;
            var selection = selections.GetArrayElementAtIndex(index);
            selection.FindPropertyRelative("renderer").objectReferenceValue = renderer;
            selection.FindPropertyRelative("slots").arraySize = 0;
        }

        internal static void SetSlotEnabled(SerializedProperty selection, int slot, bool enabled,
            ExpressionProcessingMode mode)
        {
            var slots = selection.FindPropertyRelative("slots");
            for (var index = slots.arraySize - 1; index >= 0; index--)
            {
                if (slots.GetArrayElementAtIndex(index).FindPropertyRelative("slot").intValue != slot) continue;
                if (enabled) return;
                slots.DeleteArrayElementAtIndex(index);
            }
            if (!enabled) return;
            var added = slots.arraySize++;
            slots.GetArrayElementAtIndex(added).FindPropertyRelative("slot").intValue = slot;
            slots.GetArrayElementAtIndex(added).FindPropertyRelative("processingMode").intValue = (int)mode;
        }

        internal static void RemoveUnusedSlotSelections(SerializedObject serialized)
        {
            var renderers = new HashSet<Object> { serialized.FindProperty("faceRenderer").objectReferenceValue };
            var additional = serialized.FindProperty("additionalFaceRenderers");
            for (var index = 0; index < additional.arraySize; index++)
                renderers.Add(additional.GetArrayElementAtIndex(index).objectReferenceValue);
            var selections = serialized.FindProperty("materialSlotSelections");
            for (var index = selections.arraySize - 1; index >= 0; index--)
            {
                var renderer = selections.GetArrayElementAtIndex(index).FindPropertyRelative("renderer").objectReferenceValue;
                if (renderer == null || !renderers.Contains(renderer)) selections.DeleteArrayElementAtIndex(index);
            }
        }

        private void DrawMaterialSlots(SerializedProperty rendererProperty, SerializedProperty meshMode)
        {
            var renderer = rendererProperty.objectReferenceValue as SkinnedMeshRenderer;
            if (renderer == null)
            {
                DrawProcessingMode(meshMode);
                return;
            }
            var selectionIndex = FindSlotSelection(serializedObject, renderer);
            var current = selectionIndex >= 0 ? 1 : 0;
            var choice = EditorGUILayout.Popup(Texts.T("Material slots", "材质槽", "マテリアルスロット"), current,
                new[] { Texts.T("All supported slots", "全部支持的材质槽", "対応する全スロット"),
                    Texts.T("Selected slots", "指定材质槽", "指定したスロット") });
            if (choice != current)
            {
                SetSpecificSlots(serializedObject, renderer, choice == 1);
                selectionIndex = FindSlotSelection(serializedObject, renderer);
            }
            if (selectionIndex < 0)
            {
                DrawProcessingMode(meshMode);
                return;
            }
            var selection = serializedObject.FindProperty("materialSlotSelections").GetArrayElementAtIndex(selectionIndex);
            var slots = selection.FindPropertyRelative("slots");
            var materials = renderer.sharedMaterials;
            var indices = Enumerable.Range(0, materials.Length).Concat(
                Enumerable.Range(0, slots.arraySize).Select(i => slots.GetArrayElementAtIndex(i).FindPropertyRelative("slot").intValue))
                .Distinct().ToArray();
            foreach (var slot in indices)
            {
                slots = selection.FindPropertyRelative("slots");
                var selected = -1;
                for (var index = 0; index < slots.arraySize; index++)
                    if (slots.GetArrayElementAtIndex(index).FindPropertyRelative("slot").intValue == slot)
                    {
                        selected = index;
                        break;
                    }
                var materialName = slot < 0 || slot >= materials.Length
                    ? Texts.T("Missing slot", "槽不存在", "スロットが存在しません")
                    : materials[slot] != null ? materials[slot].name : Texts.T("None", "空材质", "なし");
                var enabled = EditorGUILayout.ToggleLeft("[" + slot + "] " + materialName, selected >= 0);
                var material = slot >= 0 && slot < materials.Length ? materials[slot] : null;
                var shaderName = material == null ? Texts.T("No material", "空材质", "マテリアルなし")
                    : material.shader != null ? material.shader.name : Texts.T("Missing shader", "着色器丢失", "シェーダーが見つかりません");
                using (new EditorGUI.IndentLevelScope())
                    EditorGUILayout.LabelField(new GUIContent(
                        Texts.T("Source shader: ", "原始着色器：", "元のシェーダー: ") + shaderName, shaderName),
                        EditorStyles.wordWrappedMiniLabel);
                if (enabled != (selected >= 0))
                {
                    SetSlotEnabled(selection, slot, enabled, (ExpressionProcessingMode)meshMode.intValue);
                    if (enabled) selected = selection.FindPropertyRelative("slots").arraySize - 1;
                }
                if (enabled)
                {
                    using (new EditorGUI.IndentLevelScope())
                        DrawProcessingMode(selection.FindPropertyRelative("slots").GetArrayElementAtIndex(selected)
                            .FindPropertyRelative("processingMode"));
                }
            }
            EditorGUILayout.HelpBox(Texts.T(
                "Slot numbers are zero-based. Selection follows this mesh and slot, including material-switching animations. Unchecked slots are unchanged.",
                "槽编号从 0 开始。选择对应当前网格和槽位，也适用于材质切换动画。未勾选的槽保持不变。",
                "スロット番号は0から始まります。このメッシュとスロットのマテリアル切替アニメーションにも適用されます。未選択のスロットは変更しません。"), MessageType.None);
        }

        private static void DrawProcessingMode(SerializedProperty property)
        {
            EditorGUI.BeginChangeCheck();
            var mode = EditorGUILayout.Popup(
                Texts.T("Processing mode", "处理模式", "処理モード"), property.intValue,
                new[] { Texts.T("Multiply (recommended)", "Multiply（推荐）", "Multiply（推奨）"), "Additive" });
            if (EditorGUI.EndChangeCheck()) property.intValue = mode;
        }

        private void DrawFaceRenderers()
        {
            var primary = serializedObject.FindProperty("faceRenderer");
            var additional = serializedObject.FindProperty("additionalFaceRenderers");
            var count = additional.arraySize + 1;
            var removeIndex = -1;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(Texts.T("Face renderers", "脸部网格", "顔レンダラー"), EditorStyles.boldLabel);
                for (var index = 0; index < count; index++)
                {
                    var property = index == 0 ? primary : additional.GetArrayElementAtIndex(index - 1);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PropertyField(property, new GUIContent(
                            Texts.T("Mesh ", "网格 ", "メッシュ ") + (index + 1)));
                        using (new EditorGUI.DisabledScope(count == 1))
                            if (GUILayout.Button(new GUIContent("−", Texts.T("Remove mesh", "移除网格", "メッシュを削除")), GUILayout.Width(24)))
                                removeIndex = index;
                    }
                    DrawMaterialSlots(property, index == 0 ? serializedObject.FindProperty("processingMode") :
                        serializedObject.FindProperty("additionalProcessingModes").GetArrayElementAtIndex(index - 1));
                }
                if (removeIndex >= 0) RemoveFaceRenderer(serializedObject, removeIndex);
                if (GUILayout.Button(Texts.T("Add mesh", "添加网格", "メッシュを追加")))
                    AddFaceRenderer(serializedObject);
                RemoveUnusedSlotSelections(serializedObject);
            }
        }

        private void DrawPreviewControls()
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("previewInEditor"), new GUIContent(Texts.T(
                "Auto preview on mobile targets", "移动端构建目标下自动预览", "モバイルターゲットで自動プレビュー")));
            serializedObject.ApplyModifiedProperties();
            var settings = (MobileExpressionSettings)target;
            var mobile = MobileExpressionPlugin.IsMobileTarget(EditorUserBuildSettings.activeBuildTarget);
            var automatic = settings.IsPreviewAutomatic(mobile);
            if (automatic && settings.enabled) MobileExpressionPreview.EnableGlobalPreview();
            var preview = settings.ShouldPreview(mobile);
            using (new EditorGUI.DisabledScope(automatic))
                if (GUILayout.Button(preview
                        ? Texts.T("Stop NDMF Preview", "关闭 NDMF 预览", "NDMF プレビューを終了")
                        : Texts.T("Start NDMF Preview", "开启 NDMF 预览", "NDMF プレビューを開始")))
                    MobileExpressionPreview.ToggleManualPreview(settings);
            EditorGUILayout.HelpBox(automatic ? Texts.T(
                "NDMF preview is automatically enabled on Android/iOS. Uncheck auto preview to use the preview button.",
                "Android/iOS 目标下已自动开启 NDMF 预览。取消勾选自动预览后，才可使用按钮切换。",
                "Android/iOS ターゲットで NDMF プレビューが自動的に有効です。自動プレビューをオフにするとボタンで切り替えられます。") : Texts.T(
                "Click to toggle NDMF preview on any build target. Auto preview locks the button only on Android/iOS targets.",
                "点击按钮可在任意构建目标下切换 NDMF 预览。自动预览仅在 Android/iOS 目标下锁定按钮。",
                "どのビルドターゲットでもボタンで NDMF プレビューを切り替えられます。自動プレビューは Android/iOS でのみボタンをロックします。"), MessageType.None);
        }

        public override void OnInspectorGUI()
        {
            LanguageSwitcher.DrawImmediate();
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(Texts.T(
                "Add this component to the Avatar root. Android/iOS builds convert transparent lilToon and Poiyomi face materials using the selected meshes, material slots and processing modes. PC builds are unaffected.",
                "将此组件添加到 Avatar 根对象。构建 Android/iOS 版本时，会按指定的网格、材质槽和处理模式转换脸部的 lilToon 和 Poiyomi 透明材质。PC 版本不受影响。",
                "アバターのルートに追加してください。Android/iOS ビルド時に指定したメッシュ・マテリアルスロット・処理モードで顔の lilToon・Poiyomi 透過マテリアルを変換します。PC 版には影響しません。"),
                MessageType.Info);
            serializedObject.Update();
            EnsureProcessingModes(serializedObject);
            DrawFaceRenderers();
            DrawPreviewControls();
            var settings = (MobileExpressionSettings)target;
            EditorGUILayout.HelpBox(Texts.T(
                "Detection selects one face mesh by default. Process all supported slots, or select specific slots and set their modes independently.",
                "默认自动识别一个脸部网格。可处理全部支持的材质槽，或指定槽位并分别选择处理模式。",
                "初期状態では顔メッシュを1つ検出します。対応する全スロット、または指定したスロットと個別の処理モードを選択できます。"),
                MessageType.None);
            EditorGUILayout.HelpBox(Texts.T(
                "Multiply is recommended for blush and shadows. Additive brightens the background for white tears and highlights; it cannot darken overlays and may overexpose bright areas.",
                "Multiply 推荐用于腮红和阴影；Additive 用于白色眼泪和高光，无法还原暗色叠加，亮部可能过曝。",
                "Multiply は頬染めや影に推奨します。Additive は白い涙やハイライト向けですが、暗い表現は再現できず、明部が白飛びする場合があります。"),
                MessageType.Info);
            var hasSelection = MobileExpressionPlugin.FindSelectedRenderers(settings).Any();
            if (!hasSelection)
                EditorGUILayout.HelpBox(Texts.T(
                    "No face mesh is assigned. Drag the correct mesh here, or click Detect face mesh to try again.",
                    "尚未填写脸部网格。请拖入正确的网格，或点击“识别脸部网格”重试。",
                    "顔メッシュが未設定です。正しいメッシュをドラッグするか、「顔メッシュを検出」で再試行してください。"), MessageType.Warning);
            if (!hasSelection && GUILayout.Button(Texts.T(
                "Detect face mesh", "识别脸部网格", "顔メッシュを検出")))
                FillDetectedRenderer(settings);
            var error = MobileExpressionPlugin.GetSelectionError(settings);
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            foreach (var renderer in MobileExpressionPlugin.FindTargetRenderers(settings))
            {
                var slotError = MobileExpressionPlugin.GetMaterialSlotError(settings, renderer);
                if (slotError != null) EditorGUILayout.HelpBox(slotError, MessageType.Error);
            }
            var count = MobileExpressionPlugin.FindTargetRenderers(settings)
                .Where(r => r.sharedMesh != null)
                .Sum(r => r.sharedMaterials.Where((material, slot) =>
                {
                    ExpressionProcessingMode mode;
                    return settings.TryGetProcessingMode(r, slot, out mode) && ParticleTextureConverter.IsTransparentExpression(material);
                }).Count());
            EditorGUILayout.LabelField(Texts.T("Static material slots to convert", "待转换的静态材质槽", "変換対象の静的マテリアルスロット"), count.ToString());
        }
    }
}
