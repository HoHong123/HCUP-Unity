using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Audio;
using HAudio.Catalog;
using HAudio.Repository;
using HAudio.AddOn;
using HAudio.Core;
using HResource.Data;
using HCore;
using HInspector;
using HDiagnosis.Logger;
using HDiagnosis.HDebug;
#if UNITY_EDITOR && ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif

#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * uid (AudioClips enum 값) 기준 런타임 매니저 스크립트입니다.
 *
 * 주의사항 ::
 * 1. 재생 전에 uid 또는 catalog를 prewarm한 뒤 사용해야 합니다.
 * 2. AssetProvider 가 이 매니저를 소유자로 지문 발급하고, 파괴 시 자동 회수합니다.
 * 3. 볼륨 · 음소거의 정본은 이 매니저가 로컬에 저장한 값입니다 (Audio.* 키, 없으면 볼륨 1 · 음소거 꺼짐). Get 은 적용 중인 값을 돌려줍니다.
 * 4. 음소거(SetMute)는 마스터 믹서만 최저로 내립니다. 음소거 중 SetMasterVolume 은 값만 기억했다가 해제할 때 적용합니다.
 * 5. 한 번 재생(UI · SFX · 3D · 대사)은 음소거 · 마스터 0 · 채널 0 이면 재생하지 않습니다. BGM 은 재생하고 믹서가 끕니다.
 * 6. 상속할 수 있습니다. 파생 클래스는 protected 소스 · 클립 조회로 같은 경로를 씁니다.
 * 7. BGM 정지는 StopBGM() (Inspector 페이드 시간, 기본 0.6초) 또는 StopBGM(초) 입니다. 정지 중 PlayBGM 은 0.2초 안에 내리고 그 곡을 재생합니다.
 * 8. BGM 믹서 = 설정 볼륨 x 페이드 (재생 · 정지) x 덕킹 (FadeBgmVolume). 세 값은 서로 덮어쓰지 않습니다.
 * 9. 루프 (PlayLoop) 는 uid 마다 전용 AudioSource 를 쓰고 출력은 SFX 믹서 그룹입니다. 같은 uid 는 한 번만 재생합니다.
 * 10. PlayVoice 는 기본으로 이전 대사를 멈추고 재생합니다. stopPrevious 가 false 면 이전 대사 위에 겹쳐 재생합니다 (PlayOneShot).
 * 11. Play(uid, maxSeconds) 는 긴 클립을 앞부분만 재생합니다. 전용 소스를 돌려 쓰고 출력은 SFX 믹서 그룹입니다.
 * 12. PlayClick 은 virtual 입니다. 파생 클래스가 기본 클릭음 고르는 방식을 바꿀 수 있습니다.
 * =========================================================
 */
#endif

namespace HAudio {
    public partial class AudioManager : SingletonBehaviour<AudioManager> {
        #region Const
        const string DEFAULT_CLICK_KEY = "Audio.DefaultClickUid";

        const float MIN_DB = -80f;
        const float MAX_DB = 0f;

        const float DEFAULT_BGM_STOP_FADE_SECONDS = 0.6f;
        const float MIN_BGM_STOP_FADE_SECONDS = 0.05f;
        const float MAX_BGM_STOP_FADE_SECONDS = 3f;
        const float BGM_SWITCH_FADE_SECONDS = 0.2f;

        const string MIXER_MASTER = "MasterVolume";
        const string MIXER_SFX = "SFXVolume";
        const string MIXER_UI = "UIVolume";
        const string MIXER_BGM = "BGMVolume";

        const string PREF_MASTER = "Audio.Master";
        const string PREF_SFX = "Audio.SFX";
        const string PREF_UI = "Audio.UI";
        const string PREF_BGM = "Audio.BGM";
        const string PREF_VOICE = "Audio.Voice";
        const string PREF_MUTE = "Audio.Mute";
        #endregion

        #region Static
        static int privateDefaultClickUid;

        public static int DefaultClickUid => privateDefaultClickUid;

        /// <summary> 전역 기본 클릭음을 uid 로 지정한다. 0 이면 기본 클릭음 없음. </summary>
        public static void SetGlobalClickUid(int uid) {
            privateDefaultClickUid = uid;
            PlayerPrefsHandler.SetInt(DEFAULT_CLICK_KEY, uid);
        }
        #endregion

        #region Fields
        [HTitle("Data Load")]
        [SerializeField]
        AssetLoadMode loadMode = AssetLoadMode.Resources;
        // Resources 모드에서 카탈로그 경로 앞에 붙일 루트 폴더. 예: "06_Audio" -> 06_Audio/{path}. 아직 로드 키에 쓰지 않는다.
        [HShowIf(nameof(loadMode), AssetLoadMode.Resources)]
        [SerializeField]
        string resourcesRoot = string.Empty;

        [HTitle("Default Click")]
        [HDropdown(AudioCatalogSO.DROPDOWN_SOURCE_ID)]
        [SerializeField]
        int initialDefaultClickUid;

        AudioCatalogRegistry catalogRegistry;
        IAudioClipRepository clipRepository;

        int inFlightPrewarmCount;
        bool isDestroyed;
        // 적용 중인 볼륨(0~1)과 음소거. 저장 여부와 관계없이 마지막으로 받은 값이다.
        float masterVolume01 = 1f;
        float sfxVolume01 = 1f;
        float uiVolume01 = 1f;
        float bgmVolume01 = 1f;
        float voiceVolume01 = 1f;
        bool isMuted;

        // BGM 정지 페이드 상태. 정지 중 들어온 PlayBGM 의 곡은 페이드가 끝난 뒤 재생한다.
        bool isBgmStopping;
        AudioClip pendingBgmClip;
        float pendingBgmFadeInSeconds;

