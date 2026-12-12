#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * [AudioCatalogPreview] 드로어입니다. 필드 아래에 카탈로그 클립 목록을 접힌 목록으로 그립니다.
 *
 * 특징 / 지원기능 ::
 * + 첫 줄: 접힘 화살표 + 라벨 (항목 수) + 원래 필드 (AudioCatalogSO 또는 AssetReference 드로어).
 * + 펼치면 항목마다 uid 와 클립 이름. 클립 이름을 누르면 Project 창에서 위치를 보여줍니다.
 *
 * 주의사항 ::
 * + 접힘 상태는 SerializedProperty.isExpanded 를 씁니다 (기본 접힘).
 * + AssetReference 필드는 m_AssetGUID 로 카탈로그를 찾습니다. 다른 타입 필드에 붙이면 안내 문구만 그립니다.
 * =========================================================
 */
#endif

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using HAudio.Core;

namespace HAudio.Editor {
    [CustomPropertyDrawer(typeof(AudioCatalogPreviewAttribute))]
    public sealed class AudioCatalogPreviewDrawer : PropertyDrawer {
        #region Const
        const string ASSET_GUID_FIELD = "m_AssetGUID";
        const float ROW_SPACING = 2f;
        const float INDENT_WIDTH = 15f;
        const float UID_WIDTH = 90f;
        const string EMPTY_TEXT = "(empty)";
        const string UNSUPPORTED_TEXT = "[AudioCatalogPreview] supports AudioCatalogSO or AssetReference fields only.";
        #endregion

        #region Unity Drawer
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) {
            float line = EditorGUIUtility.singleLineHeight;
            if (!property.isExpanded) return line;

            AudioCatalogSO catalog = _ResolveCatalog(property);
            int rowCount = catalog == null || catalog.Entries.Count < 1 ? 1 : catalog.Entries.Count;
            return line + rowCount * (line + ROW_SPACING);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) {
            float line = EditorGUIUtility.singleLineHeight;
            float labelWidth = EditorGUIUtility.labelWidth;
            AudioCatalogSO catalog = _ResolveCatalog(property);
            if (!_IsSupported(property)) {
                EditorGUI.LabelField(position, label.text, UNSUPPORTED_TEXT);
                return;
            }

            string countText = catalog == null ? string.Empty : $" ({catalog.Entries.Count})";
            var foldoutLabel = new GUIContent(label.text + countText, label.tooltip);
            property.isExpanded = EditorGUI.Foldout(new Rect(position.x, position.y, labelWidth, line), property.isExpanded, foldoutLabel, true);
            EditorGUI.PropertyField(new Rect(position.x + labelWidth, position.y, position.width - labelWidth, line), property, GUIContent.none);
            if (!property.isExpanded) return;

            var rowRect = new Rect(position.x + INDENT_WIDTH, position.y + line + ROW_SPACING, position.width - INDENT_WIDTH, line);
            if (catalog == null || catalog.Entries.Count < 1) {
                EditorGUI.LabelField(rowRect, EMPTY_TEXT, EditorStyles.miniLabel);
                return;
            }

            IReadOnlyList<AudioCatalogSO.Entry> entries = catalog.Entries;
            for (int k = 0; k < entries.Count; k++) {
                _DrawEntry(rowRect, entries[k]);
                rowRect.y += line + ROW_SPACING;
            }
        }
        #endregion

        #region Private
        private static bool _IsSupported(SerializedProperty property) =>
            property.propertyType == SerializedPropertyType.ObjectReference || property.FindPropertyRelative(ASSET_GUID_FIELD) != null;

        private static AudioCatalogSO _ResolveCatalog(SerializedProperty property) {
            if (property.propertyType == SerializedPropertyType.ObjectReference) return property.objectReferenceValue as AudioCatalogSO;

            SerializedProperty guidProperty = property.FindPropertyRelative(ASSET_GUID_FIELD);
            if (guidProperty == null || string.IsNullOrEmpty(guidProperty.stringValue)) return null;

            string assetPath = AssetDatabase.GUIDToAssetPath(guidProperty.stringValue);
            return assetPath.Length > 0 ? AssetDatabase.LoadAssetAtPath<AudioCatalogSO>(assetPath) : null;
        }

        private static void _DrawEntry(Rect rowRect, AudioCatalogSO.Entry entry) {
            EditorGUI.LabelField(new Rect(rowRect.x, rowRect.y, UID_WIDTH, rowRect.height), entry.Uid.ToString(), EditorStyles.miniLabel);

            var clipRect = new Rect(rowRect.x + UID_WIDTH, rowRect.y, rowRect.width - UID_WIDTH, rowRect.height);
            AudioClip clip = entry.EditorClip;
            string clipName = clip != null ? clip.name : entry.EditorClipName;
            var content = new GUIContent(clipName.Length > 0 ? clipName : EMPTY_TEXT, AssetPreview.GetMiniTypeThumbnail(typeof(AudioClip)));
            if (GUI.Button(clipRect, content, EditorStyles.objectField) && clip != null) EditorGUIUtility.PingObject(clip);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.12 AudioCatalogPreviewDrawer.cs 베이스 코드 생성
 *
 * # 목적
 * - 사용자 요청 (2026-12-11): 카탈로그를 받는 객체의 인스펙터에서 카탈로그 클립 목록을 바로 본다.
 *
 * # 설계 메모
 * - 원래 필드는 EditorGUI.PropertyField 로 그린다. Unity 6 PropertyHandler 가 다음 드로어 (AssetReference 드로어 등) 로 넘긴다 (HSpritePreviewDrawer 와 같은 방식).
 * - 클립은 Entry.EditorClip (AssetDatabase) 로 찾는다. Addressables 로드는 하지 않는다.
 *
 * =============================================================================
 */
#endif
