#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 계획을 Addressables 설정에 반영합니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 바뀌는 주소와 상태가 다른 레이블만 씁니다.
 * + 이벤트는 마지막에 BatchModification 1회만 보냅니다.
 *
 * 주의사항 ::
 * + Addressables 설정은 Undo 되지 않습니다. 호출자가 실행 전에 확인을 받습니다.
 * + 계획은 Apply 직전에 다시 만든 것을 넘깁니다. 차단 항목이 있으면 예외입니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using HDiagnosis.Logger;

namespace HUtil.Editor.Addressables {
    public static class AddressComposerApplier {
        #region Const
        const string LOG_TAG = "[AddressComposerApplier]";
        #endregion

        #region Public
        public static AddressComposerApplyResult Apply(AddressableAssetSettings settings, AddressComposerPlan plan) {
            if (!plan.CanApply) {
                throw new InvalidOperationException(
                    $"{LOG_TAG} Plan cannot be applied (blocking={plan.BlockingCount}, hasChanges={plan.HasChanges}). " +
                    "Rebuild the preview and resolve the blocking issues first.");
            }

            int addressCount = 0;
            int labelCount = 0;
            int missingCount = 0;

            IReadOnlyList<AddressComposerEntryRow> rows = plan.Rows;
            for (int k = 0; k < rows.Count; k++) {
                AddressComposerEntryRow row = rows[k];
                if (!row.HasAddressChange && !row.HasLabelChange) continue;

                AddressableAssetEntry entry = settings.FindAssetEntry(row.EntryGuid);
                if (entry == null) {
                    missingCount++;
                    HLogger.Error($"{LOG_TAG} Entry '{row.AssetPath}' ({row.EntryGuid}) is no longer in the settings. Rebuild the preview and apply again.");
                    continue;
                }

                if (row.HasAddressChange) {
                    entry.SetAddress(row.NewAddress, false);
                    addressCount++;
                }

                labelCount += _ApplyLabels(entry, row.Labels);
            }

            settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
            AssetDatabase.SaveAssets();

            return new AddressComposerApplyResult(addressCount, labelCount, missingCount);
        }
        #endregion

        #region Private
        static int _ApplyLabels(AddressableAssetEntry entry, IReadOnlyList<AddressComposerLabelState> labels) {
            int count = 0;

            for (int k = 0; k < labels.Count; k++) {
                AddressComposerLabelState state = labels[k];
                if (!state.HasChange) continue;

                // force = true : 새 레이블을 설정의 레이블 표에도 등록한다.
                entry.SetLabel(state.Label, state.IsEnabled, true, false);
                count++;
            }

            return count;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.04 Group Rename 제거
 *
 * # 변경
 * - _ApplyGroupNames 를 지웠다.
 *
 * # 이유
 * - 사용자 결정: Group Rename 제거 (설계 v1.7 D38). 그룹 이름은 로드에 쓰이지 않는 이름표인데, 바꾸면 그룹 · 스키마 파일 이동과 번들 이름 변경이 따르고, 파일이 흩어진 그룹은 공통 폴더가 너무 위로 올라가 이름이 뜻을 잃는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerApplier.cs 베이스 코드 생성
 *
 * # 목적
 * - 미리보기 계획의 변경만 반영한다. 반영 순서는 설계 v1.4 4절.
 *
 * # 설계 메모
 * - SetAddress / SetLabel 은 postEvent=false 로 부르고 끝에 BatchModification 을 1회 보낸다.
 *   기존 일괄 도구(AddressableBatchRenameTool)는 EntryModified 로 끝냈다.
 * - 관리 레이블은 현재 상태와 다를 때만 쓴다. 목록 밖 레이블은 건드리지 않는다 (설계 v1.4 D28).
 *
 * =============================================================================
 */
#endif
