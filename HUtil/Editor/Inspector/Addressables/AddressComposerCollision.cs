#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 서로 다른 에셋이 같은 주소를 갖는 충돌 하나입니다. Apply 를 막습니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System.Collections.Generic;

namespace HUtil.Editor.Addressables {
    public sealed class AddressComposerCollision {
        #region Properties
        public string Address { get; }
        public IReadOnlyList<string> AssetPaths { get; }
        #endregion

        #region Constructors
        public AddressComposerCollision(string address, IReadOnlyList<string> assetPaths) {
            Address = address;
            AssetPaths = assetPaths;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerCollision.cs 베이스 코드 생성
 *
 * # 목적
 * - 미리보기에 충돌 주소와 그 주소를 가진 에셋 경로를 함께 보인다.
 *
 * =============================================================================
 */
#endif