        // BGM 믹서에 곱하는 배율. 페이드는 재생 · 정지 페이드가, 덕킹은 FadeBgmVolume 이 움직인다.
        float bgmFade01 = 1f;
        float bgmDuck01 = 1f;
        // 진행 중인 페이드를 새 요청이 끊도록 요청마다 올리는 번호.
        int bgmFadeVersion;
        int bgmDuckVersion;

        // Play(uid, maxSeconds) 가 쓰는 소스. 재생이 끝난 소스를 다음 요청이 다시 쓴다.
        readonly List<AudioSource> timedSfxSources = new List<AudioSource>();

        [HTitle("Audio Mixer")]
        [SerializeField]
        AudioMixer audioMix;

        // StopBGM 이 BGM 믹서를 0 까지 내리는 시간(초). 0 이면 속도 계산이 나눗셈 0 이 되어 최소값을 둔다.
        [HTitle("BGM")]
        [Range(MIN_BGM_STOP_FADE_SECONDS, MAX_BGM_STOP_FADE_SECONDS)]
        [SerializeField]
        float bgmStopFadeSeconds = DEFAULT_BGM_STOP_FADE_SECONDS;

        [HTitle("Audio Sources")]
        [SerializeField]
        AudioSource sfxAudio;
        [SerializeField]
        AudioSource bgmAudio;
        [SerializeField]
        AudioSource bgmAltAudio;
        [SerializeField]
        AudioSource uiAudio;
        [SerializeField]
        AudioSource voiceAudio;
        [SerializeField]
        AudioSpatialPool spatialPool;
        #endregion

        #region Properties
        /// <summary> Resources 모드의 루트 폴더 (Resources 기준 상대 경로). Addressables 모드에서는 쓰지 않는다. </summary>
        public string ResourcesRoot => resourcesRoot;

#if UNITY_EDITOR && ODIN_INSPECTOR
        [Title("Preview")]
        [ShowInInspector, Searchable]
        AudioClipManagerSnapshot Preview => CreateSnapshot();
#endif
        #endregion

        #region Unity Life Cycle
        protected override void Awake() {
            base.Awake();
            if (instance != this) return;

            _BuildRepository();
        }

        private void Start() {
            if (instance != this) return;
            _CheckPlayerPrefs();
        }

        protected override void OnDestroy() {
            if (instance != this) return;
            isDestroyed = true;

            // 저장소를 만든 쪽이 폐기까지 책임.
            if (inFlightPrewarmCount < 1) {
                _DisposeRepository();
            }
            else {
                _DisposeRepositoryAfterPrewarmAsync().Forget();
            }

            base.OnDestroy();
        }
        #endregion

        #region Private - Teardown
        // OnDestroy 직후 곧바로 폐기하면, 아직 await 중인 prewarm 이 뒤늦게 캐시에 등록되어 로더 핸들이 영구 잔존.
        private async UniTaskVoid _DisposeRepositoryAfterPrewarmAsync() {
            const int MAX_WAIT_FRAMES = 600;   // 60fps 기준 약 10초

            int waited = 0;
            while (inFlightPrewarmCount > 0 && waited < MAX_WAIT_FRAMES) {
                await UniTask.Yield();
                waited++;
            }

            if (inFlightPrewarmCount > 0) {
                HLogger.Warning(
                    $"[AudioManager] Disposing with {inFlightPrewarmCount} prewarm task(s) still in flight after {MAX_WAIT_FRAMES} frames.");
            }

            _DisposeRepository();
        }

        // 두 경로(동기 즉시 / prewarm 대기 후)가 같은 정리를 쓰도록 분리.
        private void _DisposeRepository() {
            var repository = clipRepository;
            clipRepository = null;
            if (repository == null) return;

            repository.ReleaseAll();
            repository.Dispose();
        }

        // prewarm 진입점 2곳(PrewarmToken / PrewarmCatalog)을 감싸 진행 중 건수를 센다.
        private async UniTask _TrackPrewarmAsync(UniTask inner) {
            inFlightPrewarmCount++;
            try {
                await inner;
            }
            finally {
                inFlightPrewarmCount--;
            }
        }

        private bool _RejectPrewarmIfDestroyed(string apiName) {
            if (!isDestroyed && clipRepository != null) return false;
            HLogger.Warning($"[AudioManager] {apiName} called after destroy. The request is ignored.");
            return true;
        }
        #endregion

        #region Private - Init
        private void _CheckPlayerPrefs() {
            SetMasterVolume(PlayerPrefsHandler.GetFloat(PREF_MASTER, 1f), save: false);
            SetSfxVolume(PlayerPrefsHandler.GetFloat(PREF_SFX, 1f), save: false);
            SetUiVolume(PlayerPrefsHandler.GetFloat(PREF_UI, 1f), save: false);
            SetBgmVolume(PlayerPrefsHandler.GetFloat(PREF_BGM, 1f), save: false);
            SetVoiceVolume(PlayerPrefsHandler.GetFloat(PREF_VOICE, 1f), save: false);
            SetMute(PlayerPrefsHandler.GetBool(PREF_MUTE, false), save: false);

            int fallbackUid = initialDefaultClickUid;
            if (!PlayerPrefsHandler.HasKey(DEFAULT_CLICK_KEY)) {
                PlayerPrefsHandler.SetInt(DEFAULT_CLICK_KEY, fallbackUid);
                privateDefaultClickUid = fallbackUid;
                return;
            }

            privateDefaultClickUid = PlayerPrefsHandler.GetInt(DEFAULT_CLICK_KEY, fallbackUid);
        }

