namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::Sims3.Gameplay;
    using global::Sims3.Gameplay.ActorSystems;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.Careers;
    using global::Sims3.Gameplay.CAS;
    using global::Sims3.Gameplay.Core;
    using global::Sims3.Gameplay.EventSystem;
    using global::Sims3.Gameplay.Interactions;
    using global::Sims3.Gameplay.Objects.Spawners;
    using global::Sims3.Gameplay.Skills;
    using global::Sims3.Gameplay.Socializing;
    using global::Sims3.Gameplay.Utilities;
    using global::Sims3.SimIFace;
    using global::Sims3.UI;

    #region Cards

    // The names are saved with a Sim's fortune.
    internal enum FortuneCard
    {
        Lovers, Hierophant, WheelOfFortune, Tower, Magician, Death, Sun, Moon,
        Fool, HighPriestess, Empress, Emperor, Chariot, Strength, Hermit, Justice, HangedMan, Temperance, Devil, Star, Judgement, World
    }

    internal static class MysticFortunes
    {
        internal const int Predictions = 3;
        private const string TextPrefix = "Arcana.Mystic.Fortune.";
        private const string ReadyTimer = "fortune.ready";
        private const string ScholarTimer = "fortune.Scholar";
        private static readonly FortuneCard[] Deck = (FortuneCard[])Enum.GetValues(typeof(FortuneCard));

        private sealed class Active
        {
            internal SimDescription Owner;
            internal FortuneCard Card;
            internal SkillManager Learning;
            internal float LearningBonus;
            internal EventListener Listener;
        }

        private static readonly Dictionary<ulong, Active> active = new Dictionary<ulong, Active>();

        internal static string Name(FortuneCard card) { return JournalText.Get(TextPrefix + card + ".Name"); }

        internal static string Prediction(FortuneCard card)
        {
            return JournalText.Get(TextPrefix + card + "." + RandomUtil.GetInt(1, Predictions));
        }

        private static string Timer(FortuneCard card) { return "fortune." + card; }

        internal static List<string> TravelTimers
        {
            get
            {
                List<string> keys = new List<string>();
                keys.Add(ReadyTimer);
                keys.Add(ScholarTimer);
                foreach (SkillNames skill in Taught) keys.Add(LessonTimer(skill));
                foreach (FortuneCard card in Deck) keys.Add(Timer(card));
                return keys;
            }
        }

        // The game only feels luck and fertility through its own moodlets, so these cards bring one of those along.
        private static readonly BuffNames[] Lucky = { BuffNames.FeelingLucky }, Unlucky = { BuffNames.FeelingUnlucky }, Fertile = { BuffNames.ATwinkleInTheEye };

        private static BuffNames[] Companions(FortuneCard card)
        {
            return card == FortuneCard.WheelOfFortune ? Lucky : card == FortuneCard.Tower ? Unlucky : card == FortuneCard.Empress ? Fertile : null;
        }

        private static BuffNames Id(FortuneCard card) { return (BuffNames)ResourceUtils.HashString64("ArcanaMystic:Fortune" + card); }

        internal static bool IsIll(FortuneCard card) { return Mood(card) < 0; }

        private static int Mood(FortuneCard card)
        {
            switch (card)
            {
                case FortuneCard.WheelOfFortune: return MysticTuning.kWheelMood;
                case FortuneCard.Tower: return MysticTuning.kTowerMood;
                case FortuneCard.Death: return MysticTuning.kDeathMood;
                case FortuneCard.Sun: return MysticTuning.kSunMood;
                case FortuneCard.Fool: return MysticTuning.kFoolMood;
                case FortuneCard.Empress: return MysticTuning.kEmpressMood;
                case FortuneCard.Emperor: return MysticTuning.kEmperorMood;
                case FortuneCard.Chariot: return MysticTuning.kChariotMood;
                case FortuneCard.Strength: return MysticTuning.kStrengthMood;
                case FortuneCard.HangedMan: return MysticTuning.kHangedManMood;
                case FortuneCard.Temperance: return MysticTuning.kTemperanceMood;
                case FortuneCard.Devil: return MysticTuning.kDevilMood;
                case FortuneCard.Star: return MysticTuning.kStarMood;
                case FortuneCard.World: return MysticTuning.kWorldMood;
                default: return 0;
            }
        }

        private static float Minutes(FortuneCard card)
        {
            return Math.Max(0.25f, card == FortuneCard.Death ? MysticTuning.kDeathHours : MysticTuning.kFortuneHours) * 60f;
        }

        private static string Icon(FortuneCard card) { return "Arcana.Moodlet." + "Fortune" + card; }

        // Runs before a save is read, so moodlets in it find their data.
        internal static void Prepare()
        {
            if (!GameUtils.IsInstalled(ProductVersion.EP7)) return;
            foreach (FortuneCard card in Deck)
            {
                if (BuffManager.BuffDictionary.ContainsKey((ulong)Id(card))) continue;
                string key = TextPrefix + card;
                Buff.BuffData data = OccultMoodlets.Data(Id(card), key + ".Name", key + ".Description", Mood(card), Minutes(card) / 60f, false);
                data.mProductVersion = ProductVersion.EP7;
                if (card == FortuneCard.Lovers) data.mIncreasedEffectivenessList.Add(SocialManager.SocialEffectiveness.Romance);
                if (card == FortuneCard.Devil) data.mIncreasedEffectivenessList.Add(SocialManager.SocialEffectiveness.AcceptingOfRomance);
                if (card == FortuneCard.Fool) data.mIncreasedEffectivenessList.Add(SocialManager.SocialEffectiveness.DoingWhatOthersTellYou);
                if (card == FortuneCard.Death) data.mAxisEffected = MoodAxis.Stressed;
                if (card == FortuneCard.Sun || Companions(card) != null) data.mAxisEffected = MoodAxis.None;
                ResourceKey image = ResourceKey.CreatePNGKey(Icon(card), 0u);
                if (World.ResourceExists(image)) { data.mThumbKey = image; data.mThumbString = Icon(card); }
                OccultMoodlets.Add(Id(card), new FortuneMoodlet(data, card), key + ".Name");
            }
        }

        internal static FortuneCard Draw(Sim sim)
        {
            List<FortuneCard> cards = new List<FortuneCard>(Deck);
            cards.RemoveAll(delegate(FortuneCard card) { return !Suits(sim, card); });
            return cards[RandomUtil.GetInt(0, cards.Count - 1)];
        }

        private static bool Suits(Sim sim, FortuneCard card)
        {
            SimDescription person = sim.SimDescription;
            switch (card)
            {
                case FortuneCard.Magician:
                case FortuneCard.Moon: return MagicCasters.IsCaster(sim);
                case FortuneCard.HighPriestess:
                    return MagicCasters.IsCaster(sim) || (AlchemyAccess.Allowed(sim) && sim.SkillManager != null && sim.SkillManager.GetSkillLevel(SkillNames.Spellcraft) > 0);
                case FortuneCard.Empress:
                    return (person.YoungAdultOrAdult || (person.IsMale && person.Elder)) && !person.IsMummy && !person.IsRobot && !GameUtils.IsUniversityWorld();
                case FortuneCard.Emperor: return sim.Occupation is Career;
                default: return true;
            }
        }

        internal static long Wait(Sim sim)
        {
            SpellKnowledgeSkill state = SpellKnowledge.Read(sim.SimDescription, false);
            return state == null ? 0 : Math.Max(0, state.Timer(ReadyTimer) - SimClock.CurrentTicks);
        }

        // Only the largest unit, rounded up so that the time given is always enough.
        internal static string WaitText(long ticks)
        {
            float minutes = SimClock.ConvertFromTicks(ticks, TimeUnit.Minutes);
            if (minutes >= 24f * 60f) return Count(minutes / (24f * 60f), "Arcana.Common.Time.Day", "Arcana.Common.Time.Days");
            if (minutes >= 60f) return Count(minutes / 60f, "Arcana.Common.Time.Hour", "Arcana.Common.Time.Hours");
            return Count(minutes, "Arcana.Common.Time.Minute", "Arcana.Common.Time.Minutes");
        }

        private static string Count(float amount, string one, string many)
        {
            int whole = (int)Math.Ceiling(amount);
            return whole == 1 ? JournalText.Get(one) : JournalText.Format(many, whole);
        }

        internal static bool Give(Sim sim, FortuneCard card)
        {
            SpellKnowledgeSkill state = SpellKnowledge.Read(sim.SimDescription, true);
            if (state == null || sim.BuffManager == null) return false;
            foreach (FortuneCard old in Deck)
            {
                if (Has(sim, old)) sim.BuffManager.RemoveElement(Id(old));
                state.SetTimer(Timer(old), 0);
            }
            Forget(sim.SimDescription.SimDescriptionId);
            if (!Apply(sim, card, Minutes(card))) return false;
            long now = SimClock.CurrentTicks;
            state.SetTimer(Timer(card), now + SimClock.ConvertToTicks(Minutes(card), TimeUnit.Minutes));
            state.SetTimer(ReadyTimer, now + SimClock.ConvertToTicks(Math.Max(0f, MysticTuning.kFortuneCooldownDays), TimeUnit.Days));
            Track(sim, card);
            if (card == FortuneCard.Temperance) Soothe(sim);
            return true;
        }

        private static bool Apply(Sim sim, FortuneCard card, float minutes)
        {
            return sim.BuffManager.AddElementIgnoreDelay(Id(card), Mood(card), minutes, Origin.FromPrivateReading) && Has(sim, card);
        }

        private static bool Has(Sim sim, FortuneCard card) { return sim.BuffManager != null && sim.BuffManager.HasElement(Id(card)); }

        private static BuffInstance Companion(BuffManager buffs, FortuneCard card)
        {
            foreach (BuffNames id in Companions(card))
            {
                BuffInstance moodlet = buffs.GetElement(id);
                if (moodlet != null && moodlet.BuffOrigin == Origin.FromPrivateReading) return moodlet;
            }
            return null;
        }

        private static void Accompany(Sim sim, FortuneCard card)
        {
            BuffManager buffs = sim.BuffManager;
            BuffInstance fortune = buffs.GetElement(Id(card));
            if (fortune == null || Companion(buffs, card) != null) return;
            if (card == FortuneCard.Empress)
            {
                if (!buffs.HasElement(BuffNames.ATwinkleInTheEye))
                    buffs.AddElementIgnoreDelay(BuffNames.ATwinkleInTheEye, 0, fortune.TimeoutCount, Origin.FromPrivateReading);
                return;
            }
            if (buffs.HasLuckyBuff() || buffs.HasUnluckyBuff()) return;
            BuffNames luck = Companions(card)[0];
            if (LuckMoodlet.Add(sim, luck, fortune.TimeoutCount, Origin.FromPrivateReading)) buffs.ChangeMoodValue(luck, 0);
        }

        private static bool SlowsNeeds(FortuneCard card) { return card == FortuneCard.Sun || card == FortuneCard.Hermit || card == FortuneCard.Chariot; }

        internal static float NeedMinutes(Sim sim)
        {
            Active fortune = Current(sim);
            BuffInstance moodlet = fortune != null && SlowsNeeds(fortune.Card) ? sim.BuffManager.GetElement(Id(fortune.Card)) : null;
            return moodlet == null ? 0f : moodlet.TimeoutCount;
        }

        internal static float NeedFactor(Sim sim, CommodityKind need)
        {
            if (need == CommodityKind.Fatigue) return Holds(sim, FortuneCard.Chariot) ? MysticTuning.kChariotRecovery : 1f;
            if (Holds(sim, FortuneCard.Sun)) return MysticTuning.kSunDecay;
            return need == CommodityKind.Social && Holds(sim, FortuneCard.Hermit) ? MysticTuning.kHermitSocialDecay : 1f;
        }

        private static void Dismiss(Sim sim, FortuneCard card)
        {
            BuffInstance moodlet = Companions(card) == null ? null : Companion(sim.BuffManager, card);
            if (moodlet != null) sim.BuffManager.RemoveElement(moodlet.Guid);
        }

        private static void Track(Sim sim, FortuneCard card)
        {
            ulong id = sim.SimDescription.SimDescriptionId;
            Forget(id);
            Active fortune = new Active { Owner = sim.SimDescription, Card = card };
            float learning = Learning(card);
            if (learning != 0f && sim.SkillManager != null)
            {
                fortune.Learning = sim.SkillManager;
                fortune.LearningBonus = learning;
                fortune.Learning.mOverallModifier += fortune.LearningBonus;
            }
            EventTypeId trigger = Trigger(card);
            if (trigger != EventTypeId.kEventNone) fortune.Listener = EventTracker.AddListener(trigger, Respond, sim);
            active[id] = fortune;
            Teach(sim.SimDescription, card);
            Incline(sim, card, true);
            if (Companions(card) != null) Accompany(sim, card);
            Refresh(sim, card);
        }

        private static void Refresh(Sim sim, FortuneCard card)
        {
            if (SlowsNeeds(card)) MotiveDecay.Sync(sim);
            else if (Relates(card)) WishState.Wake();
            else if (card == FortuneCard.Lovers) EnchantmentRuntime.QueueContextRefresh();
            else if (card == FortuneCard.Magician) JournalBootstrap.RefreshMeter();
        }

        internal static void Ended(Sim sim, FortuneCard card)
        {
            Active fortune;
            if (sim == null || sim.SimDescription == null || !active.TryGetValue(sim.SimDescription.SimDescriptionId, out fortune) || fortune.Card != card) return;
            Forget(sim.SimDescription.SimDescriptionId);
            SpellKnowledgeSkill state = SpellKnowledge.Read(sim.SimDescription, false);
            if (state != null) state.SetTimer(Timer(card), 0);
            Teach(sim.SimDescription, null);
            Incline(sim, card, false);
            Dismiss(sim, card);
            Refresh(sim, card);
        }

        private static void Forget(ulong id)
        {
            Active fortune;
            if (!active.TryGetValue(id, out fortune)) return;
            active.Remove(id);
            MagicLifecycle.RemoveListener(ref fortune.Listener);
            if (fortune.Learning != null) fortune.Learning.mOverallModifier -= fortune.LearningBonus;
        }

        // After loading or traveling. A moodlet that did not survive the trip comes back for the time it had left.
        internal static void Adopt(Sim sim)
        {
            if (sim == null || sim.HasBeenDestroyed || sim.SimDescription == null || sim.BuffManager == null) return;
            Forget(sim.SimDescription.SimDescriptionId);
            SpellKnowledgeSkill state = SpellKnowledge.Read(sim.SimDescription, false);
            if (state == null) return;
            long scholar = state.Timer(ScholarTimer);
            if (scholar != 0)
            {
                state.SetTimer(Timer(FortuneCard.Hierophant), scholar);
                state.SetTimer(ScholarTimer, 0);
            }
            foreach (FortuneCard card in Deck) Incline(sim, card, false);
            long now = SimClock.CurrentTicks;
            foreach (FortuneCard card in Deck)
            {
                long left = state.Timer(Timer(card)) - now;
                if (left <= 0) continue;
                if (!Has(sim, card) && !Apply(sim, card, SimClock.ConvertFromTicks(left, TimeUnit.Minutes))) return;
                Dismiss(sim, card);
                Track(sim, card);
                return;
            }
            Teach(sim.SimDescription, null);
        }

        internal static void Tick()
        {
            if (active.Count == 0) return;
            foreach (Active fortune in active.Values)
            {
                bool needs = SlowsNeeds(fortune.Card);
                Sim sim = !needs && Companions(fortune.Card) == null ? null : fortune.Owner.CreatedSim;
                if (sim == null || sim.HasBeenDestroyed || sim.BuffManager == null) continue;
                if (needs) MotiveDecay.Sync(sim);
                else Accompany(sim, fortune.Card);
            }
        }

        internal static void Clear()
        {
            foreach (ulong id in new List<ulong>(active.Keys)) Forget(id);
        }

        private static Active Current(Sim sim)
        {
            Active fortune = null;
            if (active.Count != 0 && sim.SimDescription != null) active.TryGetValue(sim.SimDescription.SimDescriptionId, out fortune);
            return fortune;
        }

        internal static bool Holds(Sim sim, FortuneCard card)
        {
            Active fortune = Current(sim);
            return fortune != null && fortune.Card == card;
        }

        private static float Learning(FortuneCard card)
        {
            return card == FortuneCard.Hierophant ? MysticTuning.kHierophantLearning : card == FortuneCard.World ? MysticTuning.kWorldBonus
                : card == FortuneCard.HangedMan ? MysticTuning.kHangedManProgress : 0f;
        }

        // The game saves a bonus for a single skill with the Sim, so what was lent is saved beside it, in thousandths.
        private static readonly SkillNames[] Taught = { SkillNames.Athletic, SkillNames.Spellcraft, SkillNames.Spellcasting, SkillNames.FairyMagic };

        private static string LessonTimer(SkillNames skill) { return "fortune.lesson." + (int)skill; }

        private static void Teach(SimDescription student, FortuneCard? card)
        {
            SpellKnowledgeSkill state = SpellKnowledge.Read(student, false);
            if (state == null || student.SkillManager == null) return;
            foreach (SkillNames skill in Taught)
            {
                float bonus = card == FortuneCard.Chariot && skill == SkillNames.Athletic ? MysticTuning.kChariotLearning
                    : card == FortuneCard.HighPriestess && skill != SkillNames.Athletic ? MysticTuning.kPriestessExperience : 0f;
                long wanted = (long)Math.Round(bonus * 1000f), lent = state.Timer(LessonTimer(skill));
                if (wanted == lent) continue;
                student.SkillManager.ChangeSkillGainModifier(skill, (wanted - lent) / 1000f);
                state.SetTimer(LessonTimer(skill), wanted);
            }
        }

        internal static float GenieLearning(SimDescription genie)
        {
            Active fortune;
            return genie != null && active.TryGetValue(genie.SimDescriptionId, out fortune) && fortune.Card == FortuneCard.HighPriestess ? MysticTuning.kPriestessExperience : 0f;
        }

        private static void Incline(Sim sim, FortuneCard card, bool begin)
        {
            if (card == FortuneCard.Fool) Incline(sim, CommodityKind.TraitDaredevil, TraitNames.Daredevil, begin);
            if (card != FortuneCard.Devil) return;
            Incline(sim, CommodityKind.TraitMeanSpirited, TraitNames.MeanSpirited, begin);
            Incline(sim, CommodityKind.TraitFlirty, TraitNames.Flirty, begin);
        }

        private static void Incline(Sim sim, CommodityKind want, TraitNames trait, bool begin)
        {
            if (sim.Motives == null || sim.HasTrait(trait)) return;
            if (begin) sim.Motives.CreateMotive(want);
            else sim.Motives.RemoveMotive(want);
        }

        private static EventTypeId Trigger(FortuneCard card)
        {
            switch (card)
            {
                case FortuneCard.Emperor:
                case FortuneCard.HangedMan:
                case FortuneCard.World: return EventTypeId.kCareerPerformanceChanged;
                case FortuneCard.Star: return EventTypeId.kPromisedDreamCompleted;
                case FortuneCard.Temperance: return EventTypeId.kGotBuff;
                case FortuneCard.Devil: return EventTypeId.kCaughtSimCheatingOnMe;
                default: return EventTypeId.kEventNone;
            }
        }

        private static ListenerAction Respond(Event args)
        {
            Sim sim = args.Actor as Sim;
            Active fortune = sim == null ? null : Current(sim);
            if (fortune == null) return ListenerAction.Keep;
            switch (fortune.Card)
            {
                case FortuneCard.Star:
                    DreamEvent dream = args as DreamEvent;
                    if (dream != null && dream.IsFullfilled && dream.ActiveDreamNode != null)
                        sim.SimDescription.IncrementLifetimeHappiness(dream.ActiveDreamNode.AchievementPoints * MysticTuning.kStarHappiness);
                    break;
                case FortuneCard.Temperance:
                    HasGuidEvent<BuffNames> added = args as HasGuidEvent<BuffNames>;
                    if (added != null) Soothe(sim, added.HasGuidObject as BuffInstance);
                    break;
                case FortuneCard.Devil:
                    Sim cheater = args.TargetObject as Sim;
                    Relationship couple = cheater == null ? null : Relationship.Get(sim, cheater, false);
                    if (couple != null) couple.LTR.UpdateLiking(-MysticTuning.kDevilJealousy);
                    break;
                default:
                    Work(sim, fortune.Card, args as IncrementalEvent);
                    break;
            }
            return ListenerAction.Keep;
        }

        [Persistable(false)] private static bool working;

        // The game reports each change before making it, so the card's share goes in first.
        private static void Work(Sim sim, FortuneCard card, IncrementalEvent change)
        {
            Career job = sim.Occupation as Career;
            if (sim.School != null && (job == null || !job.IsAtWork)) job = sim.School;
            if (working || change == null || change.Increment <= 0f || job == null) return;
            float share = change.Increment * (card == FortuneCard.Emperor ? MysticTuning.kEmperorPerformance
                : card == FortuneCard.World ? MysticTuning.kWorldBonus : MysticTuning.kHangedManProgress);
            if (share > 0f) share /= job.SetObjectPerformanceOrXpMultiplier;
            working = true;
            try { job.AddPerformance(share); }
            finally { working = false; }
        }

        // Something worse follows when these run out, so they keep their time.
        private static readonly BuffNames[] Countdowns =
        {
            BuffNames.Betrayed, BuffNames.OnFire, BuffNames.Torched, BuffNames.Drowning, BuffNames.Fatigued, BuffNames.GaspingForAir, BuffNames.HeatingUp,
            BuffNames.MummysCurse, BuffNames.VampireBite, BuffNames.MermaidDehydrated, BuffNames.DivingDeficiency, BuffNames.AdaptingToLand,
            BuffNames.TimeParadoxSickness, BuffNames.BlinkingInAndOutOfExistence, BuffNames.DoIEvenExist, BuffNames.FeelingOutOfSorts,
            BuffNames.ImpendingEpisode, BuffNames.Abducted, BuffNames.Poisoned, BuffNames.ZombieFreeze
        };

        private static bool Unpleasant(BuffInstance moodlet)
        {
            return moodlet != null && moodlet.EffectValue < 0 && moodlet.Guid != MagicRecovery.FizzleBuff && Array.IndexOf(Countdowns, moodlet.Guid) < 0;
        }

        private static void Soothe(Sim sim)
        {
            foreach (BuffInstance moodlet in sim.BuffManager.Buffs)
                if (Unpleasant(moodlet) && moodlet.TimeoutCount > 0f) moodlet.TimeoutCount *= MysticTuning.kTemperanceDuration;
        }

        private static void Soothe(Sim sim, BuffInstance coming)
        {
            if (!Unpleasant(coming)) return;
            BuffNames id = coming.Guid;
            BuffInstance prior = sim.BuffManager.GetElement(id);
            float before = prior == null ? 0f : prior.TimeoutCount;
            JournalBootstrap.RunLater(delegate
            {
                BuffInstance moodlet = sim.HasBeenDestroyed || sim.BuffManager == null ? null : sim.BuffManager.GetElement(id);
                if (moodlet != null && moodlet.TimeoutCount > 0f)
                    moodlet.TimeoutCount = BlessingRules.Shortened(before, moodlet.TimeoutCount, moodlet != prior, MysticTuning.kTemperanceDuration);
            });
        }

        private static bool Relates(FortuneCard card)
        {
            return card == FortuneCard.Hermit || card == FortuneCard.Justice || card == FortuneCard.Judgement || card == FortuneCard.World;
        }

        internal static bool Relates(Sim sim)
        {
            Active fortune = Current(sim);
            return fortune != null && Relates(fortune.Card);
        }

        internal static bool AnyRelationships
        {
            get
            {
                foreach (Active fortune in active.Values) if (Relates(fortune.Card)) return true;
                return false;
            }
        }

        private static bool Betrayed(Sim hurt, Sim by)
        {
            BuffBetrayed.BuffInstanceBetrayed betrayal;
            return BuffBetrayed.DoesSimFeelBetrayed(hurt, by.SimDescription, out betrayal);
        }

        internal static float RelationshipFactor(Sim sim, Sim other, SocialRuleLHS social, float before, float change)
        {
            Active fortune = Current(sim);
            if (fortune == null) return 1f;
            bool gain = change > 0f;
            switch (fortune.Card)
            {
                case FortuneCard.World: return gain ? 1f + MysticTuning.kWorldBonus : 1f;
                case FortuneCard.Hermit: return gain ? 1f + MysticTuning.kHermitRelationships : 1f;
                case FortuneCard.Judgement: return gain && (before < 0f || social.Key == "Apologize" || Betrayed(sim, other) || Betrayed(other, sim)) ? 1f + MysticTuning.kJudgementRelationships : 1f;
                case FortuneCard.Justice:
                    return (gain && social.IntendedCommodity == CommodityTypes.Friendly) || (!gain && social.IsActionIntentionallyNegative())
                        ? 1f + MysticTuning.kJusticeRelationships : 1f;
                default: return 1f;
            }
        }

        internal static CastingRules ModifyRules(Sim sim, CastingRules rules)
        {
            if (Holds(sim, FortuneCard.Magician)) rules.FortuneRegeneration = MysticTuning.kMagicianRegeneration;
            if (Holds(sim, FortuneCard.Moon)) rules.FortuneAccuracy = MysticTuning.kMoonAccuracy;
            return rules;
        }

        internal static bool AnyLovers
        {
            get
            {
                foreach (Active fortune in active.Values) if (fortune.Card == FortuneCard.Lovers) return true;
                return false;
            }
        }

        internal static List<Sim> Lovers
        {
            get
            {
                if (!AnyLovers) return null;
                List<Sim> sims = new List<Sim>();
                foreach (Active fortune in active.Values)
                {
                    Sim sim = fortune.Card == FortuneCard.Lovers ? fortune.Owner.CreatedSim : null;
                    if (sim != null && !sim.HasBeenDestroyed) sims.Add(sim);
                }
                return sims;
            }
        }
    }

    internal sealed class FortuneMoodlet : Buff
    {
        private static readonly BuffNames[] Frights =
        {
            BuffNames.AfraidOfTheDark, BuffNames.CreepyGraveyard, BuffNames.Fear, BuffNames.FeelingAnxious,
            BuffNames.Horrified, BuffNames.Hydrophobic, BuffNames.Scared, BuffNames.TooManyPeople
        };
        private static readonly BuffNames[] Blushes = { BuffNames.Embarrassed, BuffNames.Humiliated, BuffNames.RejectedFirstKiss };
        private readonly FortuneCard card;

        internal FortuneMoodlet(BuffData data, FortuneCard card) : base(data) { this.card = card; }

        public override bool ShouldBlock(Buff coming)
        {
            BuffNames[] kept = card == FortuneCard.Strength ? Frights : card == FortuneCard.Fool ? Blushes : null;
            return kept != null && Array.IndexOf(kept, coming.BuffGuid) >= 0;
        }

        public override void OnRemoval(BuffManager manager, BuffInstance instance) { MysticFortunes.Ended(manager.Actor, card); }
    }

    #endregion

    #region Crystal ball

    internal static class MysticCrystalBall
    {
        internal static void Remove()
        {
            MysticRecord record = MysticRegistry.Record;
            if (record.CrystalBall == 0UL) return;
            Gem left = GlobalFunctions.ConvertGuidToObject<Gem>(new ObjectGuid(record.CrystalBall));
            record.CrystalBall = 0UL;
            if (left != null && !left.HasBeenDestroyed) left.Destroy();
        }
    }

    #endregion

    #region Ask for a Fortune Reading

    [Persistable]
    public sealed class AskForFortune : SocialInteraction
    {
        public static readonly InteractionDefinition Singleton = new Definition();
        [Persistable(false)] private TarotReading reading;

        protected override bool Run()
        {
            if (!PurchaseMagicalGoods.Trading(Target) || !SafeToSync()) return false;
            reading = new TarotReading(Target, Actor, null, MysticTuning.kFortunePrice);
            if (!reading.Prepare()) return false;
            if (!BeginSocialInteraction(new SocialInteractionB.Definition(null, JournalText.Get("Arcana.Mystic.Fortune.Reading"), false), true, false)) return false;
            StandardEntry();
            BeginCommodityUpdates();
            bool told = reading.Perform(this);
            FinishLinkedInteraction(true);
            WaitForSyncComplete();
            EndCommodityUpdates(told);
            StandardExit();
            return told;
        }

        public override void Cleanup()
        {
            if (reading != null) reading.Dispose();
            base.Cleanup();
        }

        [Persistable, DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, Sim, AskForFortune>
        {
            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair pair)
            {
                return JournalText.Format("Arcana.Mystic.Fortune.Interaction", UIUtils.FormatMoney(MysticTuning.kFortunePrice));
            }

            public override string[] GetPath(bool female) { return MysticMenu.Path; }

            protected override bool Test(Sim actor, Sim target, bool autonomous, ref GreyedOutTooltipCallback tooltip)
            {
                if (autonomous || actor == target || !actor.IsSelectable || !TarotReading.Suits(actor) || !PurchaseMagicalGoods.Trading(target)
                    || !TarotReading.Ready(actor, ref tooltip)) return false;
                if (actor.FamilyFunds >= MysticTuning.kFortunePrice) return true;
                tooltip = delegate { return JournalText.Get("Arcana.Mystic.NoMoney"); };
                return false;
            }
        }
    }

    #endregion
}
