#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * RuntimeAnimatorController 전용 AssetReference 입니다. Addressables 가 기본으로 주지 않는 구상 타입이라 직접 둡니다.
 *
 * 사용법 ::
 * [SerializeField] AssetReferenceRuntimeAnimatorController field; 로 인스펙터에서 고르고, 키는 AssetReferenceSourceExtensions 로 HResource 에 넘깁니다.
 *
 * 주의 ::
 * 제네릭 AssetReferenceT<RuntimeAnimatorController> 필드는 인스펙터 직렬화가 보장되지 않아 구상 타입을 씁니다.
 * 자체 LoadAssetAsync 는 쓰지 않습니다. 추적기 밖에서 핸들을 들게 됩니다.
 * =========================================================
 */
#endif

using System;
using UnityEngine.AddressableAssets;
using UnityEngine;

namespace HResource.Provider {
    [Serializable]
    public sealed class AssetReferenceRuntimeAnimatorController : AssetReferenceT<RuntimeAnimatorController> {
        public AssetReferenceRuntimeAnimatorController(string guid) : base(guid) { }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.07 최초 설계
 *
 * # 변경
 * - RuntimeAnimatorController 용 구상 AssetReference 를 만들었다.
 *
 * # 이유
 * - 사용자 지시 (2026-12-07): HResource 에 Addressables 기본 제공 밖의 AssetReference 하위 클래스를 모두 둔다
 *   (AudioClip, VideoClip, Material, AnimationClip, RuntimeAnimatorController, TextAsset, ScriptableObject, Font, TMP_FontAsset).
 * =============================================================================
 */
#endif
