namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::Sims3.Gameplay;
    using global::Sims3.Gameplay.Abstracts;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.CAS;
    using global::Sims3.Gameplay.Controllers;
    using global::Sims3.Gameplay.Core;
    using global::Sims3.Gameplay.Interactions;
    using global::Sims3.Gameplay.Objects;
    using global::Sims3.Gameplay.Objects.Rewards;
    using global::Sims3.Gameplay.Skills;
    using global::Sims3.Gameplay.Socializing;
    using global::Sims3.Gameplay.Utilities;
    using global::Sims3.SimIFace;

    #region Daily chance

    // Once a day she may leave an accomplished household a lamp. The lamp is the game's own, so its genie is a bound one.
    internal static class MysticLamp
    {
        private static int day;
        private static bool cheated;
        private static AlarmHandle daily = AlarmHandle.kInvalidHandle, retry = AlarmHandle.kInvalidHandle;

        internal static void Start()
        {
            Stop();
            if (!GameUtils.IsInstalled(ProductVersion.EP6) || GameUtils.IsAnyTravelBasedWorld()) return;
            daily = AlarmManager.Global.AddAlarmDay(MysticTuning.kLampHour, DaysOfTheWeek.All, Today, "Arcana Mystic considers a gift", AlarmType.NeverPersisted, null);
        }

        internal static void Stop()
        {
            cheated = false;
            MagicLifecycle.RemoveAlarm(ref daily);
            MagicLifecycle.RemoveAlarm(ref retry);
        }

        private static void Today()
        {
            day = SimClock.ElapsedCalendarDays() + 1;
            Roll();
        }

        private static void Roll() { JournalBootstrap.TryRun(Consider); }

        private static void Consider()
        {
            retry = AlarmHandle.kInvalidHandle;
            Household household = Household.ActiveHousehold;
            MysticRecord record = MysticRegistry.Record;
            if (household == null || household.LotHome == null || record.LampDay == day || HasLamp(household)) return;
            int milestones = Milestones(household);
            if (milestones == 0) return;
            if (MysticVisits.Busy)
            {
                retry = AlarmManager.Global.AddAlarm(1f, TimeUnit.Hours, Roll, "Arcana Mystic considers a gift later", AlarmType.NeverPersisted, null);
                return;
            }
            record.LampDay = day;
            if (RandomUtil.RandomChance(Chance(milestones))) MysticVisits.RequestGift(household.LotHome);
        }

        // The cheat's visit is the real one, without the chance, the milestones or the limit of one lamp for each household.
        internal static bool Send()
        {
            Household household = Household.ActiveHousehold;
            if (!GameUtils.IsInstalled(ProductVersion.EP6) || GameUtils.IsAnyTravelBasedWorld() || household == null
                || !MysticVisits.RequestGift(household.LotHome)) return false;
            if (HasLamp(household)) MysticRegistry.Record.LampHouseholds.Remove(household.HouseholdId);
            return cheated = true;
        }

        // A surprise that falls through stays a secret, unless the cheat asked for it.
        internal static void Failed(Lot lot)
        {
            if (cheated) MysticVisits.Tell("Arcana.Mystic.Unavailable", null, lot);
            cheated = false;
        }

        internal static float Chance(int milestones)
        {
            return milestones <= 0 ? 0f : Math.Min(MysticTuning.kLampMostChance, MysticTuning.kLampChance + (milestones - 1) * MysticTuning.kLampChancePerMilestone);
        }

        private static int Milestones(Household household)
        {
            bool famous = false, author = false, fulfilled = false, painter = false;
            foreach (SimDescription sim in household.AllSimDescriptions)
            {
                if (sim == null || !sim.IsHuman || (sim.IsDead && !sim.IsPlayableGhost)) continue;
                famous |= GameUtils.IsInstalled(ProductVersion.EP3) && sim.CelebrityManager != null && sim.CelebrityManager.Level >= MysticTuning.kLampCelebrityLevel;
                fulfilled |= sim.HasCompletedLifetimeWish;
                if (sim.SkillManager == null) continue;
                Writing writing = sim.SkillManager.GetSkill<Writing>(SkillNames.Writing);
                author |= writing != null && writing.ReachedMaxLevel() && Successes(writing) >= MysticTuning.kLampBooks;
                PaintingSkill painting = sim.SkillManager.GetSkill<PaintingSkill>(SkillNames.Painting);
                painter |= painting != null && painting.ReachedMaxLevel() && painting.GetNumMasterpiecesPainted() >= MysticTuning.kLampMasterpieces;
            }
            return (famous ? 1 : 0) + (author ? 1 : 0) + (fulfilled ? 1 : 0) + (painter ? 1 : 0);
        }

        private static int Successes(Writing writing)
        {
            int count = 0;
            if (writing.WrittenBookDataList == null) return 0;
            foreach (WrittenBookData book in writing.WrittenBookDataList.Values)
                if (book != null && (book.Quality == Writing.WrittenBookQuality.Hit || book.Quality == Writing.WrittenBookQuality.BestSeller)) count++;
            return count;
        }

        private static bool HasLamp(Household household)
        {
            List<ulong> had = MysticRegistry.Record.LampHouseholds;
            return had != null && had.Contains(household.HouseholdId);
        }

        internal static void Given(Household household)
        {
            MysticRecord record = MysticRegistry.Record;
            if (record.LampHouseholds == null) record.LampHouseholds = new List<ulong>();
            record.LampHouseholds.Add(household.HouseholdId);
            cheated = false;
        }
    }

    #endregion

    #region Surprise visit

    [Persistable]
    public sealed class MysticGifting : MysticWalk
    {
        private MysticGifting() { }
        public MysticGifting(MysticSituation parent) : base(parent) { }

        protected override InteractionDefinition Walk { get { return MysticLeaveLamp.Singleton; } }
        protected override Type Step { get { return typeof(MysticLeaveLamp); } }
        protected override bool AtDoor() { return Parent.Delivered; }
        protected override void Done() { Parent.Leave(); }
        protected override void GiveUp()
        {
            MysticLamp.Failed(Lot);
            Parent.Leave();
        }
    }

    [Persistable]
    public sealed class MysticLeaveLamp : Interaction<Sim, Lot>, IPreventSocialization
    {
        public static readonly InteractionDefinition Singleton = new Definition();

        // She sneaks up like the game's burglar and never goes in. The mailbox will do if the front door is out of reach.
        protected override bool Run()
        {
            MysticSituation visit = Actor.GetSituationOfType<MysticSituation>();
            if (visit == null || !visit.Gift || visit.Delivered || Target.Household == null) return false;
            RequestWalkStyle(Sim.WalkStyle.Sneak);
            Door reached = null;
            Dictionary<Route.RouteOption, bool> options = new Dictionary<Route.RouteOption, bool>();
            options[Route.RouteOption.EnablePlanningAsCar] = false;
            if (!Target.RouteToFrontDoorOrMailbox(Actor, Sim.MinDistanceFromDoorWhenVisiting + 1f, Sim.MaxDistanceFromDoorWhenVisiting + 4f,
                ref reached, true, true, options, float.MaxValue) && (Actor.LotCurrent != Target || !Actor.IsOutside)) return false;

            GenieLamp lamp = GlobalFunctions.CreateObjectOutOfWorld("GenieLamp", ProductVersion.EP6) as GenieLamp;
            if (lamp == null) return false;
            try
            {
                StandardEntry(false);
                PutDown(lamp);
                visit.Delivered = true;
                MysticLamp.Given(Target.Household);
                StandardExit(false, false);
            }
            finally { if (!visit.Delivered) lamp.Destroy(); }
            return true;
        }

        // Beside her if there is room, or else on the spot where she stands.
        private void PutDown(GenieLamp lamp)
        {
            Vector3 spot, facing;
            World.FindGoodLocationParams search = new World.FindGoodLocationParams(Actor.Position);
            search.BooleanConstraints |= FindGoodLocationBooleans.StayInRoom;
            search.MaximumSearchRadius = 3f;
            if (!World.FindGoodLocation(lamp.ObjectId, search, out spot, out facing) || LotManager.GetLotAtPoint(spot) != Target || !StepUpTo(spot))
            {
                spot = Actor.Position;
                facing = Actor.ForwardVector;
                StepUpTo(spot);
            }
            Actor.RouteTurnToFace(spot);
            Actor.PlaySoloAnimation("a2o_object_genericSwipe_x", true);
            lamp.SetPosition(spot);
            lamp.SetForward(facing);
            lamp.AddToWorld();
            lamp.FadeIn(false);
        }

        private bool StepUpTo(Vector3 spot)
        {
            Actor.RemoveExitReason(ExitReason.RouteFailed);
            Route route = Actor.CreateRoute();
            route.DoRouteFail = false;
            return route.PlanToPointRadius(spot, 0.7f).Succeeded() && Actor.DoRoute(route);
        }

        public bool SocializationAllowed(Sim simA, Sim simB) { return false; }

        public string GreyedOutTooltipText(Sim simA, Sim simB) { return JournalText.Get("Arcana.Mystic.OnHerWay"); }

        [Persistable, DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, Lot, MysticLeaveLamp>, IUsableDuringFire
        {
            protected override string GetInteractionName(Sim actor, Lot target, InteractionObjectPair pair) { return JournalText.Get("Arcana.Mystic.WalkIn"); }
            protected override bool Test(Sim actor, Lot target, bool autonomous, ref GreyedOutTooltipCallback tooltip)
            {
                return target != null && target.Household != null;
            }
        }
    }

    #endregion
}
