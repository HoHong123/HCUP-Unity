#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AssetReference 를 그대로 넘겨 IAssetSource · ICSharpAssetLeash 로 로드 · 조회 · 반납하는 확장 함수입니다.
 *
 * 주요 기능 ::
 * GetAsync / TryGet / Release (IAssetSource, Component 소유자) - 키는 AssetReference.RuntimeKey, 모드는 Addressable.
 * GetAsync / TryGet / Release (ICSharpAssetLeash, 순수 C# 소유자) - 같은 규칙.
 * ToAssetKey - AssetReference 를 HResource 키 문자열로 바꾼다 (GUID 또는 "GUID[하위 이름]").
 *
 * 사용법 ::
 * await spriteSource.GetAsync(this, skill.Icon); ... spriteSource.Release(this, skill.Icon);
 *
 * 주의 ::
 * AssetReference 자체의 LoadAssetAsync 는 쓰지 않는다. 인스턴스마다 핸들을 따로 들어 HResource 추적 밖에서 로드된다.
 * 비어 있는 참조는 빈 키가 되어 로더 규칙대로 null 을 돌려준다.
 * 같은 에셋을 주소 키와 GUID 키로 각각 부르면 서로 다른 key 로 점유된다.
 * =========================================================
 */
#endif

using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using HResource.Data;
using HResource.Subscription;

namespace HResource.Provider {
    public static class AssetReferenceSourceExtensions {
        #region Public - Key
        /// <summary> AssetReference 의 Addressables 키. 비어 있거나 GUID 가 잘못되면 빈 문자열. </summary>
        public static string ToAssetKey(this AssetReference reference) =>
            reference.RuntimeKeyIsValid() ? reference.RuntimeKey.ToString() : string.Empty;
        #endregion

        #region Public - Component Owner
        public static UniTask<TAsset> GetAsync<TAsset>(
            this IAssetSource<string, TAsset> source,
            Component owner,
            AssetReference reference,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst) =>
            source.GetAsync(owner, reference.ToAssetKey(), AssetLoadMode.Addressable, fetchMode);

        public static bool TryGet<TAsset>(this IAssetSource<string, TAsset> source, AssetReference reference, out TAsset asset) =>
            source.TryGet(reference.ToAssetKey(), out asset);

        public static bool Release<TAsset>(this IAssetSource<string, TAsset> source, Component owner, AssetReference reference) =>
            source.Release(owner, reference.ToAssetKey());
        #endregion

        #region Public - Plain Owner
        public static UniTask<TAsset> GetAsync<TAsset>(
            this ICSharpAssetLeash<string, TAsset> leash,
            AssetReference reference,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst) =>
            leash.GetAsync(reference.ToAssetKey(), AssetLoadMode.Addressable, fetchMode);

        public static bool TryGet<TAsset>(this ICSharpAssetLeash<string, TAsset> leash, AssetReference reference, out TAsset asset) =>
            leash.TryGet(reference.ToAssetKey(), out asset);

        public static bool Release<TAsset>(this ICSharpAssetLeash<string, TAsset> leash, AssetReference reference) =>
            leash.Release(reference.ToAssetKey());
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.07 최초 설계
 *
 * # 변경
 * - AssetReference 를 받는 GetAsync · TryGet · Release 를 IAssetSource (Component 소유자) 와 ICSharpAssetLeash (순수 C# 소유자) 에 더했다.
 * - 키는 RuntimeKey 문자열 (GUID 또는 "GUID[하위 이름]"), 모드는 Addressable 로 고정했다. HResource 본체는 고치지 않았다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-07): 데이터는 AssetReference 로 고르고 GUID 로 저장한다. Jason 쪽 로드 · 추적은 HResource 가 맡는다.
 *   호출마다 (string)reference.RuntimeKey 와 AssetLoadMode.Addressable 을 적지 않게 한다. 소유자는 호출마다 넘긴다 (사용자 결정).
 * - AddressableAssetLoader 가 키를 그대로 Addressables.LoadAssetAsync 에 넘기고, 카탈로그에 GUID 키가 들어 있어 본체 수정이 필요 없다.
 * =============================================================================
 */
#endif
