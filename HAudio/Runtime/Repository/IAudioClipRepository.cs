using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using HAudio.Core;
using HResource.Data;

#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Audio 도메인의 오디오 클립 로드 진입 계약 스크립트입니다.
 *
 * 주의사항 ::
 * 1. 표준 진입은 int uid 입니다. 키는 카탈로그 엔트리가 정합니다 (Addressable 은 클립 참조 GUID, Resources 는 path).
 * 2. 주소 (string) 진입은 카탈로그를 보지 않는 일반 이름 로드 경로입니다.
 * 3. 저장소를 만든 쪽(AudioManager)은 OnDestroy에서 Dispose를 호출할 책임을 집니다.
 * =========================================================
 */
#endif

namespace HAudio.Repository {
    public interface IAudioClipRepository : IDisposable {
        AssetLoadMode LoadMode { get; }

        // uid 축 - 재생 경로. 캐시 히트면 문자열 정규화·할당이 없다.
        bool TryGet(int uid, out AudioClip clip);

        UniTask<AudioClip> GetOrLoadAsync(
            int uid,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst);

        UniTask PrewarmTokenAsync(
            int uid,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst);

        bool Release(int uid);

        // 카탈로그 축.
        UniTask PrewarmCatalogAsync(
            AudioCatalogSO catalog,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst);

        void ReleaseCatalog(AudioCatalogSO catalog);

        // 주소 축 - 카탈로그와 무관. 받은 문자열이 그대로 로드 키다.
        bool TryGetByAddress(string address, out AudioClip clip);

        UniTask<AudioClip> GetOrLoadByAddressAsync(
            string address,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst);

        UniTask PrewarmAddressAsync(
            string address,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst);

        bool ReleaseByAddress(string address);

        /// <summary> 이 저장소 소유자의 점유를 전부 반납한다. </summary>
        void ReleaseAll();
    }
}

#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 주요 기능 ::
 * 1. 즉시 조회, 로드, preload, release 계약을 제공합니다.
 * 2. 소유자는 생성자에서 한 번만 받습니다. 메서드마다 ownerId 를 넘기지 않습니다.
 *
 * 사용법 ::
 * 1. AudioManager는 source loader 대신 이 인터페이스를 참조합니다.
 * 2. uid 기준 API를 우선 사용합니다.
 *
 * 이벤트 ::
 * 1. 직접 발생시키는 이벤트는 없습니다.
 * 2. 실제 로딩 이벤트는 구현체와 하위 provider가 담당합니다.
 *
 * 기타 ::
 * 1. 도메인 경계를 고정하기 위한 인터페이스입니다.
 * =========================================================
 * Dev Log
 * =========================================================
 * @Jason - PKH 2026.12.10 token 축 제거, 주소 축 분리
 *
 * # 변경
 * - string token 오버로드 (TryGet · GetOrLoadAsync · PrewarmTokenAsync · Release) 를 지웠다.
 * - 카탈로그와 무관한 주소 진입점 TryGetByAddress · GetOrLoadByAddressAsync · PrewarmAddressAsync · ReleaseByAddress 를 두었다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): 카탈로그 token 문자열을 없앤다. 이름 로드는 실제 주소를 넘기는 일반 경로로 남긴다.
 *
 * # 주의
 * - PrewarmTokenAsync(int) 는 이름만 옛 표기다. 생성 코드 AudioPlay 가 AudioManager.PrewarmToken(int) 를 부르므로 이름을 유지했다.
 * =========================================================
 */
#endif
