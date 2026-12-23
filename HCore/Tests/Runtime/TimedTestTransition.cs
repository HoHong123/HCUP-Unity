#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 트랜지션 테스트용 파생 클래스와 도우미입니다.
 *
 * 특징 ::
 * - 정해진 unscaled 초만큼 기다리고, 시작 · 끝 · CloseSelf 를 공유 로그에 "이름:PlayStart" 형식으로 남깁니다.
 * - 취소되면 끝 항목은 남기지 않습니다.
 *
 * 사용 ::
 * - TransitionTestUtil 이 생성, 직렬화 필드 설정(리플렉션), 대기를 맡습니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace HCore.Transition.Tests {
    public sealed class TimedTestTransition : BaseTransition {
        string label;
        float seconds;
        List<string> log;

        public void Setup(string label, float seconds, List<string> log) {
            this.label = label;
            this.seconds = seconds;
            this.log = log;
        }

        protected override async UniTask PlaySelfAsync(CancellationToken ct) {
            log.Add($"{label}:PlayStart");
            await _WaitAsync(ct);
            log.Add($"{label}:PlayEnd");
        }

        protected override async UniTask RewindSelfAsync(CancellationToken ct) {
            log.Add($"{label}:RewindStart");
            await _WaitAsync(ct);
            log.Add($"{label}:RewindEnd");
        }

        protected override void CloseSelf() => log.Add($"{label}:CloseSelf");

        private UniTask _WaitAsync(CancellationToken ct) =>
            UniTask.Delay(TimeSpan.FromSeconds(seconds), DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, ct);
    }

    /// <summary> 테스트 공용 도우미. 런타임 코드를 건드리지 않고 private 직렬화 필드를 리플렉션으로 채운다. </summary>
    public static class TransitionTestUtil {
        const BindingFlags INSTANCE_NON_PUBLIC = BindingFlags.NonPublic | BindingFlags.Instance;
        const float POLL_LIMIT_SECONDS = 3f;

        public static TimedTestTransition Create(string label, float seconds, List<string> log, List<GameObject> owned) {
            GameObject go = new(label);
            owned.Add(go);
            TimedTestTransition transition = go.AddComponent<TimedTestTransition>();
            transition.Setup(label, seconds, log);
            return transition;
        }

        public static TransitionChild Child(BaseTransition transition, TransitionInnerType innerType) =>
            new TransitionChild { Transition = transition, InnerType = innerType };

        public static void SetChildren(BaseTransition parent, params TransitionChild[] children) =>
            _SetField(parent, "children", new List<TransitionChild>(children));

        public static void SetTransitions(TransitionController controller, params BaseTransition[] transitions) =>
            _SetField(controller, "transitions", new List<BaseTransition>(transitions));

        public static void SetTimeout(TransitionController controller, float seconds) =>
            _SetField(controller, "timeoutSeconds", seconds);

        /// <summary> 조건이 참이 될 때까지 unscaled 시간으로 기다린다. 상한을 넘기면 false. </summary>
        public static async UniTask<bool> WaitUntilAsync(Func<bool> condition, float limitSeconds = POLL_LIMIT_SECONDS) {
            float start = Time.realtimeSinceStartup;
            while (!condition()) {
                if (Time.realtimeSinceStartup - start > limitSeconds) return false;
                await UniTask.Yield();
            }
            return true;
        }

        public static UniTask WaitSecondsAsync(float seconds) =>
            UniTask.Delay(TimeSpan.FromSeconds(seconds), DelayType.UnscaledDeltaTime);

        public static int CountOf(List<string> log, string entry) => log.FindAll(e => e == entry).Count;

        private static void _SetField(object target, string fieldName, object value) {
            FieldInfo field = _FindField(target.GetType(), fieldName);
            Assert.IsNotNull(field, $"Field '{fieldName}' was not found on {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static FieldInfo _FindField(Type type, string fieldName) {
            for (Type t = type; t != null; t = t.BaseType) {
                FieldInfo field = t.GetField(fieldName, INSTANCE_NON_PUBLIC | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            return null;
        }
    }
}
