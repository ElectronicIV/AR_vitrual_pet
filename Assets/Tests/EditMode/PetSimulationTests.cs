using System;
using NUnit.Framework;
using TetoPet.Simulation;
using UnityEngine;

namespace TetoPet.Tests
{
    public class PetSimulationTests
    {
        static readonly DateTime Noon = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Local);
        static readonly DateTime Midnight = new DateTime(2026, 11, 29, 0, 0, 0, DateTimeKind.Local);
        const double Hour = 3600;

        PetConfig config;

        [SetUp]
        public void SetUp() => config = ScriptableObject.CreateInstance<PetConfig>();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(config);

        PetSimulation NewPet(Action<PetState> setup = null)
        {
            var sim = new PetSimulation(config, new PetState(), new System.Random(1));
            sim.Hatch("Teto", 0);
            setup?.Invoke(sim.State);
            return sim;
        }

        /// <summary>Advances while keeping the other needs full, to look at one need alone.</summary>
        static void AdvanceIsolated(PetSimulation sim, double seconds, DateTime end, params PetNeed[] keepFull)
        {
            const double chunk = 60;
            for (double t = seconds; t > 0; t -= chunk)
            {
                sim.Advance(Math.Min(chunk, t), end.AddSeconds(-(t - Math.Min(chunk, t))));
                foreach (var need in keepFull) Refill(sim, need);
            }
        }

        static void Refill(PetSimulation sim, PetNeed need)
        {
            if (need == sim.Hunger) sim.State.hunger = 100;
            if (need == sim.Energy) sim.State.energy = 100;
            if (need == sim.Fun) sim.State.fun = 100;
            if (need == sim.Cleanliness) sim.State.cleanliness = 100;
        }

        // ---------- birth ----------

        [Test]
        public void Hatch_StartsAliveWithStartValues()
        {
            var sim = new PetSimulation(config, new PetState());
            Assert.AreEqual(LifeStage.Unborn, sim.State.stage);
            sim.Hatch("  Momo ", 42);
            Assert.AreEqual(LifeStage.Alive, sim.State.stage);
            Assert.AreEqual("Momo", sim.State.name);
            Assert.AreEqual(config.startValue, sim.Hunger.Value);
            Assert.AreEqual(100f, sim.Health);
        }

        // ---------- hunger ----------

        [Test]
        public void Hunger_EmptiesInEightHoursAwake()
        {
            var sim = NewPet(s => s.hunger = 100);
            AdvanceIsolated(sim, 4 * Hour, Noon, sim.Energy, sim.Fun, sim.Cleanliness);
            Assert.AreEqual(50f, sim.Hunger.Value, 0.5f);
        }

        [Test]
        public void Hunger_DrainsAtHalfSpeedAsleep()
        {
            var sim = NewPet(s => { s.hunger = 100; s.energy = 0; s.asleep = true; });
            sim.Advance(4 * Hour, Noon); // 4 h asleep: energy refills to 66, still asleep
            Assert.IsTrue(sim.IsAsleep);
            Assert.AreEqual(75f, sim.Hunger.Value, 0.5f);
        }

        [Test]
        public void Hunger_EatingWhenNearlyFull_MakesStuffedAndLessFun()
        {
            var sim = NewPet(s => { s.hunger = 95; s.fun = 50; });
            PetEvent? stuffed = null;
            sim.EventRaised += e => { if (e == PetEvent.Stuffed) stuffed = e; };
            sim.Feed();
            Assert.AreEqual(100f, sim.Hunger.Value);
            Assert.AreEqual(50f - config.stuffedFunPenalty, sim.Fun.Value);
            Assert.IsNotNull(stuffed);
        }

        [Test]
        public void Hunger_CannotEatAsleep()
        {
            var sim = NewPet(s => { s.hunger = 20; s.asleep = true; });
            Assert.IsFalse(sim.Feed());
            Assert.AreEqual(20f, sim.Hunger.Value);
        }

        // ---------- energy ----------

