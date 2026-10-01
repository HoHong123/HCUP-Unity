#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * DeviceDisplay 의 측정 상태입니다.
 *
 * 특징 / 지원기능 ::
 * + NotMeasured : 아직 측정 전 (기본값). 조회하면 "Start 이후에 읽으라" 는 예외
 * + Measured : 측정 완료. SafeArea, Cutouts 조회 가능
 * + Failed : 측정 실패. 조회하면 원인을 InnerException 으로 담은 예외
 *
 * 주의사항 ::
 * Failed 는 앱이 다시 시작될 때까지 바뀌지 않습니다. 기다리지 말고 대체 배치로 넘어갑니다.
 * =========================================================
 */
#endif

namespace HDevice.Display {
    public enum DisplayMeasureState {
        NotMeasured,
        Measured,
        Failed,
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.01 최초 설계
 *
 * # 목적
 * - bool IsMeasured 로는 "아직 측정 전" 과 "측정 실패로 영영 값이 없음" 을 구분할 수 없었다
 * - IsMeasured 를 기다리는 소비자가 실패 시 무한 대기하는 경로를 막는다
 *
 * # 결정
 * - 이름은 같은 저장소의 상태 enum 선례(DialogueDirectorState)를 따른다
 * - NotMeasured 를 0 번에 둬서 static 기본값이 곧 측정 전 상태가 되게 한다
 * =============================================================================
 */
#endif
