using MonsterKitchen.Animation;
using MonsterKitchen.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MonsterKitchen.Tests
{
    /// <summary>캐릭터 움직임(걸음, 공격 동작, 그림을 휘게 하는 메시)이 의도대로 움직이는지 확인한다.</summary>
    public class CharacterMotionTests
    {
        [Test]
        public void Walk_AlternatesFeet_AndPlantsBothWhenStopped()
        {
            var left = CharacterMotion.Walk(Mathf.PI * 1.5f, 1f, WalkStyle.Chef, 0f);
            var right = CharacterMotion.Walk(Mathf.PI * 0.5f, 1f, WalkStyle.Chef, 0f);
            Assert.Greater(left.LeftLift, 0f);
            Assert.AreEqual(0f, left.RightLift);
            Assert.Greater(right.RightLift, 0f);
            Assert.AreEqual(0f, right.LeftLift);

            var cycle = new WalkCycle();
            for (int i = 0; i < 30; i++)
                cycle.Advance(5f, 1f / 60f, WalkStyle.Chef, i / 60f);
            CharacterPose stopped = default;
            for (int i = 0; i < 20; i++)
                stopped = cycle.Advance(0f, 1f / 60f, WalkStyle.Chef, 1f);
            Assert.AreEqual(0f, cycle.Weight);
            Assert.AreEqual(0f, stopped.LeftLift + stopped.RightLift);
            Assert.AreEqual(0f, stopped.LeftStep + Mathf.Abs(stopped.RightStep));
        }

        [Test]
        public void RootAndTeleport_DoNotAdvanceWalkPhase()
        {
            var cycle = new WalkCycle();
            cycle.Advance(2f, 0.05f, WalkStyle.Normal, 0f);
            float phase = cycle.Phase;
            cycle.Advance(2f, 0.05f, WalkStyle.Normal, 0f, rooted: true);
            Assert.AreEqual(phase, cycle.Phase);
            cycle.Advance(100f, 0.05f, WalkStyle.Normal, 0f);
            Assert.AreEqual(phase, cycle.Phase);
        }

        [Test]
        public void SlowingEnemy_SlowsFootCadence()
        {
            var normal = new WalkCycle();
            var slow = new WalkCycle();
            normal.Advance(1f, 0.08f, WalkStyle.Normal, 0f);
            slow.Advance(0.5f, 0.08f, WalkStyle.Normal, 0f);
            Assert.AreEqual(normal.Phase * 0.5f, slow.Phase, 0.0001f);
        }

        [TestCase(Element.Fire)]
        [TestCase(Element.Water)]
        [TestCase(Element.Grass)]
        public void Attack_ReleasesAfterWindup_AndSettlesBeforeNextShot(Element element)
        {
            // 가장 빠른 공격: 불꼬몽(0.5초)에 다 같이 힘내!(공격 속도 1.5배)
            float interval = 0.5f / 1.5f;
            float windup = CharacterMotion.WindupSeconds(element, interval);
            float duration = CharacterMotion.AttackDuration(interval, windup);
            var prepare = CharacterMotion.Attack(element, 5, windup * 0.9f, windup, duration, Vector2.left, 0f);
            var release = CharacterMotion.Attack(element, 5, windup, windup, duration, Vector2.left, 0f);
            var settled = CharacterMotion.Attack(element, 5, interval, windup, duration, Vector2.left, 0f);
            Assert.Greater(prepare.Windup, 0.5f);
            Assert.AreEqual(0f, prepare.Strike);
            Assert.AreEqual(0f, release.Windup);
            Assert.Greater(release.Strike, 1f);
            Assert.AreEqual(0f, settled.Strike + settled.Windup + settled.Recover);
            Assert.Less(duration, interval);
        }

        [Test]
        public void Rig_DeformsVerticesWithoutChangingSpriteOrUV_AndRestoresSource()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Sprites/Characters/chef_blue.png");
            Assert.IsNotNull(sprite);
            Assert.IsNotNull(Resources.Load<Material>("CharacterMotion"), "Resources/CharacterMotion 재질이 있어야 한다.");
            var go = new GameObject("motion test");
            try
            {
                var source = go.AddComponent<SpriteRenderer>();
                source.sprite = sprite;
                var rig = SpriteMotionRig.Attach(source);
                rig.RenderPose(default);
                var idle = rig.AnimatedMesh.vertices;
                var uv = rig.AnimatedMesh.uv;
                Assert.AreEqual(new Vector2(sprite.rect.xMin / sprite.texture.width, sprite.rect.yMin / sprite.texture.height), uv[0]);
                Assert.AreEqual(new Vector2(sprite.rect.xMax / sprite.texture.width, sprite.rect.yMax / sprite.texture.height), uv[uv.Length - 1],
                    "투명 여백을 잘라 낸 UV를 쓰면 좁은 요리사나 넓은 돌격형이 정사각형으로 늘어난다.");

                rig.RenderPose(CharacterMotion.Walk(Mathf.PI * 0.5f, 1f, WalkStyle.Chef, 0f));
                var walking = rig.AnimatedMesh.vertices;
                float maxDelta = 0f;
                for (int i = 0; i < idle.Length; i++)
                    maxDelta = Mathf.Max(maxDelta, Vector3.Distance(idle[i], walking[i]));
                Assert.Greater(maxDelta, 0.025f, "걸을 때 발·팔이 눈에 띄게 움직여야 한다.");
                CollectionAssert.AreEqual(uv, rig.AnimatedMesh.uv);
                Assert.AreSame(sprite, source.sprite);
                Assert.IsTrue(source.forceRenderingOff);

                rig.RenderPose(default);
                CollectionAssert.AreEqual(idle, rig.AnimatedMesh.vertices, "자세가 쌓여서 모양이 틀어지면 안 된다.");
                Object.DestroyImmediate(rig);
                Assert.IsFalse(source.forceRenderingOff);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
