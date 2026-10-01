#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * HCUP.HDevice 어셈블리 단위 attribute 진입점입니다.
 *
 * 특징 / 지원기능 ::
 * + AlwaysLinkAssembly : 코드 스트리핑이 이 어셈블리를 빌드에서 빼지 않게 합니다.
 *
 * 주의사항 ::
 * Runtime asmdef 의 컴파일 범위 안에 있어야 동작합니다.
 * =========================================================
 */
#endif

using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.01 최초 설계
 *
 * # 목적
 * - DeviceDisplay 의 측정은 [RuntimeInitializeOnLoadMethod] 로만 호출되고, 씬에 놓이는 타입이 없다
 * - 이런 어셈블리는 씬에서 참조되지 않아 Managed Stripping 이 통째로 뺄 수 있다
 *
 * # 근거
 * - RuntimeInitializeOnLoadMethodAttribute 문서 : "Use the AlwaysLinkAssemblyAttribute on package or precompiled
 *   assemblies that contain one or more methods with the [RuntimeInitializeOnLoadMethod] attribute, but which may
 *   not contain types used directly or indirectly in any scenes."
 *
 * # 주의
 * - 스트리핑 수준을 높인 기기 빌드로 측정이 실제로 도는지는 아직 확인하지 않았다
 * =============================================================================
 */
#endif
