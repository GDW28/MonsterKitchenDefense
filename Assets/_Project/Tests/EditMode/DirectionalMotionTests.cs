using MonsterKitchen.Animation;
using NUnit.Framework;
using UnityEngine;

namespace MonsterKitchen.Tests
{
    public class DirectionalMotionTests
    {
        [TestCase(0, -1, FacingDirection.Down)]
        [TestCase(0, 1, FacingDirection.Up)]
        [TestCase(1, 0, FacingDirection.Right)]
        [TestCase(-1, 0, FacingDirection.Left)]
        public void MovementSelectsFacing(int x, int y, FacingDirection expected)
            => Assert.AreEqual(expected, new MovementFacing().Update(new Vector2(x, y)));

        [Test]
        public void StoppingAndTeleportRetainLastFacing()
        {
            var facing = new MovementFacing();
            facing.Update(Vector2.left);
            Assert.AreEqual(FacingDirection.Left, facing.Update(Vector2.zero));
            Assert.AreEqual(FacingDirection.Left, facing.Update(Vector2.up * .02f));
            Assert.AreEqual(FacingDirection.Left, facing.Update(Vector2.right * 100f));
        }

        [Test]
        public void DiagonalHysteresisAvoidsDirectionFlicker()
        {
            var facing = new MovementFacing(FacingDirection.Right);
            Assert.AreEqual(FacingDirection.Right, facing.Update(new Vector2(1, 1.1f)));
            Assert.AreEqual(FacingDirection.Up, facing.Update(new Vector2(1, 1.2f)));
            Assert.AreEqual(FacingDirection.Up, facing.Update(new Vector2(1.1f, 1)));
            Assert.AreEqual(FacingDirection.Right, facing.Update(new Vector2(1.2f, 1)));
        }

        [TestCase(WalkStyle.Chef)]
        [TestCase(WalkStyle.Normal)]
        [TestCase(WalkStyle.Rusher)]
        [TestCase(WalkStyle.Tank)]
        [TestCase(WalkStyle.Boss)]
        public void VerticalWalkMovesFeetInDepthInsteadOfSideways(WalkStyle style)
        {
            var front = CharacterMotion.Walk(0, 1, style, 0, WalkView.Front);
            var back = CharacterMotion.Walk(0, 1, style, 0, WalkView.Back);
            Assert.AreEqual(0, front.StepAxis.x);
            Assert.AreEqual(0, back.StepAxis.x);
            Assert.Less(front.StepAxis.y, 0);
            Assert.Greater(back.StepAxis.y, 0);
            Assert.AreEqual(0, front.ArmAxis.x);
            Assert.AreEqual(0, back.ArmAxis.x);
            Assert.AreEqual(0, front.Lean + back.Lean);
            Assert.Greater(front.LeftStep, 0);
            Assert.Less(front.RightStep, 0);
        }

        [Test]
        public void PlantedFootTravelsBackwardWhileOppositeFootReturnsForward()
        {
            var before = CharacterMotion.Walk(.2f, 1, WalkStyle.Chef, 0);
            var after = CharacterMotion.Walk(.3f, 1, WalkStyle.Chef, 0);
            Assert.AreEqual(0, before.LeftLift + after.LeftLift);
            Assert.Less(after.LeftStep, before.LeftStep);
            Assert.Greater(after.RightStep, before.RightStep);
            Assert.Greater(after.RightLift, 0);
        }

        [Test]
        public void LibraryHasEveryDirectionWithCorrectSizePivotAndMirroring()
        {
            var library = Resources.Load<DirectionalSprites>("DirectionalSprites");
            Assert.IsNotNull(library);
            Assert.AreEqual(14, library.sets.Length);
            foreach (var set in library.sets)
            {
                bool chef = set.key.StartsWith("chef_");
                int size = chef ? 128 : set.key.Contains("boss") ? 256 : set.key.Contains("tank") ? 176 : 144;
                foreach (var direction in new[] { FacingDirection.Down, FacingDirection.Up, FacingDirection.Left, FacingDirection.Right })
                {
                    var sprite = set.For(direction, out bool flip);
                    Assert.IsNotNull(sprite, set.key + " " + direction);
                    Assert.AreEqual(size, sprite.rect.width);
                    Assert.AreEqual(size, sprite.rect.height);
                    Assert.AreEqual(chef ? 100 : 128, sprite.pixelsPerUnit);
                    Assert.AreEqual(.5f, sprite.pivot.x / size, .001f);
                    Assert.AreEqual(chef ? .06f : .1f, sprite.pivot.y / size, .001f);
                    Assert.AreEqual(direction == FacingDirection.Left ? chef : direction == FacingDirection.Right && !chef, flip);
                }
                Assert.AreNotSame(set.down, set.up);
                Assert.AreNotSame(set.down, set.side);
            }
        }
    }
}
