#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 열거형 생성기 설정 에셋의 베이스입니다. 대상 SO 목록과 출력 설정을 가집니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 대상 목록 편집 (슬롯 추가 · 교체 · 삭제 · 비우기 · 중복 없는 추가).
 * + 출력 폴더 · 네임스페이스 · 열거형 이름.
 *
 * 주의사항 ::
 * + 파생은 구체 타입으로 선언해야 Unity 가 이 베이스의 필드를 직렬화합니다.
 * + 출력 폴더에 기본값을 두지 않습니다. 저작자가 게임 어셈블리 폴더를 명시합니다.
 *
 * 사용법 ::
 * + public sealed class AudioAuthoringSettingsSO : BaseEnumGeneratorSettingsSO<AudioCatalogSO> { ... }
 * =========================================================
 */
#endif

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using HDiagnosis.Logger;

namespace HUtil.Editor.EnumGenerator {
    public abstract class BaseEnumGeneratorSettingsSO<TCatalog> : ScriptableObject where TCatalog : ScriptableObject {
        #region Serialized
        [SerializeField]
        List<TCatalog> catalogs = new();
        [SerializeField]
        DefaultAsset outputFolder;
        [SerializeField]
        string namespaceName = string.Empty;
        [SerializeField]
        string enumTypeName = string.Empty;
        #endregion

        #region Properties
        public IReadOnlyList<TCatalog> Catalogs => catalogs;
        public DefaultAsset OutputFolder => outputFolder;
        public string NamespaceName => namespaceName;
        public string EnumTypeName => enumTypeName;
        public string OutputFolderPath => outputFolder ? AssetDatabase.GetAssetPath(outputFolder) : string.Empty;
        #endregion

        #region Constructors
        protected BaseEnumGeneratorSettingsSO(string defaultEnumTypeName) {
            enumTypeName = defaultEnumTypeName ?? string.Empty;
        }
        #endregion

        #region Public - Mutation
        public void SetOutputFolder(DefaultAsset value) => outputFolder = value;
        public void SetNamespaceName(string value) => namespaceName = value ?? string.Empty;
        public void SetEnumTypeName(string value) => enumTypeName = value ?? string.Empty;

        public void AddCatalogSlot() => catalogs.Add(null);
        public void ClearCatalogs() => catalogs.Clear();

        public void RemoveCatalogAt(int index) {
            if (index < 0 || index >= catalogs.Count) return;
            catalogs.RemoveAt(index);
        }

        public void SetCatalogAt(int index, TCatalog value) {
            if (index < 0 || index >= catalogs.Count) return;
            catalogs[index] = value;
        }

        /// <summary> 중복은 넣지 않는다. 실제로 추가했으면 true. </summary>
        public bool TryAddCatalog(TCatalog catalog) {
            if (!catalog) return false;
            if (catalogs.Contains(catalog)) return false;

            catalogs.Add(catalog);
            return true;
        }
        #endregion

        #region Protected - Lookup
        /// <summary>
        /// 프로젝트의 설정 에셋을 찾는다. 없으면 null.
        /// 2개 이상이면 어느 쪽이 정본인지 알 수 없으므로 경고하고 첫 번째를 쓴다.
        /// </summary>
        protected static TSettings FindFirst<TSettings>(string logTag) where TSettings : ScriptableObject {
            string[] guids = AssetDatabase.FindAssets($"t:{typeof(TSettings).Name}");
            if (guids == null || guids.Length < 1) return null;

            if (guids.Length > 1) {
                HLogger.Warning(
                    $"[{logTag}] Found {guids.Length} settings assets. Using the first one. " +
                    "Keep exactly one per project or the enum and the inspector dropdown will disagree.");
            }

            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            return AssetDatabase.LoadAssetAtPath<TSettings>(path);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 BaseEnumGeneratorSettingsSO.cs 베이스 코드 생성
 *
 * # 목적
 * - 열거형 생성기 슈퍼클래스의 설정 베이스. AudioAuthoringSettingsSO 의 필드 · 편집 API 를 제네릭으로 올렸다.
 *
 * # 설계 메모
 * - 필드 이름(catalogs, outputFolder, namespaceName, enumTypeName)을 오디오 설정과 같게 두어 기존 에셋 데이터가 그대로 읽힌다.
 * - 열거형 이름 기본값은 파생 생성자에서 받는다 (오디오 "AudioClips").
 *
 * =============================================================================
 */
#endif