        private void _BuildRepository() {
            // Assert 는 릴리즈에서 제거되어 무방비가 된다. 필드 누락은 릴리즈에서도 로그로 드러낸다.
            if (audioMix == null) HLogger.Error("[AudioManager] Mixer is null.");
            if (sfxAudio == null) HLogger.Error("[AudioManager] sfxAudio is null.");
            if (bgmAudio == null) HLogger.Error("[AudioManager] bgmAudio is null.");
            if (uiAudio == null) HLogger.Error("[AudioManager] uiAudio is null.");
            if (spatialPool == null) HLogger.Error("[AudioManager] spatialPool is null.");
            catalogRegistry = new AudioCatalogRegistry();
            clipRepository = new AudioClipRepository(loadMode, catalogRegistry, this);
        }
        #endregion

        #region Public - Prewarm
        public UniTask PrewarmToken(int uid) {
            if (_RejectPrewarmIfDestroyed(nameof(PrewarmToken))) return UniTask.CompletedTask;

#if UNITY_EDITOR
            _TrackPreviewUid(uid);
#endif
            return _TrackPrewarmAsync(clipRepository.PrewarmTokenAsync(uid));
        }

        public async UniTask PrewarmSfxView(SfxView view) {
            foreach (var catalog in view.Catalogs) {
                await PrewarmCatalog(catalog);
            }
        }

        public UniTask PrewarmCatalog(AudioCatalogSO catalog) {
            if (_RejectPrewarmIfDestroyed(nameof(PrewarmCatalog))) return UniTask.CompletedTask;

#if UNITY_EDITOR
            _TrackPreviewCatalog(catalog);
#endif
            return _TrackPrewarmAsync(clipRepository.PrewarmCatalogAsync(catalog));
        }

        public async UniTask PrewarmCatalogs(IEnumerable<AudioCatalogSO> catalogs) {
            List<UniTask> tasks = new List<UniTask>();
            foreach (var catalog in catalogs) {
                tasks.Add(PrewarmCatalog(catalog));
            }
            await UniTask.WhenAll(tasks);
        }
        #endregion

        #region Public - Release
        public bool ReleaseToken(int uid) {
            if (_RejectReleaseIfDisposed(nameof(ReleaseToken))) return false;
            return clipRepository.Release(uid);
        }

        public void ReleaseSfxView(SfxView view) {
            foreach (var catalog in view.Catalogs) {
                ReleaseCatalog(catalog);
            }
        }

        public void ReleaseCatalog(AudioCatalogSO catalog) {
            if (_RejectReleaseIfDisposed(nameof(ReleaseCatalog))) return;

#if UNITY_EDITOR
            _ReleasePreviewCatalog(catalog);
#endif
            clipRepository.ReleaseCatalog(catalog);
        }

        public void ReleaseAllManaged() {
            if (_RejectReleaseIfDisposed(nameof(ReleaseAllManaged))) return;
            clipRepository.ReleaseAll();
        }

        private bool _RejectReleaseIfDisposed(string apiName) {
            if (clipRepository != null) return false;
            HLogger.Warning(
                $"[AudioManager] {apiName} called after the repository was disposed. Nothing to release.");
            return true;
        }
        #endregion

        #region Public - Play (uid)
        public void PlayUI(int uid) {
            if (!IsOneShotAudible(uiVolume01)) return;
            if (!TryGetLoadedClip(uid, out var clip)) return;
            uiAudio.PlayOneShot(clip);
        }

        public void Play(int uid) {
            if (!IsOneShotAudible(sfxVolume01)) return;
            if (!TryGetLoadedClip(uid, out var clip)) return;
            sfxAudio.PlayOneShot(clip);
        }

        /// <summary> uid 를 SFX 로 재생하고 maxSeconds 뒤에 멈춘다. 클립이 더 짧으면 클립 끝에서 멈춘다. </summary>
        public void Play(int uid, float maxSeconds) {
            if (maxSeconds <= 0f) {
                HLogger.Warning($"[AudioManager] Play(uid {uid}, maxSeconds {maxSeconds}) was skipped. Pass a positive maxSeconds or call Play(uid).");
                return;
            }
            if (!IsOneShotAudible(sfxVolume01)) return;
            if (!TryGetLoadedClip(uid, out var clip)) return;

            AudioSource source = _RentTimedSfxSource();
            double startTime = AudioSettings.dspTime;
            source.clip = clip;
            source.PlayScheduled(startTime);
            source.SetScheduledEndTime(startTime + maxSeconds);
        }

        /// <summary> 대사 재생. stopPrevious 가 true (기본) 면 이전 대사를 멈추고 재생한다. false 면 PlayOneShot 처럼 이전 대사 위에 겹친다. </summary>
        public void PlayVoice(int uid, bool stopPrevious = true) {
            if (voiceAudio == null) {
                HLogger.Error(
                    $"[AudioManager] voiceAudio on '{name}' is not assigned, so voice uid {uid} was not played. " +
                    "Assign an AudioSource for voice in the inspector.");
                return;
            }

            if (!IsOneShotAudible(voiceVolume01)) return;
            if (!TryGetLoadedClip(uid, out var clip)) return;
            if (!stopPrevious) {
                voiceAudio.PlayOneShot(clip);
                return;
            }

            voiceAudio.Stop();
            voiceAudio.clip = clip;
            voiceAudio.Play();
        }

        public void StopVoice() {
            if (voiceAudio != null) voiceAudio.Stop();
        }

