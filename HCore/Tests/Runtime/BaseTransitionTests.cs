#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * BaseTransition PlayMode 테스트입니다.
 *
 * 특징 ::
 * - 순서는 시각 비교가 아니라 공유 로그의 항목 순서로 판정합니다.
 * - 대기에는 시간 상한을 둡니다. 상한을 넘으면 테스트가 실패합니다.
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
    public class BaseTransitionTests {
        const float SHORT_SECONDS = 0.1f;
        const float MID_SECONDS = 0.2f;
        const float LONG_SECONDS = 0.5f;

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

        private int _Index(string entry) => log.IndexOf(entry);

        [UnityTest]
        public IEnumerator Play_WithChild_StartsBeforeParentEnds() => UniTask.ToCoroutine(async () => {
            TimedTestTransition parent = TransitionTestUtil.Create("P", MID_SECONDS, log, owned);
            TimedTestTransition child = TransitionTestUtil.Create("W", SHORT_SECONDS, log, owned);
            TransitionTestUtil.SetChildren(parent, TransitionTestUtil.Child(child, TransitionInnerType.With));

            parent.Play();
            Assert.IsTrue(await TransitionTestUtil.WaitUntilAsync(() => parent.IsCompleted), "Parent did not complete in time.");

            Assert.GreaterOrEqual(_Index("P:PlayStart"), 0);
            Assert.GreaterOrEqual(_Index("W:PlayStart"), 0);
            Assert.Less(_Index("P:PlayStart"), _Index("P:PlayEnd"));
            Assert.Less(_Index("W:PlayStart"), _Index("P:PlayEnd"));
        });

        [UnityTest]
        public IEnumerator Play_AfterChild_StartsAfterParentEnds() => UniTask.ToCoroutine(async () => {
            TimedTestTransition parent = TransitionTestUtil.Create("P", SHORT_SECONDS, log, owned);
            TimedTestTransition child = TransitionTestUtil.Create("A", SHORT_SECONDS, log, owned);
            TransitionTestUtil.SetChildren(parent, TransitionTestUtil.Child(child, TransitionInnerType.After));

            parent.Play();
            Assert.IsTrue(await TransitionTestUtil.WaitUntilAsync(() => parent.IsCompleted), "Parent did not complete in time.");

            Assert.GreaterOrEqual(_Index("P:PlayEnd"), 0);
            Assert.Greater(_Index("A:PlayStart"), _Index("P:PlayEnd"));
        });

        [UnityTest]
        public IEnumerator Play_ParentNotCompletedWhileChildRuns() => UniTask.ToCoroutine(async () => {
            TimedTestTransition parent = TransitionTestUtil.Create("P", SHORT_SECONDS, log, owned);
            TimedTestTransition child = TransitionTestUtil.Create("A", LONG_SECONDS, log, owned);
            TransitionTestUtil.SetChildren(parent, TransitionTestUtil.Child(child, TransitionInnerType.After));

            parent.Play();
            Assert.IsFalse(parent.IsCompleted, "IsCompleted must be false right after Play.");

            // 부모 자기 연출이 끝난 시점에는 After 자식(0.5초)이 아직 돌고 있다.
            Assert.IsTrue(await TransitionTestUtil.WaitUntilAsync(() => log.Contains("P:PlayEnd")), "Parent self never ended.");
            Assert.IsFalse(parent.IsCompleted, "Parent must stay incomplete while the After child runs.");

            Assert.IsTrue(await TransitionTestUtil.WaitUntilAsync(() => parent.IsCompleted), "Parent did not complete in time.");
            Assert.Contains("A:PlayEnd", log);
        });

        [UnityTest]
        public IEnumerator Rewind_AfterChildFirst_ThenParentAndWithChildTogether() => UniTask.ToCoroutine(async () => {
            TimedTestTransition parent = TransitionTestUtil.Create("P", SHORT_SECONDS, log, owned);
            TimedTestTransition afterChild = TransitionTestUtil.Create("A", SHORT_SECONDS, log, owned);
            TimedTestTransition withChild = TransitionTestUtil.Create("W", SHORT_SECONDS, log, owned);
            TransitionTestUtil.SetChildren(parent,
                TransitionTestUtil.Child(afterChild, TransitionInnerType.After),
                TransitionTestUtil.Child(withChild, TransitionInnerType.With));

            parent.Rewind();
            Assert.IsTrue(await TransitionTestUtil.WaitUntilAsync(() => parent.IsCompleted), "Parent did not complete in time.");

            int afterEnd = _Index("A:RewindEnd");
            Assert.GreaterOrEqual(afterEnd, 0);
            Assert.Less(afterEnd, _Index("P:RewindStart"));
            Assert.Less(afterEnd, _Index("W:RewindStart"));
            Assert.Less(_Index("W:RewindStart"), _Index("P:RewindEnd"));
            Assert.Less(_Index("P:RewindStart"), _Index("P:RewindEnd"));
        });

        [UnityTest]
        public IEnumerator Close_WhileRunning_CompletesImmediatelyAndStopsChain() => UniTask.ToCoroutine(async () => {
            TimedTestTransition parent = TransitionTestUtil.Create("P", MID_SECONDS, log, owned);
            TimedTestTransition withChild = TransitionTestUtil.Create("W", MID_SECONDS, log, owned);
            TimedTestTransition afterChild = TransitionTestUtil.Create("A", SHORT_SECONDS, log, owned);
            TransitionTestUtil.SetChildren(parent,
                TransitionTestUtil.Child(withChild, TransitionInnerType.With),
                TransitionTestUtil.Child(afterChild, TransitionInnerType.After));

            parent.Play();
            await TransitionTestUtil.WaitSecondsAsync(SHORT_SECONDS / 2f);
            Assert.IsFalse(parent.IsCompleted);

            parent.Close();

            Assert.IsTrue(parent.IsCompleted, "Close must complete immediately.");
            Assert.Contains("P:CloseSelf", log);
            Assert.Contains("W:CloseSelf", log);
            Assert.Contains("A:CloseSelf", log);

            // 원래라면 부모와 With 자식이 끝나고 After 자식이 시작했을 시간보다 충분히 기다린다.
            await TransitionTestUtil.WaitSecondsAsync(MID_SECONDS + SHORT_SECONDS * 3f);
            Assert.IsFalse(log.Contains("P:PlayEnd"), "PlayEnd must not be recorded after Close.");
            Assert.IsFalse(log.Contains("W:PlayEnd"), "Child PlayEnd must not be recorded after Close.");
            Assert.IsFalse(log.Contains("A:PlayStart"), "After child must not start after Close.");
            Assert.IsTrue(parent.IsCompleted);
        });

        [UnityTest]
        public IEnumerator Play_Restart_OldRunDoesNotOverwriteNewRunState() => UniTask.ToCoroutine(async () => {
            TimedTestTransition parent = TransitionTestUtil.Create("P", LONG_SECONDS, log, owned);

            parent.Play();
            await TransitionTestUtil.WaitSecondsAsync(MID_SECONDS);
            parent.Play();

            // 옛 실행이 끝났을 시각(0.5초)을 0.1초 넘긴 지점. 새 실행은 0.7초에 끝난다.
            await TransitionTestUtil.WaitSecondsAsync(LONG_SECONDS - MID_SECONDS + SHORT_SECONDS);
            Assert.IsFalse(parent.IsCompleted, "The cancelled run must not mark the new run as completed.");
            Assert.AreEqual(0, TransitionTestUtil.CountOf(log, "P:PlayEnd"), "The cancelled run must not record PlayEnd.");

            Assert.IsTrue(await TransitionTestUtil.WaitUntilAsync(() => parent.IsCompleted), "New run did not complete in time.");
            Assert.AreEqual(2, TransitionTestUtil.CountOf(log, "P:PlayStart"));
            Assert.AreEqual(1, TransitionTestUtil.CountOf(log, "P:PlayEnd"));
        });

        [UnityTest]
        public IEnumerator Play_InactiveGameObject_CompletesImmediatelyWithWarning() => UniTask.ToCoroutine(async () => {
            TimedTestTransition parent = TransitionTestUtil.Create("P", SHORT_SECONDS, log, owned);
            parent.gameObject.SetActive(false);

            LogAssert.Expect(LogType.Warning, new Regex("inactive"));
            parent.Play();

            Assert.IsTrue(parent.IsCompleted, "Inactive Play must complete immediately.");
            Assert.IsFalse(log.Contains("P:PlayStart"), "Inactive transition must not start.");
            await UniTask.Yield();
        });
    }
}