        [Test]
        public void Energy_DrainsFasterAtNight()
        {
            var day = NewPet(s => s.energy = 100);
            var night = NewPet(s => s.energy = 100);
            AdvanceIsolated(day, 1 * Hour, Noon, day.Hunger, day.Fun, day.Cleanliness);
            AdvanceIsolated(night, 1 * Hour, Midnight, night.Hunger, night.Fun, night.Cleanliness);
            float dayLoss = 100 - day.Energy.Value, nightLoss = 100 - night.Energy.Value;
            Assert.AreEqual(config.nightFactor, nightLoss / dayLoss, 0.01f);
        }

        [Test]
        public void Energy_RecoversOnlyAsleep_AndWakesUpWhenFull()
        {
            var sim = NewPet(s => s.energy = 40);
            sim.Sleep();
            sim.Advance(1 * Hour, Noon);
            Assert.Greater(sim.Energy.Value, 40f);
            sim.Advance(6 * Hour, Noon.AddHours(6));
            Assert.IsFalse(sim.IsAsleep, "wakes up by itself once rested");
        }

        [Test]
        public void Energy_PassesOutAtZero_AndCannotBeWokenEarly()
        {
            var sim = NewPet(s => s.energy = 2);
            sim.Play(); // costs 3 energy
            Assert.IsTrue(sim.IsAsleep);
            Assert.IsTrue(sim.State.passedOut);
            Assert.IsFalse(sim.Wake());
            sim.Advance(2 * Hour, Noon); // +33 energy
            Assert.IsTrue(sim.Wake());
        }

        [Test]
        public void Energy_WakingUpEarly_MakesGrumpy()
        {
            var sim = NewPet(s => { s.energy = 50; s.fun = 50; s.asleep = true; });
            sim.Wake();
            Assert.AreEqual(50f - config.grumpyFunPenalty, sim.Fun.Value);
        }

        // ---------- fun ----------

        [Test]
        public void Fun_IsPausedAsleep()
        {
            var sim = NewPet(s => { s.fun = 60; s.asleep = true; s.energy = 0; });
            sim.Advance(3 * Hour, Noon);
            Assert.AreEqual(60f, sim.Fun.Value);
        }

        [Test]
        public void Fun_DrainsFasterWhenIgnored()
        {
            var attended = NewPet(s => s.fun = 100);
            var ignored = NewPet(s => { s.fun = 100; s.secondsSinceInteraction = 10 * 3600; });
            attended.Advance(60, Noon);
            ignored.Advance(60, Noon);
            Assert.Greater(100 - ignored.Fun.Value, 1.9f * (100 - attended.Fun.Value));
        }

        [Test]
        public void Fun_RepeatedFetchGetsBoring()
        {
            var sim = NewPet(s => { s.fun = 0; s.energy = 100; });
            float first = sim.Play();
            float second = sim.Play();
            Assert.AreEqual(config.fetchFun, first, 0.001f);
            Assert.AreEqual(first * config.boredomFactor, second, 0.001f);
            sim.State.secondsSinceThrow = config.boredomWindowMinutes * 60 + 1; // a new session later
            Assert.AreEqual(config.fetchFun, sim.Play(), 0.001f);
        }

        [Test]
        public void Fun_PettingHasACooldown()
        {
            var sim = NewPet(s => s.fun = 50);
            Assert.AreEqual(config.petFun, sim.Pet());
            Assert.AreEqual(0f, sim.Pet());
        }

        // ---------- cleanliness ----------

        [Test]
        public void Cleanliness_DoesNotDrainWithoutCrumbs()
        {
            var sim = NewPet(s => s.cleanliness = 70);
            AdvanceIsolated(sim, 10 * Hour, Noon, sim.Hunger, sim.Energy, sim.Fun);
            Assert.AreEqual(70f, sim.Cleanliness.Value);
        }

