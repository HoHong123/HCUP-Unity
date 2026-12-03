#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 오디오 저작 도구가 공유하는 설정 에셋입니다. 에디터 전용입니다.
 *
 * 주요 기능 ::
 * 1. enum 생성 대상 카탈로그 목록. 생성기와 인스펙터 드롭다운이 이 목록 하나를 본다.
 * 2. enum 출력 위치·네임스페이스·타입명.
 * 3. 오디오 UID 기록 (uidRoots). 루트 폴더, 접두, 클립 발급 기록.
 *
 * 사용법 ::
 * Project 창 우클릭 → Create → HCUP/Audio/Audio Authoring Settings.
 * 프로젝트당 1개만 둔다. Sound Tools 의 Enum 탭이 자동으로 찾아 쓴다.
 *
 * 주의 ::
 * 1. 대상 카탈로그를 전체 스캔으로 구하지 않는 이유. 전체 스캔은 HCUP 샘플·테스트
 *    카탈로그까지 잡아 게임 enum 을 오염시킨다. 특히 Samples~ 를 Samples 로 복제해
 *    쓰는 이 프로젝트의 운용에서는 확실히 재현된다.
 * 2. 생성기와 드로어가 같은 목록을 봐야 인스펙터 드롭다운과 enum 이 어긋나지 않는다.
 *    설정을 창 상태가 아니라 에셋에 둔 이유가 이것이다 (저장소에 남고 PC 를 따라간다).
 * 3. 출력 폴더에 기본값을 두지 않는다. 저작자가 게임 어셈블리 폴더를 명시하게 강제한다.
 *    HCUP 안에 생성하면 다른 프로젝트의 enum 을 덮어쓴다.
 * =========================================================
 */

using System.Collections.Generic;
using HAudio.Core;
using HUtil.Editor.EnumGenerator;
using UnityEngine;

namespace HAudio.Editor {
    [CreateAssetMenu(
        menuName = "HCUP/Audio/Audio Authoring Settings",
        fileName = "AudioAuthoringSettings")]
    public sealed class AudioAuthoringSettingsSO : BaseEnumGeneratorSettingsSO<AudioCatalogSO> {
        #region Const
        const string DEFAULT_ENUM_TYPE_NAME = "AudioClips";
        const string LOG_TAG = "AudioAuthoring";
        #endregion

        #region Fields
        // UID 기록. 루트 폴더, 접두, 클립 발급 기록. AudioUidAllocator 가 갱신한다.
        [SerializeField]
        List<AudioUidRootRecord> uidRoots = new List<AudioUidRootRecord>();
        #endregion

        #region Constructors
        public AudioAuthoringSettingsSO() : base(DEFAULT_ENUM_TYPE_NAME) { }
        #endregion

        #region Public - Lookup
        /// <summary> 프로젝트의 설정 에셋. 없으면 null. 2개 이상이면 경고 후 첫 번째. </summary>
        public static AudioAuthoringSettingsSO Find() => FindFirst<AudioAuthoringSettingsSO>(LOG_TAG);
        #endregion

        #region Public - Uid
        public List<AudioUidRootRecord> UidRoots => uidRoots;
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 오디오 UID 기록 필드 추가
 *
 * # 변경
 * - uidRoots (List<AudioUidRootRecord>) 와 읽기 속성 UidRoots 추가.
 *
 * # 이유
 * - 오디오 파일 이름에서 번호를 떼고 UID 를 기록으로 유지한다. 기록은 설정 에셋 하나에 둔다 (파일 하나만 보면 된다).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 BaseEnumGeneratorSettingsSO 파생으로 전환
 *
 * # 변경
 * - 필드(catalogs, outputFolder, namespaceName, enumTypeName) 와 편집 API 를 HUtil.Editor 의 BaseEnumGeneratorSettingsSO<AudioCatalogSO> 로 올렸다.
 * - 이 클래스는 기본 열거형 이름("AudioClips") 과 Find() 만 남는다.
 *
 * # 이유
 * - 열거형 생성기 슈퍼클래스 도입 (사용자 결정).
 *
 * # 주의
 * - 필드 이름이 같아 기존 AudioAuthoringSettings.asset 데이터가 그대로 읽힌다.
 *
 * =============================================================================
 * @Jason - PKH 2026.08.06 신규 생성
 *
 * # 목적
 * - AudioClipEnumPanel 의 창 로컬 상태로만 존재하던 저작 설정을 에셋으로 승격.
 *
 * # 이유
 * - 창 상태는 저장소에 남지 않는다. 다른 PC 에서 enum 을 재생성하면 다른 결과가 나오고,
 *   창 상태가 리셋되면 설정이 사라진다. enum 은 게임의 공개 API 표면이라 재현 가능해야 한다.
 * - 인스펙터 드롭다운(HDropdown "HAudio.Clips")이 같은 목록을 봐야 enum 과 어긋나지 않는다.
 *   두 소비자가 생겼으므로 설정의 소유자가 창일 수 없다.
 *
 * # 배치 결정
 * - 에디터 어셈블리에 둔다. 런타임에서 참조하지 않는 저작 전용 데이터다.
 *
 * =============================================================================
 */
#endif
