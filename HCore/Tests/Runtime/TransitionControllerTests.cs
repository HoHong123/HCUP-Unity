#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * TransitionController PlayMode 테스트입니다.
 *
 * 특징 ::
 * - 순서는 시각 비교가 아니라 공유 로그의 항목 순서로 판정합니다.
 * - 시간 제한 테스트만 경과 시간을 느슨한 범위로 확인합니다.
 * =========================================================
 */
#endif

using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HCore.Transition.Tests {
    public class TransitionControllerTests {
        const float SHORT_SECONDS = 0.1f;
        const float MID_SECONDS = 0.3f;
        const float TIMEOUT_SECONDS = 0.2f;
        const float NEVER_FINISH_SECONDS = 1f;
        const float TIMEOUT_MIN_ELAPSED = 0.15f;
        const float TIMEOUT_MAX_ELAPSED = 0.8f;
        const float SAFE_TIMEOUT_SECONDS = 5f;
        const int EMPTY_PLAY_MAX_FRAMES = 3;

        List<string> log;
        List<GameObject> owned;

        [SetUp]
        public void SetUp() {
            log = new List<string>();
            owned = new List<GameObject>();
        }

        [TearDown]
        public void TearDown() {
            foreach (GameObject go in owned) {
                if (go != null) Object.Destroy(go);
            }
            owned.Clear();
        }

        private TransitionController _CreateController(float timeoutSeconds, params BaseTransition[] transitions) {
            GameObject go = new("Controller");
            owned.Add(go);
            TransitionController controller = go.AddComponent<TransitionController>();
            TransitionTestUtil.SetTransitions(controller, transitions);
            TransitionTestUtil.SetTimeout(controller, timeoutSeconds);
            return controller;
        }

        [UnityTest]
        public IEnumerator Play_StartsAllTogether_CompletesWhenAllFinish() => UniTask.ToCoroutine(async () => {
            TimedTestTransition fast = TransitionTestUtil.Create("F", SHORT_SECONDS, log, owned);
            TimedTestTransition slow = TransitionTestUtil.Create("S", MID_SECONDS, log, owned);
            TransitionController controller = _CreateController(SAFE_TIMEOUT_SECONDS, fast, slow);

            controller.Play();
            Assert.IsFalse(controller.IsCompleted, "IsCompleted must be false right after Play.");
            Assert.Contains("F:PlayStart", log);
            Assert.Contains("S:PlayStart", log);
            Assert.IsFalse(log.Contains("F:PlayEnd"), "Both must start before any of them ends.");

            // 빠른 쪽이 끝난 시점에도 느린 쪽이 남아 있으면 완료가 아니다.
            Assert.IsTrue(await TransitionTestUtil.WaitUntilAsync(() => log.Contains("F:PlayEnd")), "Fast transition never ended.");
            Assert.IsFalse(controller.IsCompleted, "Controller must wait for the slow transition.");

            Assert.IsTrue(await TransitionTestUtil.WaitUntilAsync(() => controller.IsCompleted), "Controller did not complete in time.");
            Assert.Contains("S:PlayEnd", log);
        });

        [UnityTest]
        public IEnumerator Play_EmptyList_CompletesWithinFewFrames() => UniTask.ToCoroutine(async () => {
            TransitionController controller = _CreateController(SAFE_TIMEOUT_SECONDS);

            int startFrame = Time.frameCount;
            controller.Play();
            Assert.IsTrue(await TransitionTestUtil.WaitUntilAsync(() => controller.IsCompleted, 1f), "Empty Play did not complete.");
            Assert.LessOrEqual(Time.frameCount - startFrame, EMPTY_PLAY_MAX_FRAMES);
        });

        [UnityTest]
        public IEnumerator Play_Timeout_ClosesTransitionsWithWarning() => UniTask.ToCoroutine(async () => {
            TimedTestTransition never = TransitionTestUtil.Create("N", NEVER_FINISH_SECONDS, log, owned);
            TransitionController controller = _CreateController(TIMEOUT_SECONDS, never);

            LogAssert.Expect(LogType.Warning, new Regex("did not finish"));
            float start = Time.realtimeSinceStartup;
            controller.Play();
            Assert.IsFalse(controller.IsCompleted);

            Assert.IsTrue(await TransitionTestUtil.WaitUntilAsync(() => controller.IsCompleted), "Controller did not complete by timeout.");
            float elapsed = Time.realtimeSinceStartup - start;

            Assert.GreaterOrEqual(elapsed, TIMEOUT_MIN_ELAPSED);
            Assert.Less(elapsed, TIMEOUT_MAX_ELAPSED);
            Assert.Contains("N:CloseSelf", log);
            Assert.IsFalse(log.Contains("N:PlayEnd"), "The never-finishing transition must be closed, not finished.");
            Assert.IsTrue(never.IsCompleted);
        });

        [UnityTest]
        public IEnumerator Rewind_RunsAllInReverse_CompletesWhenAllFinish() => UniTask.ToCoroutine(async () => {
            TimedTestTransition first = TransitionTestUtil.Create("A", SHORT_SECONDS, log, owned);
            TimedTestTransition second = TransitionTestUtil.Create("B", MID_SECONDS, log, owned);
            TransitionController controller = _CreateController(SAFE_TIMEOUT_SECONDS, first, second);

            controller.Rewind();
            Assert.IsFalse(controller.IsCompleted, "IsCompleted must be false right after Rewind.");
            Assert.Contains("A:RewindStart", log);
            Assert.Contains("B:RewindStart", log);

            Assert.IsTrue(await TransitionTestUtil.WaitUntilAsync(() => controller.IsCompleted), "Controller did not complete in time.");
            Assert.Contains("A:RewindEnd", log);
            Assert.Contains("B:RewindEnd", log);
            Assert.IsFalse(log.Contains("A:PlayStart"), "Rewind must not run the forward direction.");
            Assert.IsFalse(log.Contains("B:PlayStart"), "Rewind must not run the forward direction.");
        });
    }
}