        [Test]
        public void Cleanliness_MealsDropCrumbsThatDirtyOverTime()
        {
            var sim = NewPet(s => { s.cleanliness = 100; s.hunger = 30; });
            sim.Feed();
            int crumbs = sim.Cleanliness.Crumbs;
            Assert.That(crumbs, Is.InRange(config.crumbsMin, config.crumbsMax));
            Assert.AreEqual(100 - config.eatDirt, sim.Cleanliness.Value);
            AdvanceIsolated(sim, 1 * Hour, Noon, sim.Hunger, sim.Energy, sim.Fun);
            Assert.AreEqual(100 - config.eatDirt - crumbs * config.crumbDirtPerHour, sim.Cleanliness.Value, 0.1f);
        }

        [Test]
        public void Cleanliness_SpongeRemovesCrumbsAndScrubs()
        {
            var sim = NewPet(s => { s.cleanliness = 50; s.crumbs = 1; });
            Assert.IsTrue(sim.CleanCrumb());
            Assert.IsFalse(sim.CleanCrumb());
            sim.Scrub();
            Assert.AreEqual(50 + config.scrubCleanPerStroke, sim.Cleanliness.Value);
        }

        // ---------- health and death ----------

        [Test]
        public void Health_RegeneratesWhenAllNeedsAreFine()
        {
            var sim = NewPet(s => { s.health = 50; s.hunger = s.energy = s.fun = s.cleanliness = 100; });
            sim.Advance(60, Noon);
            Assert.Greater(sim.Health, 50f);
        }

        [Test]
        public void Death_TotalNeglectKillsWithinADay_AndIsPermanent()
        {
            var sim = NewPet();
            double hours = 0;
            while (sim.IsAlive && hours < 48)
            {
                sim.Advance(Hour, Noon.AddHours(hours));
                hours++;
            }
            Assert.AreEqual(LifeStage.Dead, sim.State.stage);
            Assert.That(hours, Is.InRange(8, 24));
            Assert.AreNotEqual(DeathCause.None, sim.State.deathCause);
            Assert.IsFalse(sim.Feed());
            sim.Advance(10 * Hour, Noon.AddHours(60));
            Assert.AreEqual(LifeStage.Dead, sim.State.stage);
        }

        [Test]
        public void Death_CauseIsTheMostNeglectedNeed()
        {
            var sim = NewPet(s => { s.hunger = 0; s.health = 1; });
            AdvanceIsolated(sim, 1 * Hour, Noon, sim.Energy, sim.Fun, sim.Cleanliness);
            Assert.AreEqual(DeathCause.Starved, sim.State.deathCause);
        }

        // ---------- time ----------

        [Test]
        public void CatchUp_MatchesLivePlay()
        {
            var live = NewPet();
            var catchUp = NewPet();
            DateTime start = Noon;
            for (int frame = 1; frame <= 6 * 3600 * 2; frame++) // 6 h of frames at 0.5 s
                live.Advance(0.5, start.AddSeconds(frame * 0.5));
            catchUp.Advance(6 * Hour, start.AddHours(6));
            Assert.AreEqual(live.Hunger.Value, catchUp.Hunger.Value, 0.01f);
            Assert.AreEqual(live.Energy.Value, catchUp.Energy.Value, 0.01f);
            Assert.AreEqual(live.Fun.Value, catchUp.Fun.Value, 0.01f);
            Assert.AreEqual(live.Health, catchUp.Health, 0.01f);
        }

        [Test]
        public void CatchUp_UsesTheTimeOfDayOfEachStep()
        {
            var sim = NewPet(s => s.energy = 100);
            var reference = NewPet(s => s.energy = 100);
            // 2 h ending at 23:00: one hour of day (21-22) and one of night (22-23)
            AdvanceIsolated(sim, 2 * Hour, Noon.Date.AddHours(23), sim.Hunger, sim.Fun, sim.Cleanliness);
            AdvanceIsolated(reference, 2 * Hour, Noon, reference.Hunger, reference.Fun, reference.Cleanliness);
            float dayRate = (100 - reference.Energy.Value) / 2;
            Assert.AreEqual(dayRate * (1 + config.nightFactor), 100 - sim.Energy.Value, 0.05f);
        }
    }
}
