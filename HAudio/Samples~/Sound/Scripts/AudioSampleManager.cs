using HAudio.Core;
using HInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HAudio.Sample.Sound {
    public class AudioSampleManager : MonoBehaviour {
        [System.Serializable]
        private struct SoundEntry {
            public TMP_InputField Input;
            public Button Btn;
        }

        [HTitle("Test Catalog")]
        [SerializeField]
        AudioCatalogSO testCatalog;
        [SerializeField]
        Button registerBtn;
        [SerializeField]
        Button releaseBtn;

        [HTitle("Test Play")]
        [SerializeField]
        SoundEntry play;

        [HTitle("Test BGM")]
        [SerializeField]
        SoundEntry playBgm;
        [SerializeField]
        SoundEntry stopBgm;


        private void Start() {
            registerBtn.onClick.AddListener(_OnClickRegister);
            releaseBtn.onClick.AddListener(_OnClickRelease);

            play.Btn.onClick.AddListener(_OnClickPlay);

            playBgm.Btn.onClick.AddListener(_OnClickPlayBGM);
            stopBgm.Btn.onClick.AddListener(_OnClickStop);
        }


        private void _OnClickRegister() {
            if (!testCatalog) return;
            AudioManager.Instance.PrewarmCatalog(testCatalog);
        }

        private void _OnClickRelease() {
            if (!testCatalog) return;
            AudioManager.Instance.ReleaseCatalog(testCatalog);
        }

        // 입력 칸에는 uid (AudioClips enum 값) 를 적는다. 카탈로그는 이름 문자열을 갖지 않는다.
        private void _OnClickPlay() {
            if (!_TryReadUid(play.Input, out int uid)) return;
            AudioManager.Instance.Play(uid);
        }

        private void _OnClickPlayBGM() {
            if (!_TryReadUid(play.Input, out int uid)) return;
            AudioManager.Instance.PlayBGM(uid);
        }

        private static bool _TryReadUid(TMP_InputField input, out int uid) {
            if (int.TryParse(input.text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out uid)) return true;

            Debug.LogError($"[AudioSampleManager] Input is not a uid. text={input.text}. Type the AudioClips value (int).");
            return false;
        }

        private void _OnClickStop() {
            AudioManager.Instance.StopBGM();
        }
    }
}
