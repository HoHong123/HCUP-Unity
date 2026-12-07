#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 의 프로젝트 설정 에셋입니다. 그룹별 규칙을 담아 팀이 공유합니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 그룹 GUID 로 규칙을 찾고, 없으면 기본값 규칙을 만듭니다.
 *
 * 주의사항 ::
 * + 프로젝트당 1개만 둡니다. 2개 이상이면 첫 번째를 쓰고 경고합니다.
 * + 그룹 이름이 바뀌어도 GUID 로 규칙이 이어집니다.
 *
 * 사용법 ::
 * + AddressComposerSettingsSO.Find() 로 찾고, 창(HCUP/Addressables/Address Composer)에서 편집합니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;
using UnityEngine;
using HUtil.Editor.Util;

namespace HUtil.Editor.Addressables {
    [CreateAssetMenu(fileName = "AddressComposerSettings", menuName = "HCUP/Addressables/Address Composer Settings")]
    public sealed class AddressComposerSettingsSO : ScriptableObject {
        #region Const
        public const string GROUP_RULES_FIELD = nameof(groupRules);
        public const int NOT_FOUND = -1;
        const string LOG_TAG = "AddressComposerSettingsSO";
        #endregion

        #region Serialized
        [SerializeField]
        List<AddressComposerGroupRule> groupRules = new();
        #endregion

        #region Properties
        public IReadOnlyList<AddressComposerGroupRule> GroupRules => groupRules;
        #endregion

        #region Public - Lookup
        public static AddressComposerSettingsSO Find() => EditorAssetFinder.FindFirst<AddressComposerSettingsSO>(LOG_TAG);

        public int IndexOfRule(string groupGuid) {
            for (int k = 0; k < groupRules.Count; k++) {
                if (string.Equals(groupRules[k].GroupGuid, groupGuid, StringComparison.Ordinal)) return k;
            }

            return NOT_FOUND;
        }

        public bool TryGetRule(string groupGuid, out AddressComposerGroupRule rule) {
            int index = IndexOfRule(groupGuid);
            rule = index == NOT_FOUND ? null : groupRules[index];
            return rule != null;
        }
        #endregion

        #region Public - Mutation
        /// <summary> 그룹 규칙을 돌려준다. 없으면 기본값으로 만들어 추가한다. 호출자가 Undo 기록과 SetDirty 를 맡는다. </summary>
        public AddressComposerGroupRule GetOrAddRule(string groupGuid) {
            if (TryGetRule(groupGuid, out AddressComposerGroupRule found)) return found;

            var created = new AddressComposerGroupRule(groupGuid);
            groupRules.Add(created);
            return created;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.07 규칙 생성 시 시작 레이블 제거
 *
 * # 변경
 * - GetOrAddRule 이 시작 레이블을 받지 않는다. 그룹 레이블 목록이 없어졌다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-07): Preview 를 열면 각 파일의 레이블이 현재 레이블 그대로여야 실수로 Apply 해도 원치 않는 레이블 수정이 없다. Rule (Group Labels) 변경이 모든 행에 자동으로 퍼지면 원치 않는 변경을 하나씩 지워야 한다. 새 그룹은 비어 있어야 한다. 여러 파일의 일괄 편집은 선택 행에서 연 Labels 드롭다운으로 하고 Group Labels 는 없앤다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 규칙 생성 시 시작 레이블
 *
 * # 변경
 * - GetOrAddRule 이 시작 레이블을 받아 새 규칙에 넘긴다.
 *
 * # 이유
 * - 레이블 1:1 동기화에서 빈 목록으로 첫 Apply 를 하면 기존 레이블이 모두 지워진다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerSettingsSO.cs 베이스 코드 생성
 *
 * # 목적
 * - 그룹별 주소 규칙을 프로젝트 SO 에셋에 저장해 팀이 공유한다 (설계 v1.0 D3).
 *
 * # 설계 메모
 * - 찾기는 EditorAssetFinder 를 쓴다 (설계 v1.4 D30).
 * - 그룹 선택 상태는 저장하지 않는다. 창 개인 상태다.
 *
 * =============================================================================
 */
#endif