        public void Play3D(int uid, Transform parent) {
            if (!IsOneShotAudible(sfxVolume01)) return;
            if (!TryGetLoadedClip(uid, out var clip)) return;
            spatialPool.PlayAt(clip, parent, sfxAudio.volume);
        }

        public void Play3D(int uid, Vector3 worldPos) {
            if (!IsOneShotAudible(sfxVolume01)) return;
            if (!TryGetLoadedClip(uid, out var clip)) return;
            spatialPool.PlayAt(clip, worldPos, sfxAudio.volume);
        }

        public void PlayBGM(int uid, bool ignoreSameClip = true) => PlayBGM(uid, 0f, ignoreSameClip);

        /// <summary> fadeInSeconds 동안 BGM 을 0 에서 올리며 재생한다. 0 이하면 바로 재생한다. 재생 중인 다른 곡은 바로 바뀐다. </summary>
        public void PlayBGM(int uid, float fadeInSeconds, bool ignoreSameClip = true) {
            if (!TryGetLoadedClip(uid, out var clip)) return;
            _RequestBgm(clip, Mathf.Max(0f, fadeInSeconds), ignoreSameClip);
        }
        #endregion

        #region Public - Play Control
        /// <summary> 기본 클릭음을 UI 로 재생한다. 파생 클래스가 고르는 방식을 바꿀 수 있다. </summary>
        public virtual void PlayClick() {
            if (privateDefaultClickUid == 0) return;
            PlayUI(privateDefaultClickUid);
        }

        /// <summary> BGM 을 페이드아웃(Inspector 의 bgmStopFadeSeconds)으로 정지한다. 이미 정지 중이면 경고를 남기고 예약된 다음 곡만 취소한다. </summary>
        public void StopBGM() => StopBGM(bgmStopFadeSeconds);

        /// <summary> BGM 을 fadeOutSeconds 동안 내린 뒤 정지한다. 최소값보다 짧으면 최소값을 쓴다. </summary>
        public void StopBGM(float fadeOutSeconds) {
            if (isBgmStopping) {
                string cancelNote = pendingBgmClip != null ? " The queued next BGM was cancelled." : string.Empty;
                pendingBgmClip = null;
                HLogger.Warning($"[AudioManager] StopBGM ignored on '{name}': BGM is already stopping.{cancelNote}");
                return;
            }

            if (!bgmAudio.isPlaying) return;

            isBgmStopping = true;
            _FadeOutBgmAsync(Mathf.Max(MIN_BGM_STOP_FADE_SECONDS, fadeOutSeconds)).Forget();
        }

        /// <summary> BGM 을 설정 볼륨의 target01 배율로 seconds 동안 옮긴다 (영상 덕킹 등). 1 이면 원래 크기, 0 이하 시간은 바로 적용. </summary>
        public void FadeBgmVolume(float target01, float seconds) {
            float target = Mathf.Clamp01(target01);
            int version = ++bgmDuckVersion;
            if (seconds <= 0f) {
                bgmDuck01 = target;
                _ApplyBgmMixer();
                return;
            }

            _FadeBgmDuckAsync(target, seconds, version).Forget();
        }
        #endregion

        #region Protected - Extension
        // 파생 클래스가 같은 소스 · 믹서 경로로 재생하도록 읽기 전용으로만 연다.
        protected AudioSource SfxSource => sfxAudio;
        protected AudioSource UiSource => uiAudio;
        protected AudioSource BgmSource => bgmAudio;
        protected AudioSource VoiceSource => voiceAudio;

        // 한 번 재생 공통 규칙. 음소거 · 마스터 0 · 채널 0 이면 재생하지 않는다. BGM · 루프는 이 규칙을 쓰지 않는다.
        protected bool IsOneShotAudible(float channelVolume01) => !isMuted && masterVolume01 > 0f && channelVolume01 > 0f;
        #endregion

        #region Private - Timed SFX
        // 재생이 끝난 소스를 먼저 쓰고, 모두 재생 중이면 새로 붙인다. 출력은 SFX 믹서 그룹.
        private AudioSource _RentTimedSfxSource() {
            foreach (AudioSource source in timedSfxSources) {
                if (!source.isPlaying) return source;
            }

            AudioSource created = gameObject.AddComponent<AudioSource>();
            created.playOnAwake = false;
            created.loop = false;
            created.outputAudioMixerGroup = sfxAudio.outputAudioMixerGroup;
            timedSfxSources.Add(created);
            return created;
        }
        #endregion

        #region Private - BGM
        // 정지 중이면 곡을 맡겨 두고 페이드가 끝난 뒤 재생한다. 아니면 바로 재생한다.
        private void _RequestBgm(AudioClip clip, float fadeInSeconds, bool ignoreSameClip) {
            if (isBgmStopping) {
                pendingBgmClip = clip;
                pendingBgmFadeInSeconds = fadeInSeconds;
                return;
            }

            if (ignoreSameClip && bgmAudio.isPlaying && bgmAudio.clip == clip) return;
            _StartBgm(clip, fadeInSeconds);
        }

        private void _StartBgm(AudioClip clip, float fadeInSeconds) {
            bgmAudio.clip = clip;
            bgmAudio.Play();
            if (fadeInSeconds <= 0f) {
                bgmFadeVersion++;
                _SetBgmFade(1f);
                return;
            }

            _SetBgmFade(0f);
            _FadeInBgmAsync(fadeInSeconds).Forget();
        }

        // 페이드 배율을 1 까지 올린다. 정지 · 다른 페이드가 시작되면 멈춘다.
        private async UniTaskVoid _FadeInBgmAsync(float seconds) {
            int version = ++bgmFadeVersion;
            float fadeRate = 1f / seconds;

            while (bgmFade01 < 1f) {
                bool isCanceled = await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken).SuppressCancellationThrow();
                if (isCanceled || version != bgmFadeVersion) return;

                _SetBgmFade(Mathf.Min(1f, bgmFade01 + fadeRate * Time.unscaledDeltaTime));
            }
        }

