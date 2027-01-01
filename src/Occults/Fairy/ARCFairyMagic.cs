namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::Sims3.Gameplay.Abstracts;
    using global::Sims3.Gameplay.ActorSystems;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.CAS;
    using global::Sims3.Gameplay.Interactions;
    using global::Sims3.Gameplay.Utilities;
    using global::Sims3.SimIFace;

    // The single Fairy pricing path for the Grimoire, menu tests, execution and refunds.
    internal static class FairyCosts
    {
        internal static CastingRules RulesFor(SimDescription sim)
        {
            Sim live = sim == null ? null : sim.CreatedSim;
            if (live != null && FairyPower.IsFairy(live)) return MagicCasters.ReadRules(live);
            Rank rank;
            if (!FairyRankReader.TryRead(sim, out rank)) rank = Rank.Novice;
            CastingRules rules = new CastingRules(rank, CasterKind.Fairy);
            PerkRecord perks = sim == null ? null : FairyProgressStore.Ledger.ReadCommitted(sim);
            return FairyPower.Apply(sim, null, rules, perks);
        }

        internal static CostQuote Quote(CastingRules rules, FairyAbility ability, bool useDust)
        {
            float multiplier = rules.Fairy.AbilityMultiplier(ability.Tags);
            bool dust = ability.Charge == ChargeKind.Upfront && multiplier > 0f && rules.Fairy.DustEligible(ability.Tags);
            return MagicCostRules.Quote(ability.Charge, ability.BaseCost, ability.Upkeep, rules.Capacity, multiplier, dust, useDust);
        }

        internal static CostQuote Execution(Sim actor, CastingRules rules, FairyAbility ability)
        {
            CostQuote plain = Quote(rules, ability, false);
            if (!plain.DustEligible || !FairyDustSupply.HasAny(actor)) return plain;
            return Quote(rules, ability, true);
        }
    }

    internal static class FairyAbilityRules
    {
        internal static string CooldownKey(FairyAbility ability) { return "cooldown." + ability.Id; }

        internal static bool Unlocked(Sim actor, FairyAbility ability)
        {
            if (!FairyPower.IsFairy(actor) || ability == null) return false;
            CastingRules rules = MagicCasters.ReadRules(actor);
            return FairyAbilityCatalog.Unlocked(ability, rules.Rank, FairyProgressStore.Ledger.ReadCommitted(actor.SimDescription));
        }

        internal static bool Allows(Sim actor, FairyAbility ability, GameObject target, out string reason)
        {
            reason = null;
            if (!Unlocked(actor, ability)) return false;
            CastingRules rules = MagicCasters.ReadRules(actor);
            if (ability.Upkeep.Active && !FairyAuras.MayStart(actor, ability, rules, out reason)) return false;
            SpellKnowledgeSkill state = FairyPower.Read(actor.SimDescription, false);
            long ready = state == null ? 0L : state.Timer(CooldownKey(ability));
            if (ready > SimClock.CurrentTicks)
            {
                reason = ability.Id == CreateFairyDust.PowerId
                    ? JournalText.Format("Arcana.Fairy.Dust.Cooldown", actor.SimDescription.FirstName, TimeLeft(ready - SimClock.CurrentTicks))
                    : JournalText.Get("Arcana.Fairy.Cast.Cooldown");
                return false;
            }
            if (MagicSuppression.Blocks(actor, target))
            {
                reason = JournalText.Get("Arcana.Fairy.Cast.Suppressed");
                return false;
            }
            CostQuote quote = FairyCosts.Execution(actor, rules, ability);
            if (!quote.Affordable(actor, rules))
            {
                reason = JournalText.Get(quote.FullReserve ? "Arcana.Fairy.Cast.FullReserve" : "Arcana.Cast.NotEnoughPower");
                return false;
            }
            return true;
        }

        internal static string TimeLeft(long ticks)
        {
            int total = Math.Max(1, (int)Math.Ceiling(SimClock.ConvertFromTicks(ticks, TimeUnit.Minutes)));
            int hours = total / 60, minutes = total % 60;
            string hourText = hours == 1 ? JournalText.Get("Arcana.Common.Time.Hour") : JournalText.Format("Arcana.Common.Time.Hours", hours);
            string minuteText = minutes == 1 ? JournalText.Get("Arcana.Common.Time.Minute") : JournalText.Format("Arcana.Common.Time.Minutes", minutes);
            if (hours == 0) return minuteText;
            if (minutes == 0) return hourText;
            return JournalText.Format("Arcana.Common.Time.HoursAndMinutes", hourText, minuteText);
        }

        internal static float Charge(Sim actor, FairyAbility ability, CostQuote quote)
        {
            CastingRules rules = MagicCasters.ReadRules(actor);
            // Revalidate before payment: magic blocked by Occultist's Bane costs nothing.
            if (rules.Suppressed || MagicSuppression.Blocks(actor, null)) return 0f;
            // Recheck the dust pinch after the native animation so a missing item cannot leave a
            // discounted charge.
            if (quote.DustApplied && !FairyDustSupply.ConsumeOne(actor))
            {
                quote.DustApplied = false;
                quote.Upfront /= 1f - MagicCostRules.DustDiscount;
            }
            float spent = quote.Upfront > 0f
                ? (quote.FullReserve ? FairyPower.Spend(actor, rules, quote.Upfront) : MagicCasters.SpendInnate(actor, rules, quote.Upfront)) : 0f;
            if (ability.CooldownHours > 0f)
            {
                SpellKnowledgeSkill state = FairyPower.Read(actor.SimDescription, true);
                if (state != null) state.SetTimer(CooldownKey(ability), SimClock.CurrentTicks + SimClock.ConvertToTicks(ability.CooldownHours, TimeUnit.Hours));
            }
            return spent;
        }
    }

    internal static class FairyAuras
    {
        internal const string TimerPrefix = "aura.";
        private static readonly System.Reflection.FieldInfo BroadcasterField = typeof(BuffFairyAuraProjecting.BuffAuraInstanceBase).GetField("mAuraBroadcaster", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        internal static BuffNames ProjectingBuff(FairyAbility ability)
        {
            switch (ability.Id)
            {
                case "aura_soothing": return BuffNames.FairyAuraProjectingSoothe;
                case "aura_creativity": return BuffNames.FairyAuraProjectingCreative;
                case "aura_body_mind": return BuffNames.FairyAuraProjectingMind;
                default: return BuffNames.Undefined;
            }
        }

        private static BuffInstance Instance(Sim actor, FairyAbility ability)
        {
            return actor == null || actor.BuffManager == null || ability == null || !ability.Upkeep.Active ? null
                : actor.BuffManager.GetElement(ProjectingBuff(ability));
        }

        internal static bool Running(Sim actor, FairyAbility ability)
        {
            BuffFairyAuraProjecting.BuffAuraInstanceBase instance = Instance(actor, ability) as BuffFairyAuraProjecting.BuffAuraInstanceBase;
            if (instance == null || BroadcasterField == null) return false;
            ReactionBroadcaster broadcaster = BroadcasterField.GetValue(instance) as ReactionBroadcaster;
            return broadcaster != null && broadcaster.BroadcastingObject == actor;
        }

        internal static bool IsProjecting(Sim actor)
        {
            if (actor == null || actor.BuffManager == null) return false;
            return actor.BuffManager.HasElement(BuffNames.FairyAuraProjectingSoothe)
                || actor.BuffManager.HasElement(BuffNames.FairyAuraProjectingCreative)
                || actor.BuffManager.HasElement(BuffNames.FairyAuraProjectingMind);
        }

        internal static List<FairyAbility> Active(Sim actor)
        {
            List<FairyAbility> active = new List<FairyAbility>();
            foreach (FairyAbility ability in FairyAbilityCatalog.All)
                if (ability.Upkeep.Active && Instance(actor, ability) != null) active.Add(ability);

            active.Sort(delegate(FairyAbility x, FairyAbility y)
            {
                int order = Instance(actor, x).mStartTime.CompareTo(Instance(actor, y).mStartTime);
                return order != 0 ? order : String.CompareOrdinal(x.Id, y.Id);
            });
            return active;
        }

        internal static bool MayStart(Sim actor, FairyAbility ability, CastingRules rules, out string reason)
        {
            reason = null;
            if (actor == null || actor.BuffManager == null || BroadcasterField == null) return false;
            if (Instance(actor, ability) != null) return false;
            int count = Active(actor).Count;
            // Preserve the vanilla single-aura switch. At the multi-aura limit,
            // require an explicit stop instead of arbitrarily evicting a running aura.
            if (rules.Fairy.AuraLimit == 1 && count <= 1) return true;
            if (count < rules.Fairy.AuraLimit) return true;
            reason = JournalText.Get("Arcana.Fairy.Aura.AtLimit");
            return false;
        }

        internal static bool Started(Sim actor, FairyAbility ability, CastingRules rules)
        {
            SpellKnowledgeSkill state = FairyPower.Read(actor.SimDescription, true);
            if (state == null || !Running(actor, ability) || Active(actor).Count > rules.Fairy.AuraLimit) return false;
            Stopped(actor);
            state.SetTimer(TimerPrefix + ability.Id, SimClock.CurrentTicks + SimClock.ConvertToTicks(ability.Upkeep.Minutes, TimeUnit.Minutes));
            return true;
        }

        internal static void Stopped(Sim actor)
        {
            SpellKnowledgeSkill state = actor == null ? null : FairyPower.Read(actor.SimDescription, false);
            if (state == null || actor.BuffManager == null) return;
            foreach (FairyAbility ability in FairyAbilityCatalog.All)
                if (ability.Upkeep.Active && Instance(actor, ability) == null) state.SetTimer(TimerPrefix + ability.Id, 0);
        }

        internal static bool Stop(Sim actor, FairyAbility ability)
        {
            if (actor == null || actor.BuffManager == null || ability == null || !ability.Upkeep.Active) return false;
            BuffNames buff = ProjectingBuff(ability);
            if (actor.BuffManager.HasElement(buff)) actor.BuffManager.RemoveElement(buff);
            bool ended = !actor.BuffManager.HasElement(buff);
            if (ended) Stopped(actor);
            return ended;
        }

        internal static void Upkeep(Sim actor, CastingRules rules)
        {
            SpellKnowledgeSkill state = FairyPower.Read(actor.SimDescription, false);
            if (state == null || actor.BuffManager == null) return;
            Stopped(actor);
            long now = SimClock.CurrentTicks;
            PerkRecord perks = FairyProgressStore.Ledger.ReadCommitted(actor.SimDescription);
            List<FairyAbility> active = Active(actor);
            int retained = 0;
            bool suppressed = MagicSuppression.Blocks(actor, null);
            foreach (FairyAbility ability in active)
            {
                string key = TimerPrefix + ability.Id;
                if (suppressed || !Running(actor, ability) || !FairyAbilityCatalog.Unlocked(ability, rules.Rank, perks) || retained >= rules.Fairy.AuraLimit)
                {
                    if (!Stop(actor, ability)) retained++;
                    continue;
                }
                retained++;
                // An aura restored outside the wrapper gets a fresh upkeep deadline without another
                // activation charge.
                long due = state.Timer(key);
                long interval = SimClock.ConvertToTicks(ability.Upkeep.Minutes, TimeUnit.Minutes);
                if (due == 0 || due > now + interval)
                {
                    state.SetTimer(key, now + interval);
                    continue;
                }
                if (due > now) continue;
                CostQuote quote = FairyCosts.Quote(rules, ability, false);
                if (MagicCasters.AvailablePower(actor, rules) + 0.005f < quote.Recurring.Amount)
                {
                    if (Stop(actor, ability)) retained--;
                    continue;
                }
                MagicCasters.SpendInnate(actor, rules, quote.Recurring.Amount);
                state.SetTimer(key, Math.Max(now, due) + SimClock.ConvertToTicks(ability.Upkeep.Minutes, TimeUnit.Minutes));
            }
        }
    }

    internal static class FairyPower
    {
        internal const float RegenerationPerHour = 10f;
        internal const float StarvationFloor = -100f;
        private const string StarvationAttemptKey = "death.starvation.attempted";
        internal const string AbsorbBonusKey = "absorb.bonus";
        internal const string AbsorbEndsKey = "absorb.ends";
        internal const string WorldUndoneKey = "worldundone.ends";
        internal const string LifespanKey = "worldundone.days";

        internal static bool IsFairy(Sim sim)
        {
            CasterKind kind;
            return MagicCasters.TryKind(sim, out kind) && kind == CasterKind.Fairy;
        }

        internal static SpellKnowledgeSkill Read(SimDescription sim, bool create)
        {
            return SpellKnowledge.Read(sim, create);
        }

        // Older saves held a fraction of the fixed 100-point pool; migrating from that basis never grants free power.
        internal static float Get(Sim sim, CastingRules rules)
        {
            if (sim == null || sim.SimDescription == null) return 0f;
            SpellKnowledgeSkill state = Read(sim.SimDescription, true);
            if (state == null) return NativeFraction(sim) * Math.Min(rules.Capacity, FairyProfile.LegacyCapacity);
            if (float.IsNaN(state.FairyPower)) state.FairyPower = Math.Min(rules.Capacity, NativeFraction(sim) * FairyProfile.LegacyCapacity);
            if (state.FairyPower > rules.Capacity) state.FairyPower = rules.Capacity;
            return state.FairyPower;
        }

        internal static float RecoveryLimit(float capacity, bool exhausted)
        {
            return InnatePowerMath.RecoveryLimit(capacity, exhausted);
        }

        // Gains never lower power already held above the exhaustion ceiling; losses stop at zero unless starvation may continue.
        internal static float Change(Sim sim, CastingRules rules, float amount, bool signedDrain)
        {
            if (sim == null || amount == 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return 0f;
            SpellKnowledgeSkill state = Read(sim.SimDescription, true);
            if (state == null) return 0f;
            float before = Get(sim, rules);
            float after;
            if (amount > 0f) after = InnatePowerMath.Gain(before, amount, rules.Capacity, rules.Fairy.Exhausted);
            else
            {
                float floor = signedDrain && CanDrainBelowZero(sim, rules) ? StarvationFloor : Math.Min(before, 0f);
                after = InnatePowerMath.Loss(before, amount, floor);
            }
            if (after == before) return 0f;
            state.FairyPower = after;
            JournalBootstrap.RefreshMeter();
            return after - before;
        }

        internal static float Spend(Sim sim, CastingRules rules, float cost)
        {
            float available = Math.Max(0f, Get(sim, rules));
            float spent = Math.Min(Math.Max(0f, cost), available);
            if (spent > 0f) spent = -Change(sim, rules, -spent, false);
            PinNative(sim);
            return spent;
        }

        internal static bool CanDrainBelowZero(Sim sim, CastingRules rules)
        {
            return rules.Fairy.Feeling && sim != null && sim.SimDescription != null && (sim.IsSelectable || sim.SimDescription.Household == Household.ActiveHousehold);
        }

        private static void CheckStarvation(Sim sim, CastingRules rules, SpellKnowledgeSkill state, float power)
        {
            // A native rescue must not immediately trigger another death in the same depletion episode.
            if (power > -50f || !rules.Fairy.Feeling) state.SetValue(StarvationAttemptKey, 0f);
            if (power > StarvationFloor || !CanDrainBelowZero(sim, rules) ||
                state.Value(StarvationAttemptKey) != 0f || !DeathManagement.CanRequest(sim)) return;
            state.SetValue(StarvationAttemptKey, 1f);
            // Once requested, do not retry an ambiguous native failure in the same episode.
            DeathManagement.TryRequest(sim, SimDescription.DeathType.Starve);
        }

        internal static void PinNative(Sim sim)
        {
            if (sim == null || sim.Motives == null || sim.Motives.GetMotive(CommodityKind.AuraPower) == null) return;
            float missing = sim.Motives.GetMax(CommodityKind.AuraPower) - sim.Motives.GetValue(CommodityKind.AuraPower);
            if (missing > 0f) sim.Motives.ChangeValue(CommodityKind.AuraPower, missing);
        }

        private static float NativeFraction(Sim sim)
        {
            if (sim.Motives == null || sim.Motives.GetMotive(CommodityKind.AuraPower) == null) return 1f;
            float minimum = sim.Motives.GetMin(CommodityKind.AuraPower);
            float span = sim.Motives.GetMax(CommodityKind.AuraPower) - minimum;
            return span <= 0f ? 1f : Math.Max(0f, Math.Min(1f, (sim.Motives.GetValue(CommodityKind.AuraPower) - minimum) / span));
        }

        internal static float EffectiveMood(Sim sim)
        {
            if (sim == null || sim.MoodManager == null) return 0f;
            float mood = sim.MoodManager.MoodValue;
            if (sim.BuffManager != null)
                foreach (BuffNames depletion in FairyMoodlets.Depletion)
                {
                    BuffInstance instance = sim.BuffManager.GetElement(depletion);
                    if (instance != null) mood -= instance.EffectValue;
                }
            return mood;
        }

        internal static CastingRules Apply(Sim sim, CastingRules rules)
        {
            if (sim == null || sim.SimDescription == null) return rules;
            return Apply(sim, rules, FairyProgressStore.Ledger.ReadCommitted(sim.SimDescription));
        }

        internal static CastingRules Apply(Sim sim, CastingRules rules, PerkRecord perks)
        {
            if (sim == null || sim.SimDescription == null) return rules;
            return Apply(sim.SimDescription, sim, rules, perks);
        }

        internal static CastingRules Apply(SimDescription description, Sim sim, CastingRules rules, PerkRecord perks)
        {
            rules.AllPerks = perks != null && perks.Unrestricted;
            FairyRules fairy = FairyPerkLayer.Read(perks);
            SpellKnowledgeSkill state = Read(description, false);
            long now = SimClock.CurrentTicks;
            fairy.Exhausted = state != null && state.FairyExhaustEnds > now;
            fairy.WorldUndone = fairy.DreadWolf && state != null && state.Timer(WorldUndoneKey) > now;
            if (sim != null && fairy.Feeling) fairy.Emotion = FairyRules.EmotionFor(EffectiveMood(sim));
            rules.Fairy = fairy;
            if (fairy.Deceiver) rules.ExtraTiers += 1;
            return rules;
        }

        internal static FairyRegeneration ReadRegeneration(Sim sim, CastingRules rules)
        {
            SpellKnowledgeSkill state = Read(sim.SimDescription, false);
            long now = SimClock.CurrentTicks;
            FairyRegeneration sample = new FairyRegeneration();
            sample.House = FairyContext.InFairyHouse(sim);
            sample.Outdoors = sim.IsOutside;
            sample.Grove = EnchantedGrove.IsResting(sim);
            sample.Absorb = state != null && state.Timer(AbsorbEndsKey) > now ? state.Value(AbsorbBonusKey) : 0f;
            sample.Bonds = state == null ? 0 : state.FairyBonds.Count;
            float bonus = rules.Fairy.RegenerationBonus(sample.House, sample.Outdoors, sample.Grove, sample.Absorb, sample.Bonds, rules.Rank)
                + rules.EnchantRegeneration + rules.FortuneRegeneration;
            float rate = rules.Fairy.SignedRate(bonus);
            // Occultist's Bane stops recovery outright; emotional starvation is not magic and continues.
            if (rules.Suppressed) rate = Math.Min(0f, rules.Fairy.SignedRate(bonus - rules.EnchantRegeneration));
            sample.Fizzle = rate > 0f && sim.BuffManager != null && sim.BuffManager.HasElement(MagicRecovery.FizzleBuff);
            if (sample.Fizzle) rate *= 0.80f;
            // Projecting an aura suppresses passive positive recovery only.
            // Emotional starvation and explicit power grants retain their existing rules.
            sample.AuraBlocked = rate > 0f && FairyAuras.IsProjecting(sim);
            if (sample.AuraBlocked) rate = 0f;
            sample.Hourly = rate * RegenerationPerHour;

            sample.RecoveryBlocked = rate > 0f && rules.Fairy.Exhausted && state != null
                && !float.IsNaN(state.FairyPower) && state.FairyPower >= RecoveryLimit(rules.Capacity, true);
            return sample;
        }

        internal static float HourlyRate(Sim sim, CastingRules rules)
        { return ReadRegeneration(sim, rules).Hourly; }

        internal static void RegenerateAll(float minutes, Sim[] sims, Dictionary<Sim, bool> refreshedNeeds)
        {
            long now = SimClock.CurrentTicks;
            foreach (Sim sim in sims)
            {
                if (!IsFairy(sim) || sim.HasBeenDestroyed || sim.SimDescription == null || sim.SimDescription.IsDead) continue;
                try
                {
                    PinNative(sim);
                    CastingRules rules = MagicCasters.ReadRules(sim);
                    SpellKnowledgeSkill state = Read(sim.SimDescription, true);
                    if (state == null) continue;
                    state.PruneTimers(now);
                    if (sim.IsSelectable || state.Timer(EnchantedGrove.EndsKey) <= now) EnchantedGrove.Resume(sim);
                    if (state.Timer(AbsorbEndsKey) == 0) state.SetValue(AbsorbBonusKey, 0f);
                    FairyNeeds.Refresh(sim, rules.Fairy);
                    refreshedNeeds[sim] = true;
                    float power = Get(sim, rules);
                    float change = HourlyRate(sim, rules) * minutes / 60f;
                    if (change > 0f && power < RecoveryLimit(rules.Capacity, rules.Fairy.Exhausted)) Change(sim, rules, change, false);
                    else if (change < 0f) Change(sim, rules, change, true);
                    FairyAuras.Upkeep(sim, rules);
                    FairyMischief.SlowAging(sim, rules, minutes);
                    LastingFeelings.MaintainBonds(sim);
                    float remaining = Get(sim, rules);
                    FairyMoodlets.UpdateDepletion(sim, rules, remaining);
                    CheckStarvation(sim, rules, state, remaining);
                }
                catch (ResetException) { throw; }
                catch (Exception error) { JournalBootstrap.Report(error); }
            }
        }
    }

    internal struct FairyRegeneration
    {
        internal bool House, Outdoors, Grove, Fizzle, RecoveryBlocked, AuraBlocked;
        internal float Absorb, Hourly;
        internal int Bonds;
    }

    internal static class FairyContext
    {
        // The native FairyHousePosture implements this interface only after entry.
        // Routing towards a house is not resting inside it.
        internal static bool InFairyHouse(Sim sim)
        {
            return sim != null && !(sim.CurrentInteraction is EnchantedGrove)
                && sim.Posture is Sims3.Gameplay.Interfaces.IFairyHousePosture;
        }
    }

    internal struct FairyRules
    {
        internal const float EssencePerLevel = 0.10f;
        internal const float CourtCapacity = 0.25f;
        internal const float DreadWolfCapacity = 0.25f;
        internal const float WorldUndoneCapacity = 0.50f;
        internal const float WorldUndoneRegeneration = 1.00f;
        internal const float TricksterDiscount = 0.25f;
        internal const float RelicDiscount = 0.35f;
        internal const float DeceiverCurseDiscount = 0.25f;
        internal const float DeceiverCurseAccuracy = 15f;
        internal const float DewDropRegeneration = 0.25f;
        internal const float SweetDreamsPerLevel = 0.10f;
        internal const float FeelingHouseRegeneration = 0.20f;
        internal const float BondRegeneration = 0.10f;
        internal const int MostBonds = 3;
        internal const float StarvationDrainCut = 0.25f;
        internal const float LastLaughRefund = 0.05f;
        internal const float RefundHourlyCap = 25f;
        internal const float GroveRegeneration = 0.10f;

        internal int Essence;
        internal int SweetDreams;
        internal int FairTrade;
        internal bool Resonance;
        internal bool Feeling;
        internal bool Catching;
        internal bool Court;
        internal bool DustBunnies;
        internal bool Relics;
        internal bool DewDrop;
        internal bool Changeling;
        internal bool Trickster;
        internal bool FortunesFool;
        internal bool LastLaugh;
        internal bool Deceiver;
        internal bool DreadWolf;
        internal int Emotion;
        internal bool WorldUndone;
        internal bool Exhausted;

        internal static float FairTradeDiscount(int level)
        {
            return level <= 0 ? 0f : level == 1 ? 0.10f : level == 2 ? 0.15f : 0.20f;
        }

        internal static float EmotionCapacity(int emotion)
        {
            switch (emotion)
            {
                case 2: return 1.25f;
                case 1: return 1.10f;
                case -1: return 0.90f;
                case -2: return 0.75f;
                default: return 1f;
            }
        }

        internal static float EmotionRate(int emotion)
        {
            switch (emotion)
            {
                case 2: return 1.20f;
                case 1: return 1.10f;
                case -1: return -0.25f;
                case -2: return -0.50f;
                default: return 1f;
            }
        }

        internal static int EmotionFor(float mood)
        {
            if (mood >= 75f) return 2;
            if (mood >= 25f) return 1;
            if (mood <= -75f) return -2;
            if (mood <= -25f) return -1;
            return 0;
        }

        internal float CapacityFactor
        {
            get
            {
                float factor = 1f + EssencePerLevel * Math.Max(0, Math.Min(3, Essence));
                if (Court) factor *= 1f + CourtCapacity;
                if (DreadWolf) factor *= 1f + DreadWolfCapacity;
                if (WorldUndone) factor *= 1f + WorldUndoneCapacity;
                if (Feeling) factor *= EmotionCapacity(Emotion);
                return factor;
            }
        }

        internal int AuraLimit { get { return Court ? 3 : Catching ? 2 : 1; } }
        internal float AbilityMultiplier(CostTags tags)
        {
            float factor = 1f;
            if ((tags & CostTags.Enchantment) != 0)
            {
                if (Relics && (tags & CostTags.Relic) != 0) factor *= 1f - RelicDiscount;
                return factor;
            }
            factor *= 1f - FairTradeDiscount(FairTrade);
            bool mischief = (tags & (CostTags.Trick | CostTags.Trap)) != 0;
            if (mischief && Trickster) factor *= 1f - TricksterDiscount;
            if (mischief && DreadWolf) factor = 0f;
            return factor;
        }

        internal bool DustEligible(CostTags tags)
        {
            if ((tags & CostTags.Enchantment) != 0) return DustBunnies;
            if (DewDrop || FortunesFool) return true;
            return Resonance && (tags & CostTags.Emotion) != 0;
        }

        internal float RegenerationBonus(bool inFairyHouse, bool outdoors, bool inGrove, float absorbBonus, int bonds, Rank rank)
        {
            float bonus = CasterProfile.Fairy.RankRegeneration(rank) - 1f;
            if (inFairyHouse)
            {
                bonus += SweetDreamsPerLevel * Math.Max(0, Math.Min(3, SweetDreams));
                if (SweetDreams >= 3 && Feeling) bonus += FeelingHouseRegeneration;
            }
            if (outdoors && DewDrop) bonus += DewDropRegeneration;
            if (inGrove) bonus += GroveRegeneration;
            bonus += Math.Max(0f, absorbBonus);
            bonus += BondRegeneration * Math.Max(0, Math.Min(MostBonds, bonds));
            if (WorldUndone) bonus += WorldUndoneRegeneration;
            return bonus;
        }

        internal float SignedRate(float bonus)
        {
            float share = Feeling ? EmotionRate(Emotion) : 1f;
            if (share >= 0f)
            {
                float rate = share * (1f + Math.Max(0f, bonus));
                return Exhausted ? rate * (1f - CastingRules.ExhaustionRegeneration) : rate;
            }
            float drain = share / (1f + Math.Max(0f, bonus));
            return Essence >= 3 ? drain * (1f - StarvationDrainCut) : drain;
        }
    }

    internal static class FairyPowerGate
    {
        internal static bool Test(Sim actor, Sim target, string id, bool autonomous, ref GreyedOutTooltipCallback tooltip)
        {
            if (autonomous || !MagicLifecycle.CastingInstalled || actor == null || target == null || target.SimDescription == null) return false;
            FairyAbility ability = FairyAbilityCatalog.Find(id);
            string reason;
            if (FairyAbilityRules.Allows(actor, ability, target, out reason)) return true;
            if (reason != null) tooltip = InteractionInstance.CreateTooltipCallback(reason);
            return false;
        }

        internal static bool Ready(Sim actor, Sim target, string id, out CostQuote quote)
        {
            return Ready(actor, target, FairyAbilityCatalog.Find(id), out quote);
        }

        internal static bool Ready(Sim actor, Sim target, FairyAbility ability, out CostQuote quote)
        {
            CastingRules rules = MagicCasters.ReadRules(actor);
            quote = FairyCosts.Execution(actor, rules, ability);
            string reason;
            return FairyAbilityRules.Allows(actor, ability, target, out reason);
        }

        internal static void Commit(Sim actor, string id, CostQuote quote)
        {
            Commit(actor, FairyAbilityCatalog.Find(id), quote);
        }

        internal static void Commit(Sim actor, FairyAbility ability, CostQuote quote)
        {
            FairyAbilityRules.Charge(actor, ability, quote);
        }

        internal static string Name(string id) { return JournalText.Get("Arcana.Fairy.Ability." + id + ".Name"); }

        internal static bool Human(Sim sim)
        {
            return sim != null && !sim.HasBeenDestroyed && sim.SimDescription != null && sim.SimDescription.IsHuman && sim.BuffManager != null;
        }

        internal static int EmotionOf(Sim sim) { return FairyRules.EmotionFor(FairyPower.EffectiveMood(sim)); }
    }

    internal sealed class FairyProfile : CasterProfile
    {
        internal const float InnateAccuracyBonus = 25f;
        internal const float LegacyCapacity = 100f;
        internal const float AccuracyPerRank = 3f;
        private static readonly float[] Capacities = { 50f, 60f, 70f, 80f, 100f };

        internal override float InnateAccuracy { get { return InnateAccuracyBonus; } }
        internal override float Capacity(Rank rank) { return Capacities[Math.Max(0, Math.Min(Capacities.Length - 1, (int)rank))]; }
        internal override float RankAccuracy(Rank rank) { return AccuracyPerRank * Math.Max(0, (int)rank); }
        internal override float RankRegeneration(Rank rank) { return rank >= Rank.HighWitch ? 1.20f : rank >= Rank.Master ? 1.10f : 1f; }
    }

    internal sealed class FairyJournal : SPJournalOccult
    {
        private const string EnchantmentsKey = "Arcana.Journal.Overview.Attributes.ActiveEnchantments";

        internal FairyJournal() : base(Sims3.UI.Hud.OccultTypes.Fairy)
        {
            Attributes = new[]
            {
                new JournalAttribute(CasterAttributes.RegenerationKey, ReadRegeneration, true),
                new JournalAttribute(CasterAttributes.AccuracyKey, CasterAttributes.ReadAccuracy, true),
                new JournalAttribute(CasterAttributes.SpellCostKey, CasterAttributes.ReadSpellCost, false),
                new JournalAttribute(EnchantmentsKey, ReadEnchantments, false)
            };
        }

        internal override PerkProgressSource Progress { get { return PerkProgressSource.Fairy; } }
        internal override bool Uses(SpellCategory category) { return true; }
        protected override string UnrankedKey { get { return "Budding"; } }

        internal override bool TryReadRank(SimIdentity identity, PowerSelection selection, out Rank rank)
        {
            return FairyRankReader.TryRead(identity.Description, out rank);
        }

        internal override void AddEntries(SimIdentity identity, List<GrimoireEntry> entries)
        {
            SpellKnowledge.AddEntries(identity, entries);
            FairyAbilityCatalog.AddEntries(identity.Actor, entries);
            EnchantmentCatalog.AddEntries(identity, entries);
        }

        internal override void ReadPower(StatusSource source, StatusField field)
        {
            Sim sim = source.LiveSim;
            if (sim == null || !MagicLifecycle.CastingInstalled)
            {
                StatusReaders.ReadMotive(source, Type, CommodityKind.AuraPower, field);
                return;
            }
            CastingRules rules = MagicCasters.ReadRules(sim);
            List<TooltipModifier> bonuses = new List<TooltipModifier>();
            AddCapacity(bonuses, rules);
            StatusReaders.ReadCaster(sim, Type, rules, FairyPower.Get(sim, rules), bonuses, field);
        }

        private static void AddCapacity(List<TooltipModifier> lines, CastingRules rules)
        {
            FairyRules fairy = rules.Fairy;
            float total = rules.RankCapacity;
            total = FairyStep(lines, "Arcana.Fairy.Perk.FaerieEssence.Name", total, FairyRules.EssencePerLevel * Math.Min(3, fairy.Essence));
            total = FairyStep(lines, "Arcana.Fairy.Perk.HeartOfTheCourt.Name", total, fairy.Court ? FairyRules.CourtCapacity : 0f);
            total = FairyStep(lines, "Arcana.Fairy.Perk.TheDreadWolf.Name", total, fairy.DreadWolf ? FairyRules.DreadWolfCapacity : 0f);
            total = FairyStep(lines, "Arcana.Fairy.Moodlet.WorldUndone.Name", total, fairy.WorldUndone ? FairyRules.WorldUndoneCapacity : 0f);
            FairyStep(lines, "Arcana.Fairy.Perk.FairyGraces.Name", total, fairy.Feeling ? FairyRules.EmotionCapacity(fairy.Emotion) - 1f : 0f);
        }

        private static float FairyStep(List<TooltipModifier> lines, string key, float total, float fraction)
        {
            float added = total * fraction;
            int rounded = (int)Math.Round(added);
            if (rounded != 0)
                lines.Add(new TooltipModifier(JournalText.Format("Arcana.Common.ModifierLine", JournalText.Get(key), (rounded > 0 ? "+" : "") + rounded), rounded > 0));
            return total + added;
        }

        private static OverviewRow ReadEnchantments(OverviewContext context)
        {
            int capacity = FairyEnchantments.Capacity(FairyProgressStore.Ledger.ReadCommitted(context.Identity.Description));
            string limit = capacity < 0 ? JournalText.Get("Arcana.Journal.Overview.Enchantments.Unlimited") : capacity.ToString();
            string title = JournalText.Get(EnchantmentsKey);
            return new OverviewRow(context.KnowledgeIcon((int)SpellCategory.Enchantment), title, "",
                JournalText.Format("Arcana.Journal.Overview.Enchantments.Value", FairyEnchantments.ActiveCount(context.Identity.SimDescriptionId), limit),
                new OverviewTip(title, JournalText.Get("Arcana.Journal.Overview.Enchantments.Tagline"), JournalText.Get("Arcana.Journal.Overview.Enchantments.Body")));
        }

        private static OverviewRow ReadRegeneration(OverviewContext context)
        {
            Sim sim = context.Identity.Actor;
            if (!MagicLifecycle.CastingInstalled || !FairyPower.IsFairy(sim)) return null;
            CastingRules rules = MagicCasters.ReadRules(sim);
            FairyRules fairy = rules.Fairy;
            FairyRegeneration sample = FairyPower.ReadRegeneration(sim, rules);
            bool house = sample.House;
            List<TooltipModifier> lines = new List<TooltipModifier>();
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Journal.Overview.Accuracy.Rank"), (rules.Profile.RankRegeneration(rules.Rank) - 1f) * 100f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Fairy.Perk.SweetDreams.Name"), house
                ? (FairyRules.SweetDreamsPerLevel * Math.Max(0, Math.Min(3, fairy.SweetDreams)) + (fairy.SweetDreams >= 3 && fairy.Feeling ? FairyRules.FeelingHouseRegeneration : 0f)) * 100f : 0f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Fairy.Perk.ChildOfTheEarth.Name"), fairy.DewDrop && sample.Outdoors ? FairyRules.DewDropRegeneration * 100f : 0f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Fairy.EnchantedGrove.Name"), sample.Grove ? FairyRules.GroveRegeneration * 100f : 0f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Fairy.Ability.absorb_emotion.Name"),
                Math.Max(0f, sample.Absorb) * 100f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Fairy.Ability.lasting_feelings.Name"),
                FairyRules.BondRegeneration * Math.Max(0, Math.Min(FairyRules.MostBonds, sample.Bonds)) * 100f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Fairy.Moodlet.WorldUndone.Name"), fairy.WorldUndone ? FairyRules.WorldUndoneRegeneration * 100f : 0f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Fairy.Perk.FairyGraces.Name"), fairy.Feeling ? (FairyRules.EmotionRate(fairy.Emotion) - 1f) * 100f : 0f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Journal.Overview.Regeneration.Enchantments"), rules.EnchantRegeneration * 100f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Mystic.Fortune.Magician.Name"), rules.FortuneRegeneration * 100f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Fairy.Moodlet.Exhaustion.Name"), sample.RecoveryBlocked ? -100f : fairy.Exhausted && sample.Hourly > 0f ? -CastingRules.ExhaustionRegeneration * 100f : 0f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Witch.Fizzle.Name"), sample.Fizzle ? -20f : 0f);
            if (sample.Hourly < 0f && fairy.Essence >= 3)
                CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Journal.Overview.Regeneration.DrainReduction"), FairyRules.StarvationDrainCut * 100f);
            if (sample.AuraBlocked)
                CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Journal.Overview.Regeneration.AuraActive"), -100f);
            string note = JournalText.Get(sample.Hourly < 0f
                ? "Arcana.Journal.Overview.Regeneration.SignedDrain" : "Arcana.Journal.Overview.Regeneration.CombinedFactors");
            return CasterAttributes.RegenerationRow(context, sample.RecoveryBlocked ? -100f : (sample.Hourly / FairyPower.RegenerationPerHour - 1f) * 100f, lines, note);
        }
    }
}
