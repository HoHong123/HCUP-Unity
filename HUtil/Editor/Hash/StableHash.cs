#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 문자열을 실행 환경과 무관하게 같은 정수로 바꾸는 해시입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + FNV-1a 32비트. UTF-16 코드 단위를 그대로 섞습니다.
 * + string.GetHashCode 와 달리 프로세스 · 플랫폼 · 런타임 버전이 바뀌어도 같은 값입니다.
 *
 * 주의사항 ::
 * + 에디터 어셈블리에 있어 런타임 코드에서 호출할 수 없습니다. 해시는 생성기가 계산해 데이터에 저장합니다.
 * + 0 은 각 사용처가 "없음"으로 예약합니다. 0 이 나오면 사용처가 실패로 처리합니다.
 *
 * 사용법 ::
 * + int id = StableHash.Fnv1a32("604001_BGM_Game");
 * =========================================================
 */
#endif

using System;

namespace HUtil.Editor.Hash {
    public static class StableHash {
        #region Const
        // FNV-1a 32비트 공개 상수. offset basis = 0x811C9DC5, prime = 2^24 + 2^8 + 0x93.
        const uint FNV_OFFSET_BASIS = 2166136261;
        const uint FNV_PRIME = 16777619;
        #endregion

        #region Public - Hash
        public static int Fnv1a32(string value) {
            if (value == null) {
                throw new ArgumentNullException(nameof(value), "[StableHash] Value is null. Pass the resource name or key to hash.");
            }

            uint hash = FNV_OFFSET_BASIS;
            for (int index = 0; index < value.Length; index++) {
                hash ^= value[index];
                hash = unchecked(hash * FNV_PRIME);
            }
            return unchecked((int)hash);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 StableHash.cs 베이스 코드 생성
 *
 * # 목적
 * - 리소스 이름 -> 열거형 정수 값. 에디터 생성기만 쓴다 (사용자 결정: 해시는 에디터에서 계산해 저장, 런타임 계산 0).
 *
 * # 설계 메모
 * - 삭제한 LocalizationKeyId.FromKey 와 같은 상수 · 같은 결과다.
 * - HUtil 런타임이 아니라 HUtil.Editor 에 두어 런타임 호출을 어셈블리 경계로 막는다.
 *
 * =============================================================================
 */
#endif
