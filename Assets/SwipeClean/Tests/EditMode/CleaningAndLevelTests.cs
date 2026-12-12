using NUnit.Framework;
using SwipeClean.Cleaning;
using SwipeClean.Levels;
using UnityEngine;

namespace SwipeClean.Tests.EditMode
{
    public sealed class CleaningAndLevelTests
    {
        [Test]
        public void TutorialCloth_SlowWipeIsStrongerAndPressureWidensContact()
        {
            var profile = ClothWipeProfile.TutorialOil;
            var light = profile.Resolve(0f, 0f);
            var fast = profile.Resolve(1f, 0f);
            var firm = profile.Resolve(0f, 1f);

            Assert.That(fast.StrengthPerSecond, Is.LessThan(light.StrengthPerSecond).And.GreaterThan(0f));
            Assert.That(firm.StrengthPerSecond, Is.GreaterThan(light.StrengthPerSecond));
            Assert.That(firm.RadiusUv, Is.GreaterThan(light.RadiusUv).And.LessThanOrEqualTo(0.08f));
            Assert.That(light.RadiusUv, Is.EqualTo(profile.MinimumRadiusUv).And.GreaterThanOrEqualTo(0.055f));
            Assert.That(profile.Resolve(-1f, 2f), Is.EqualTo(firm));
        }

        [Test]
        public void BrushQueue_PreservesOrderAndReportsOverflow()
        {
            var queue = new BrushCommandQueue(2);
            var first = Command(1);
            var second = Command(2);

            Assert.That(queue.TryEnqueue(first), Is.True);
            Assert.That(queue.TryEnqueue(second), Is.True);
            Assert.That(queue.TryEnqueue(Command(3)), Is.False);
            Assert.That(queue.TryDequeue(out var dequeued), Is.True);
            Assert.That(dequeued.Sequence, Is.EqualTo(1));
        }

        [Test]
        public void BrushCommand_ClampsUnsafeValues()
        {
            var command = new BrushCommand(-1, BrushOperation.Clean, new Vector2(-2f, 5f), Vector2.zero,
                9f, 2f, -1f, 99f, 2f, 1f, 1);

            Assert.That(command.LayerIndex, Is.Zero);
            Assert.That(command.CenterUv, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(command.RadiusUv, Is.EqualTo(0.5f));
            Assert.That(command.DeltaTime, Is.EqualTo(1f / 15f));
        }

        [Test]
        public void Objective_RequiresTwoPassingSnapshots()
        {
            var evaluator = new ObjectiveEvaluator(0.9f, 0.985f, 0.002f);
            Assert.That(evaluator.Evaluate(0.99f), Is.EqualTo(ObjectiveSignal.InspectSuggested));
            Assert.That(evaluator.Evaluate(0.99f), Is.EqualTo(ObjectiveSignal.Completed));
            Assert.That(evaluator.Evaluate(1f), Is.EqualTo(ObjectiveSignal.None));
        }

        [Test]
        public void Session_CompletesWithDeterministicDuration()
        {
            var now = 100d;
            using var session = new LevelSession("level_01", () => now,
                new ObjectiveEvaluator(0.9f, 0.98f, 0.002f));
            var completed = false;
            session.Completed += _ => completed = true;
            session.Start();
            now = 112d;

            session.RecordCleanliness(0.99f);
            session.RecordCleanliness(0.99f);

            Assert.That(completed, Is.True);
            Assert.That(session.State, Is.EqualTo(LevelSessionState.Completed));
        }

        [Test]
        public void PrototypeObjectives_UseTheSpecifiedThresholds()
        {
            var fingerprint = PrototypeLevel.Fingerprint.CreateObjective();
            Assert.That(fingerprint.Evaluate(0.89f), Is.EqualTo(ObjectiveSignal.InspectSuggested));
            Assert.That(fingerprint.Evaluate(0.89f), Is.EqualTo(ObjectiveSignal.None));
            Assert.That(fingerprint.Evaluate(0.90f), Is.EqualTo(ObjectiveSignal.None));
            Assert.That(fingerprint.Evaluate(0.90f), Is.EqualTo(ObjectiveSignal.Completed));

            var dust = PrototypeLevel.Dust.CreateObjective();
            Assert.That(dust.Evaluate(0.86f), Is.EqualTo(ObjectiveSignal.None));
            Assert.That(dust.Evaluate(0.87f), Is.EqualTo(ObjectiveSignal.InspectSuggested));
            Assert.That(dust.Evaluate(0.91f), Is.EqualTo(ObjectiveSignal.None));
            Assert.That(dust.Evaluate(0.91f), Is.EqualTo(ObjectiveSignal.None));
            Assert.That(dust.Evaluate(0.92f), Is.EqualTo(ObjectiveSignal.None));
            Assert.That(dust.Evaluate(0.92f), Is.EqualTo(ObjectiveSignal.Completed));
        }

        [Test]
        public void Session_PauseStopsClockAndRequiresTwoFreshSamples()
        {
            var now = 100d;
            var duration = -1d;
            using var session = new LevelSession(PrototypeLevel.Fingerprint.Id, () => now,
                PrototypeLevel.Fingerprint.CreateObjective());
            session.Completed += result => duration = result.DurationSeconds;
            session.Start();
            now = 104d;
            session.RecordCleanliness(0.90f);
            session.SetPaused(true);
            now = 120d;
            Assert.That(session.RecordCleanliness(1f), Is.EqualTo(ObjectiveSignal.None));
            Assert.That(session.Cleanliness01, Is.EqualTo(0.90f));
            session.SetPaused(false);
            now = 123d;
            Assert.That(session.RecordCleanliness(0.90f), Is.EqualTo(ObjectiveSignal.None));
            Assert.That(session.RecordCleanliness(0.90f), Is.EqualTo(ObjectiveSignal.Completed));
            Assert.That(duration, Is.EqualTo(7d));
        }

        private static BrushCommand Command(uint sequence) => new BrushCommand(0, BrushOperation.Clean,
            Vector2.one * 0.5f, Vector2.right, 0.05f, 0.7f, 1f, 0f, 0f, 1f / 60f, sequence);
    }
}

