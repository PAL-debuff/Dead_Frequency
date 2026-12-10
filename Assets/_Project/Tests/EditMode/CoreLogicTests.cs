using DeadFrequency.Controller.Combat;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using DeadFrequency.Network;
using NUnit.Framework;
using UnityEngine;

namespace DeadFrequency.Tests
{
    /// <summary>Pure gameplay and networking rules that must not regress.</summary>
    public class CoreLogicTests
    {
        // ------------------------------------------------------------------ prediction

        /// <summary>Client prediction only works if the motor gives identical results for identical inputs.</summary>
        [Test]
        public void Motor_IsDeterministic_ForTheSameInputs()
        {
            var a = new GameObject("A").AddComponent<CharacterController>();
            var b = new GameObject("B").AddComponent<CharacterController>();
            try
            {
                // Far apart, so the two controllers never touch each other.
                var offset = new Vector3(100f, 0f, 0f);
                PlayerMotor.Place(b, offset);
                var sa = new MotorState();
                var sb = new MotorState { Position = offset };
                var settings = MotorSettings.Default;
                for (int tick = 0; tick < 120; tick++)
                {
                    var move = new Vector2(Mathf.Cos(tick * 0.1f), Mathf.Sin(tick * 0.07f));
                    var input = PlayerInputFrame.Create(tick, move, tick * 3f, tick % 40 == 0);
                    sa = PlayerMotor.Step(sa, input, 1f / GameConstants.TickRate, a, settings);
                    sb = PlayerMotor.Step(sb, input, 1f / GameConstants.TickRate, b, settings);
                }
                Assert.That(sa.Position, Is.EqualTo(sb.Position - offset));
                Assert.That(sa.DashCooldown, Is.EqualTo(sb.DashCooldown));
                Assert.That(sa.Position.magnitude, Is.GreaterThan(1f), "the motor should have moved");
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
            }
        }

        [Test]
        public void Motor_DoesNotMove_WhenDowned()
        {
            var c = new GameObject("C").AddComponent<CharacterController>();
            try
            {
                var input = PlayerInputFrame.Create(0, Vector2.right, 90f, true);
                var s = PlayerMotor.Step(new MotorState(), input, 1f / GameConstants.TickRate, c, MotorSettings.Default, 0f);
                Assert.That(s.Position, Is.EqualTo(Vector3.zero));
                Assert.That(s.DashTime, Is.EqualTo(0f));
            }
            finally
            {
                Object.DestroyImmediate(c.gameObject);
            }
        }

        // ------------------------------------------------------------------ bandwidth

        [Test]
        public void InputFrame_QuantizationStaysPrecise()
        {
            var frame = PlayerInputFrame.Create(7, new Vector2(0.6f, -0.8f), 123.4f, true);
            Assert.That(frame.Move.x, Is.EqualTo(0.6f).Within(1f / 127f));
            Assert.That(frame.Move.y, Is.EqualTo(-0.8f).Within(1f / 127f));
            Assert.That(frame.AimDegrees, Is.EqualTo(123.4f).Within(0.01f));
            Assert.That(frame.Dash, Is.True);
        }

        // ------------------------------------------------------------------ progression

        [Test]
        public void XpCurve_GrowsEveryLevel()
        {
            Assert.That(TeamProgression.XpForLevel(1), Is.EqualTo(Mathf.RoundToInt(3f + 3f + 0.5f)));
            for (int level = 1; level < 30; level++)
                Assert.That(TeamProgression.XpForLevel(level + 1), Is.GreaterThan(TeamProgression.XpForLevel(level)));
        }

        // ------------------------------------------------------------------ online play

        [TestCase("k7q2zp", "K7Q2ZP")]
        [TestCase("  K7Q 2ZP ", "K7Q2ZP")]
        [TestCase(null, "")]
        public void JoinCode_IsNormalized(string typed, string expected)
        {
            Assert.That(RelayConnector.NormalizeCode(typed), Is.EqualTo(expected));
        }

        // ------------------------------------------------------------------ nicknames

        [TestCase("Denis")]
        [TestCase("Glass Cannon")]
        [TestCase("Assassin")]
        [TestCase("Grapefruit")]
        [TestCase("幸存者")]
        public void NameFilter_AllowsNormalNames(string name)
        {
            Assert.That(NameFilter.IsAllowed(name), Is.True);
        }

        [TestCase("shithead")]
        [TestCase("F.u.c.k")]
        [TestCase("sh1t")]
        [TestCase("ass")]
        [TestCase("ass99")]
        [TestCase("傻逼")]
        public void NameFilter_BlocksProfanity(string name)
        {
            Assert.That(NameFilter.IsAllowed(name), Is.False);
            Assert.That(NameFilter.Clean(name), Is.EqualTo(NameFilter.Replacement));
        }
    }
}