        // 페이드 배율을 지금 값에서 0 까지 내린다 (재생 중 페이드인이었으면 그 값에서 시작).
        // 다음 곡 요청이 들어오면 남은 시간이 BGM_SWITCH_FADE_SECONDS 보다 길 때만 그 안에 끝나도록 빠르게 내린다.
        private async UniTaskVoid _FadeOutBgmAsync(float seconds) {
            int version = ++bgmFadeVersion;
            float fadeRate = bgmFade01 / seconds;
            bool isSwitchRateApplied = false;

            while (bgmFade01 > 0f) {
                if (!isSwitchRateApplied && pendingBgmClip != null) {
                    fadeRate = Mathf.Max(fadeRate, bgmFade01 / BGM_SWITCH_FADE_SECONDS);
                    isSwitchRateApplied = true;
                }

                _SetBgmFade(Mathf.Max(0f, bgmFade01 - fadeRate * Time.unscaledDeltaTime));

                bool isCanceled = await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken).SuppressCancellationThrow();
                if (isCanceled || version != bgmFadeVersion) return;
            }

            _FinishBgmStop();
        }

        // 곡을 멈추고 페이드 배율을 1 로 되돌린다. 맡겨 둔 곡이 있으면 이어서 재생한다.
        private void _FinishBgmStop() {
            bgmAudio.Stop();
            _SetBgmFade(1f);
            isBgmStopping = false;
            if (pendingBgmClip == null) return;

            AudioClip nextClip = pendingBgmClip;
            pendingBgmClip = null;
            _StartBgm(nextClip, pendingBgmFadeInSeconds);
        }

        // 덕킹 배율을 target 까지 옮긴다. 새 FadeBgmVolume 이 오면 멈춘다.
        private async UniTaskVoid _FadeBgmDuckAsync(float target, float seconds, int version) {
            float fadeRate = Mathf.Abs(target - bgmDuck01) / seconds;

            // 페이드인과 같이 한 프레임 기다린 뒤 진행한다. 먼저 진행하면 호출 직전 프레임의 deltaTime 으로 한 번에 뛸 수 있다.
            while (!Mathf.Approximately(bgmDuck01, target)) {
                bool isCanceled = await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken).SuppressCancellationThrow();
                if (isCanceled || version != bgmDuckVersion) return;

                bgmDuck01 = Mathf.MoveTowards(bgmDuck01, target, fadeRate * Time.unscaledDeltaTime);
                _ApplyBgmMixer();
            }
        }

        private void _SetBgmFade(float fade01) {
            bgmFade01 = fade01;
            _ApplyBgmMixer();
        }

        private void _ApplyBgmMixer() => _SetMixerVolume(MIXER_BGM, bgmVolume01 * bgmFade01 * bgmDuck01);
        #endregion

        #region Protected - Clip
        protected bool TryGetLoadedClip(int uid, out AudioClip clip) {
            clip = null;
            if (clipRepository == null) {
                HLogger.Error("[AudioManager] clipRepository is null.");
                return false;
            }

            if (clipRepository.TryGet(uid, out clip) && clip) return true;
#if UNITY_EDITOR
            HDebug.StackTraceError($"[AudioManager] Clip not loaded yet. Prewarm required. uid={uid}", 10);
#endif

            clip = null;
            return false;
        }
        #endregion

        #region Public - Volume Control
        public bool IsMasterOn => masterVolume01 > 0f;
        public bool IsSfxOn => sfxVolume01 > 0f;
        public bool IsUiOn => uiVolume01 > 0f;
        public bool IsBgmOn => bgmVolume01 > 0f;
        public bool IsMuted => isMuted;

        // 적용 중인 값이다. 시작할 때 저장값(없으면 1)으로 채우고, save: false 로 바꾼 값도 그대로 돌려준다.
        public float GetMasterVolume01() => masterVolume01;
        public float GetSfxVolume01() => sfxVolume01;
        public float GetUiVolume01() => uiVolume01;
        public float GetBgmVolume01() => bgmVolume01;
        public float GetVoiceVolume01() => voiceVolume01;

        public void SetMasterVolume(float volume, bool save = true) {
            masterVolume01 = Mathf.Clamp01(volume);
            if (!isMuted) _SetMixerVolume(MIXER_MASTER, masterVolume01);
            if (save) PlayerPrefsHandler.SetFloat(PREF_MASTER, masterVolume01);
        }

        public void SetSfxVolume(float volume, bool save = true) {
            sfxVolume01 = Mathf.Clamp01(volume);
            _SetMixerVolume(MIXER_SFX, sfxVolume01);
            if (save) PlayerPrefsHandler.SetFloat(PREF_SFX, sfxVolume01);
        }

        public void SetUiVolume(float volume, bool save = true) {
            uiVolume01 = Mathf.Clamp01(volume);
            _SetMixerVolume(MIXER_UI, uiVolume01);
            if (save) PlayerPrefsHandler.SetFloat(PREF_UI, uiVolume01);
        }

        public void SetBgmVolume(float volume, bool save = true) {
            bgmVolume01 = Mathf.Clamp01(volume);
            _ApplyBgmMixer();
            if (save) PlayerPrefsHandler.SetFloat(PREF_BGM, bgmVolume01);
        }

        /// <summary> 대사 볼륨(0~1). 믹서 파라미터가 없어 대사 소스의 볼륨으로 적용한다. voiceAudio 가 비어 있으면 값만 기억한다. </summary>
        public void SetVoiceVolume(float volume, bool save = true) {
            voiceVolume01 = Mathf.Clamp01(volume);
            if (voiceAudio != null) voiceAudio.volume = voiceVolume01;
            if (save) PlayerPrefsHandler.SetFloat(PREF_VOICE, voiceVolume01);
        }

        /// <summary> 음소거를 켜면 마스터 믹서를 최저로 내리고, 끄면 마스터 볼륨으로 되돌린다. 볼륨 값은 바꾸지 않는다. </summary>
        public void SetMute(bool isMuted, bool save = true) {
            this.isMuted = isMuted;
            if (isMuted) {
                audioMix.SetFloat(MIXER_MASTER, MIN_DB);
            }
            else {
                _SetMixerVolume(MIXER_MASTER, masterVolume01);
            }

            if (save) PlayerPrefsHandler.SetBool(PREF_MUTE, isMuted);
        }

        /// <summary> 적용 중인 볼륨 · 음소거를 모두 저장한다. save: false 로 바꾼 값을 한 번에 저장할 때 쓴다. </summary>
        public void SaveVolumes() {
            PlayerPrefsHandler.SetFloat(PREF_MASTER, masterVolume01);
            PlayerPrefsHandler.SetFloat(PREF_SFX, sfxVolume01);
            PlayerPrefsHandler.SetFloat(PREF_UI, uiVolume01);
            PlayerPrefsHandler.SetFloat(PREF_BGM, bgmVolume01);
            PlayerPrefsHandler.SetFloat(PREF_VOICE, voiceVolume01);
            PlayerPrefsHandler.SetBool(PREF_MUTE, isMuted);
        }
        #endregion

        #region Private - Mixer
        private void _SetMixerVolume(string exposedName, float volume01) {
            float db = _ToDecibel(volume01);
            audioMix.SetFloat(exposedName, db);
        }

        private float _GetLocalMixerVolume01(string prefKey) {
            return Mathf.Clamp01(PlayerPrefsHandler.GetFloat(prefKey, 1f));
        }

        private float _ToDecibel(float volume01) {
            volume01 = Mathf.Clamp01(volume01);
            if (volume01 <= 0.0001f) return MIN_DB;
            float db = Mathf.Log10(volume01) * 20f;
            return Mathf.Clamp(db, MIN_DB, MAX_DB);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 주요 기능 ::
 * 1. uid와 catalog 단위의 preload와 release를 제공합니다.
 * 2. SFX, UI, 3D, BGM 재생 경로를 분리해 제공합니다.
 * 3. 오디오 믹서 볼륨과 기본 클릭 uid를 관리합니다.
 *
 * 사용법 ::
 * 1. 인스펙터에서 Mixer와 AudioSource 참조를 먼저 연결합니다.
 * 2. 사용 전 PrewarmToken 또는 PrewarmCatalog를 호출합니다.
 * 3. 재생은 Play, PlayUI, Play3D, PlayBGM 계열 메서드로 수행합니다.
 *
 * 이벤트 ::
 * 1. Awake에서 repository와 owner를 초기화합니다.
 * 2. OnDestroy에서 in-flight prewarm 완료를 기다린 뒤 owner 해제 + repository 폐기를 수행합니다.
 *    (OnDestroy는 await할 수 없어 _DisposeRepositoryAfterPrewarmAsync로 분리했습니다.)
 * 3. 폐기 이후의 prewarm/release 요청은 경고와 함께 무시됩니다.
 *
 * 기타 ::
 * 1. 기준 키는 int uid (AudioClips enum 값) 입니다. string token 진입점은 없습니다.
 * 2. 에디터 preview 기능은 별도 partial에서만 동작합니다.
 * =========================================================
 */
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.14 앞부분 재생 Play(uid, maxSeconds), PlayClick virtual
 *
 * # 변경
 * - Play(int uid, float maxSeconds) 오버로드. 전용 소스 목록에서 쉬는 소스를 빌려 PlayScheduled 로 재생하고 SetScheduledEndTime 으로 끝낸다.
 * - PlayClick 을 virtual 로 바꿨다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-14): 긴 경보 클립을 짧게 끊어 반복하는 경고음을 게임 코드가 소스를 직접 만들지 않고 재생한다. 이름은 Play 그대로, 인자만 다른 오버로드.
 * - 사용자 결정 (2026-12-14): 기본 클릭음을 여러 개 중 고르는 것은 파생 클래스가 맡는다. HCUP 변경은 virtual 하나로 한정.
 *
 * # 주의
 * - 같은 클립을 쓰는 루프 (PlayLoop) 와 소스가 달라 서로 멈추지 않는다.
 * - 끝 시각은 오디오 DSP 시계 기준이라 timeScale 의 영향을 받지 않는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.12 BGM 페이드 인자 · 덕킹 · 루프 · 대사 중첩
 *
 * # 변경
 * - PlayBGM(uid, fadeInSeconds, ignoreSameClip), StopBGM(fadeOutSeconds), FadeBgmVolume(target01, seconds) 를 추가했다. 기존 PlayBGM(uid, bool) · StopBGM() 은 그대로 동작한다.
 * - BGM 믹서 값을 설정 볼륨 x 페이드 x 덕킹으로 계산한다 (_ApplyBgmMixer). 정지 페이드는 볼륨 사본 대신 페이드 배율을 내린다.
 * - PlayVoice 에 stopPrevious 를 추가했다. false 면 PlayOneShot 으로 겹쳐 재생한다. 기본값은 같은 날 사용자 결정으로 true (이전 동작과 같음).
 * - 루프 PlayLoop · StopLoop · StopAllLoops · IsLoopPlaying 을 AudioManager.Loop.cs 에 두었다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-11, 오디오 통합 설계 44 G1 · G2): AudioManager 는 로드 · 해제 · 재생 · 루프 · 페이드만 한다. 페이드 시간은 호출자가 정한다. 대사 기본은 PlayOneShot 과 같게.
 *
 * # 주의
 * - 정지 페이드 중 SetBgmVolume 을 바꾸면 이제 바로 반영된다 (이전에는 페이드가 시작 때 볼륨 사본을 썼다).
 * - 페이드인 중 다른 곡을 PlayBGM 하면 곡이 바로 바뀌고 새 페이드가 이어진다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.10 string token 진입점 제거
 *
 * # 변경
 * - PrewarmToken(string) · PrewarmTokens · ReleaseToken(string) · PlayUI / Play / Play3D x2 / PlayBGM 의 string 오버로드, TryGetLoadedClip(string), _NormalizeToken 을 지웠다.
 * - PrewarmToken(int) 가 에디터 preview 에 uid 를 기록한다. 영역 이름 "Public - Play (token)" 을 "Public - Play Control" 로 바꿨다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): 카탈로그 token 문자열을 없앤다. 재생 · 프리웜 · 해제는 uid 하나로 한다.
 *
 * # 주의
 * - PrewarmToken(int) · ReleaseToken(int) 는 이름만 옛 표기다. 생성 코드 AudioPlay 가 이 이름을 부른다.
 * - 이름 (Addressables 주소) 로드는 IAudioClipRepository 의 주소 진입점에만 남았다. 이 매니저에는 주소 재생 API 가 없다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.02 BGM 정지 페이드 시간을 Inspector 로
 *
 * # 변경
 * - 상수 BGM_STOP_FADE_SECONDS 를 직렬화 필드 bgmStopFadeSeconds 로 바꾼다. [Range] 슬라이더 0.05 ~ 3초, 기본 0.6초.
 *
 * # 이유
 * - 씬 · 프리팹마다 정지 페이드 길이를 오브젝트에서 조정한다.
 * - 0 이면 페이드 속도 계산이 나눗셈 0 이 되므로 최소값을 둔다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.02 BGM 정지 경로 단순화
 *
 * # 변경
 * - StopBGM(float fadeOut) 를 인자 없는 일반 함수 StopBGM() 로 바꾼다. 페이드는 내부 비동기 _FadeOutBgmAsync 가 맡는다.
 * - 페이드 시간은 BGM_STOP_FADE_SECONDS (0.6초). 정지 중 PlayBGM 이 오면 남은 시간이 BGM_SWITCH_FADE_SECONDS (0.2초) 보다 길 때만 그 안에 끝나도록 빠르게 내리고, 끝나면 그 곡을 재생한다.
 * - 정지 중 StopBGM 은 경고를 남기고, 정지 중 PlayBGM 으로 예약된 다음 곡이 있으면 취소한다 (마지막 요청인 정지가 이긴다).
 * - 페이드 대상을 AudioSource.volume 에서 BGM 믹서로 바꾼다. bgmVolume01 을 지역 값으로 복사해 0 까지 내리고, 끝나면 bgmVolume01 로 되돌린다.
 * - bgmFadeVersion · isBgmFading · bgmFadeStartVolume · _CancelBgmFade 와 protected 페이드 훅 (BeginBgmFade 등) 을 지운다. 상태는 isBgmStopping · pendingBgmClip 두 개다.
 *
 * # 이유
 * - 외부는 정지만 요청하고 페이드 방식은 매니저가 정한다. 세대 번호와 복원 볼륨은 정지 중 상태 하나로 대신할 수 있었다.
 * - BGM 볼륨 변수가 이미 있어 복원용 필드가 따로 필요 없다.
 *
 * # 주의
 * - 정지 중 들어온 PlayBGM 은 ignoreSameClip 과 무관하게 페이드가 끝난 뒤 처음부터 재생한다. 정지 중 PlayBGM 이 여러 번이면 마지막 곡만 재생한다.
 * - 정지 중 SetBgmVolume 을 부르면 그 프레임 이후 페이드 값이 믹서를 덮고, 정지가 끝나면 새 bgmVolume01 로 돌아간다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.02 상속 개방 · 한 번 재생 무음 정책
 *
 * # 변경
 * - sealed 제거 (AudioManager.cs, AudioManager.Preview.cs).
 * - sfx / ui / bgm / voice 소스를 protected 읽기 전용 속성으로 연다. 필드와 직렬화는 그대로다.
 * - _TryGetLoadedClip 을 protected TryGetLoadedClip 으로 바꾼다 (두 오버로드).
 * - BGM 페이드 훅 BeginBgmFade · IsBgmFadeCurrent · BgmFadeRestVolume · EndBgmFade 추가. StopBGM 도 이 훅을 쓴다.
 * - IsOneShotAudible 추가. PlayUI · Play · Play3D · PlayVoice 는 음소거 · 마스터 0 · 채널 0 이면 재생하지 않는다.
 *
 * # 이유
 * - 프로젝트 전용 기능은 패키지를 고치지 않고 파생 클래스에 둔다. 파생 클래스가 같은 소스와 믹서 경로를 쓰려면 접근점이 필요하다.
 * - 페이드 인을 파생 쪽에서 하려면 페이드 아웃과 같은 세대 번호를 공유해야 서로 볼륨을 덮어쓰지 않는다.
 * - 들리지 않는 한 번 재생을 채널마다 다르게 처리하지 않도록 판정을 한 규칙으로 모았다.
 *
 * # 주의
 * - BGM 은 무음 규칙을 쓰지 않는다. 건너뛰면 음소거를 풀어도 곡이 다시 나오지 않는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.01 BGM 페이드아웃을 새 재생 요청이 취소
 *
 * # 변경
 * - bgmFadeVersion · isBgmFading · bgmFadeStartVolume 추가. StopBGM 페이드 루프는 매 프레임 세대를 확인하고 바뀌면 멈춘다.
 * - PlayBGM (uid / token) 과 StopBGM 은 시작할 때 _CancelBgmFade 로 진행 중인 페이드를 무효로 하고 볼륨을 되돌린다.
 *
 * # 이유
 * - 페이드 중 PlayBGM 으로 튼 새 곡을 루프 끝의 bgmAudio.Stop() 이 멈췄다.
 * - 페이드가 낮춘 볼륨이 남아 새 곡이 줄어든 볼륨으로 재생됐다.
 *
 * # 주의
 * - 페이드 도중 매니저가 파괴되는 경우는 이번 변경 범위 밖이다 (기존과 같음).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.06 볼륨 적용값 보관 · 대사 / 음소거 저장
 *
 * # 변경
 * - 채널별 적용값(master · sfx · ui · bgm · voice)을 필드로 기억한다. Get{Channel}Volume01 · Is{Channel}On 은 저장값이 아니라 적용값을 돌려준다.
 * - GetVoiceVolume01 을 추가했다. SetVoiceVolume · SetMute 에 save 인자를 붙여 Audio.Voice · Audio.Mute 로 저장하고, 시작할 때 복원한다.
 * - SaveVolumes 를 추가했다. save: false 로 바꾼 적용값을 한 번에 저장한다.
 * - voiceAudio 가 비어 있으면 대사 볼륨은 값만 기억한다. 대사를 쓰지 않는 프로젝트에서 시작할 때마다 오류가 나지 않게 한다.
 *
 * # 이유
 * - 볼륨 · 음소거의 정본은 이 매니저가 저장한 값이다. 사용하는 쪽은 상태를 따로 두지 않고 이 값을 읽고 쓴다.
 * - 종전 Get 은 저장값을 읽어, 슬라이더를 끄는 동안 save: false 로 적용한 값을 돌려주지 못했다.
 *
 * # 주의
 * - _GetLocalMixerVolume01 은 이제 쓰는 곳이 없다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.06 대사 볼륨 추가
 *
 * # 변경
 * - SetVoiceVolume(float) 를 추가했다. voiceAudio 의 소스 볼륨을 바꾼다.
 *
 * # 이유
 * - 대사 볼륨을 다른 채널과 따로 조절해야 한다. 믹서에 대사 그룹 · 파라미터가 없어 소스 볼륨으로 둔다.
 *
 * # 주의
 * - 대사 소스를 효과음 그룹에 연결하면 효과음 볼륨이 대사에도 곱해진다. 대사만 따로 조절하려면 마스터 그룹에 연결한다.
 * - 저장하지 않는다. 사용하는 쪽이 값을 저장하고 시작할 때 다시 부른다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.06 음소거 추가
 *
 * # 변경
 * - SetMute(bool) / IsMuted 를 추가했다. 음소거 중에는 마스터 믹서를 MIN_DB 로 두고, 해제하면 마지막 마스터 볼륨으로 되돌린다.
 * - masterVolume01 필드로 마지막 마스터 볼륨을 기억한다. 음소거 중 SetMasterVolume 은 값만 기억하고 믹서에는 적용하지 않는다.
 *
 * # 이유
 * - 음소거해도 이전 볼륨이 유지되어야 한다. 마스터 볼륨을 0 으로 저장하는 방식은 그 값을 잃는다.
 * - 모든 소스가 믹서 그룹을 거치므로 마스터 믹서 한 곳에서 끈다. AudioSource 마다 mute 를 걸면 풀링 · 런타임 생성 소스를 따로 쫓아야 한다.
 *
 * # 주의
 * - 음소거 상태는 저장하지 않는다. 앱을 다시 켤 때 음소거를 복원하려면 사용하는 쪽이 저장하고 SetMute 를 다시 부른다.
 * - 믹서 그룹을 거치지 않는 AudioSource 는 음소거되지 않는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.05 대사 재생 추가
 *
 * # 변경
 * - voiceAudio 소스와 PlayVoice(uid) / StopVoice 를 추가했다. PlayVoice 는 재생 중인 대사를 멈추고 새 대사를 재생한다.
 *
 * # 이유
 * - Play(uid) 는 PlayOneShot 이라 연속 재생하면 대사가 겹친다. 대사는 한 번에 하나만 들려야 한다.
 *
 * # 주의
 * - voiceAudio 를 비워 두면 재생하지 않고 오류를 남긴다. 다른 채널로 대신 재생하면 그 채널의 소리를 멈추게 된다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 Resources 루트 설정 추가
 *
 * # 변경
 * - resourcesRoot 직렬화 필드와 ResourcesRoot 속성을 추가했다. [HShowIf] 로 loadMode 가 Resources 일 때만 인스펙터에 보인다.
 *
 * # 이유
 * - 카탈로그 엔트리는 path(루트 아래 디렉토리) + token(파일명) 을 쓴다. Resources 로드 키는 {루트}/{path}/{token} 이고 루트는 프로젝트 전역 값이다 (사용자 결정).
 *
 * # 주의
 * - 아직 로드 키에 쓰지 않는다. 카탈로그 생성기의 path 의미 변경과 함께 로드 키에 연결한다 (AddressableNaming 4단계).
 *
 * =============================================================================
 */
#endif
