namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::System.Reflection;
    using global::Sims3.Gameplay.Abstracts;
    using global::Sims3.Gameplay.ActorSystems;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.CAS;
    using global::Sims3.Gameplay.Careers;
    using global::Sims3.Gameplay.Core;
    using global::Sims3.Gameplay.EventSystem;
    using global::Sims3.Gameplay.Interactions;
    using global::Sims3.Gameplay.Interfaces;
    using global::Sims3.Gameplay.Objects;
    using global::Sims3.Gameplay.Objects.CookingObjects;
    using global::Sims3.Gameplay.Objects.Electronics;
    using global::Sims3.Gameplay.Objects.HobbiesSkills;
    using global::Sims3.Gameplay.Objects.Rewards;
    using global::Sims3.Gameplay.Services;
    using global::Sims3.Gameplay.Skills;
    using global::Sims3.Gameplay.Socializing;
    using global::Sims3.Gameplay.Utilities;
    using global::Sims3.SimIFace;
    using global::Sims3.SimIFace.CAS;
    using global::Sims3.UI.Controller;

    internal static class SocialRules
    {
        private static readonly FieldInfo Dictionary = typeof(SocialRuleRHS).GetField("sDictionary", BindingFlags.Static | BindingFlags.NonPublic);

        internal static List<SocialRuleRHS> All()
        {
            List<SocialRuleRHS> all = new List<SocialRuleRHS>();
            foreach (List<SocialRuleRHS> rules in ((Dictionary<string, List<SocialRuleRHS>>)Dictionary.GetValue(null)).Values) all.AddRange(rules);
            return all;
        }
    }

    // The game has one winner callback for each fight social, so the Blessing of Vitality, the Strength fortune and Enchanted Vigor share it.
    public static class FightOdds
    {
        private static readonly FieldInfo Callback =
            typeof(SocialRuleRHS).GetField("mProceduralEffectBeforeUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo Native = typeof(SocialCallback).GetMethod("DecideWinnerOfFight", BindingFlags.Static | BindingFlags.Public);
        private static readonly MethodInfo Adjusted = typeof(FightOdds).GetMethod("DecideWinner", BindingFlags.Static | BindingFlags.Public);
        [Persistable(false)] private static readonly List<SocialRuleRHS> Swapped = new List<SocialRuleRHS>();

        internal static void Install()
        {
            foreach (SocialRuleRHS rule in SocialRules.All())
            {
                if (!Native.Equals(Callback.GetValue(rule))) continue;
                Callback.SetValue(rule, Adjusted);
                Swapped.Add(rule);
            }
        }

        internal static void Remove()
        {
            foreach (SocialRuleRHS rule in Swapped)
                if (Adjusted.Equals(Callback.GetValue(rule))) Callback.SetValue(rule, Native);
            Swapped.Clear();
        }

        // Public because the game finds it by reflection.
        public static void DecideWinner(Sim actor, Sim target, string interaction, ActiveTopic topic, InteractionInstance i)
        {
            SocialCallback.DecideWinnerOfFight(actor, target, interaction, topic, i);
            SocialInteractionA fight = i as SocialInteractionA;
            if (fight == null || actor == null || target == null) return;
            Favor(actor, target, fight, GenieBlessings.Has(actor, Blessing.Vitality), GenieBlessings.Has(target, Blessing.Vitality), BlessingRules.FightBonus);
            Favor(actor, target, fight, MysticFortunes.Holds(actor, FortuneCard.Strength), MysticFortunes.Holds(target, FortuneCard.Strength), MysticTuning.kStrengthFightBonus);
            EnchantedVigor.Favor(actor, target, fight);
        }

        private static void Favor(Sim actor, Sim target, SocialInteractionA fight, bool actorBlessed, bool targetBlessed, float bonus)
        {
            if (actorBlessed == targetBlessed) return;
            float chance = ActorChance(actor, target);
            if (float.IsNaN(chance) || fight.ActorWinsFight == actorBlessed) return;
            float odds = actorBlessed ? chance : 1f - chance;
            float raised = Math.Min(odds + bonus, BlessingRules.FightCap);
            if (raised <= odds) return;
            if (RandomUtil.RandomChance01((raised - odds) / (1f - odds))) fight.ActorWinsFight = actorBlessed;
        }

        private static float ActorChance(Sim actor, Sim target)
        {
            if (actor.SimDescription.IsBonehilda || target.SimDescription.IsBonehilda) return float.NaN;
            if ((Level(actor, SkillNames.MartialArts) > 0) != (Level(target, SkillNames.MartialArts) > 0)) return float.NaN;
            if (actor.HasTrait(TraitNames.Loser) != target.HasTrait(TraitNames.Loser)) return float.NaN;
            if (BodyBuilder(actor) != BodyBuilder(target)) return float.NaN;
            float chance = 0.5f + (Math.Max(0, Level(actor, SkillNames.Athletic)) - Math.Max(0, Level(target, SkillNames.Athletic)))
                * Conversation.AthleticSkillFightModifier;
            if (Tough(actor)) chance += Conversation.TraitSimFightModifier;
            if (Tough(target)) chance -= Conversation.TraitSimFightModifier;
            if (actor.HasTrait(TraitNames.CanApprehendBurglar)) chance += Police.PoliceFightModifier;
            return Math.Max(0f, Math.Min(1f, chance));
        }

        private static int Level(Sim sim, SkillNames skill)
        {
            return sim.SkillManager == null ? 0 : sim.SkillManager.GetSkillLevel(skill);
        }

        private static bool BodyBuilder(Sim sim)
        {
            Athletic athletic = sim.SkillManager == null ? null : sim.SkillManager.GetSkill<Athletic>(SkillNames.Athletic);
            return athletic != null && athletic.IsBodyBuilder();
        }

        private static bool Tough(Sim sim)
        {
            return sim.HasTrait(TraitNames.Brave) || sim.BuffManager.HasElement(BuffNames.OddlyPowerful) ||
                sim.HasTrait(TraitNames.Evil) || sim.HasTrait(TraitNames.MeanSpirited);
        }
    }

    internal static class CreativeWork
    {
        private static readonly FieldInfo PaintTime = typeof(Easel).GetField("mPaintTimeSpent", BindingFlags.Instance | BindingFlags.NonPublic);

        internal static bool Read(Sim sim, out object work, out float progress)
        {
            work = null;
            progress = float.NaN;
            InteractionInstance current = sim.CurrentInteraction;
            if (current is Easel.Paint)
            {
                Easel easel = current.Target as Easel;
                if (easel == null || PaintTime == null) return false;
                work = easel;
                progress = (float)PaintTime.GetValue(easel);
                return true;
            }
            if (!(current is Computer.WriteNovel)) return false;
            work = Novel(sim);
            if (work == null) return false;
            progress = ((WrittenBookData)work).PercentComplete;
            return true;
        }

        internal static WrittenBookData Novel(Sim sim)
        {
            Writing writing = sim.SkillManager == null ? null : sim.SkillManager.GetSkill<Writing>(SkillNames.Writing);
            return writing == null ? null : writing.CurrentWriting;
        }

        internal static void Write(object work, float progress)
        {
            Easel easel = work as Easel;
            if (easel != null)
            {
                PaintTime.SetValue(easel, progress);
                return;
            }
            WrittenBookData book = work as WrittenBookData;
            if (book != null) book.PercentComplete = Math.Min(progress, 100f);
        }
    }

    internal static class PaintingBlessing
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string RandomArt = "Sims3.Gameplay.Objects.HobbiesSkills.Easel+Paint+Definition";
        private static readonly FieldInfo PictureKey = typeof(ImageObject).GetField("mPictureKey", Hidden);
        private static readonly FieldInfo Quality = typeof(ImageObject).GetField("mQuality", Hidden);
        private static readonly FieldInfo Stage = typeof(ImageObject).GetField("mPaintingStage", Hidden);
        private static readonly MethodInfo Redraw = typeof(ImageObject).GetMethod("UpdatePaintingStage", Hidden);

        private enum Artwork
        {
            Unknown,
            Random,
            Chosen
        }

        internal static void Improve(Sim sim, EaselCanvas canvas)
        {
            if (PictureKey == null || Quality == null || Stage == null || Redraw == null)
                throw new InvalidOperationException("Missing native painting API.");
            if (sim == null || sim.SimDescription == null || canvas.PainterSimId != sim.SimDescription.SimDescriptionId) return;
            Artwork artwork = Kind(sim);
            if (artwork == Artwork.Unknown || (uint)Stage.GetValue(canvas) != 0u) return;
            if (!RandomUtil.RandomChance(BlessingRules.CreativeQualityChance)) return;
            PaintingSkill.PaintingQuality current = (PaintingSkill.PaintingQuality)Quality.GetValue(canvas);
            PaintingSkill.PaintingQuality reroll = PaintingSkill.PickPaintingQuality(sim, SkillNames.Painting, (OccupationNames)0);
            if (reroll <= current) return;
            if (artwork == Artwork.Random)
            {
                ResourceKey key;
                PaintingSkill.PaintingQuality picked;
                int level = reroll == PaintingSkill.PaintingQuality.Masterpiece ? 11 : 10;
                if (!PaintingSkill.PickPainting(sim, SkillNames.Painting, (OccupationNames)0, canvas.Size, out key, out picked, level) || picked != reroll)
                    return;
                PictureKey.SetValue(canvas, key);
                World.SetIsPaintingTextureInUse(key, true, false);
            }
            Quality.SetValue(canvas, reroll);
            PaintingSkill skill = sim.SkillManager == null ? null : sim.SkillManager.GetSkill<PaintingSkill>(SkillNames.Painting);
            canvas.CalculateInitialValue((skill == null ? 0 : skill.GetNumPaintingsPaintedPerSize(canvas.Size)) + 1);
            NativeReflection.Call(Redraw, canvas, null, "ImageObject.UpdatePaintingStage");
        }

        // Random art comes only from the plain Paint menu; still lifes, memories and saved images keep their chosen picture.
        private static Artwork Kind(Sim sim)
        {
            Easel.Paint paint = sim.CurrentInteraction as Easel.Paint;
            if (paint == null || paint.InteractionDefinition == null) return Artwork.Unknown;
            object definition = paint.InteractionDefinition;
            if (definition.GetType().FullName != RandomArt) return Artwork.Chosen;
            FieldInfo level = definition.GetType().GetField("Level", BindingFlags.Instance | BindingFlags.Public);
            return level != null && (int)level.GetValue(definition) == -1 ? Artwork.Random : Artwork.Unknown;
        }
    }

    internal static class MealBlessing
    {
        internal static void Season(Sim sim)
        {
            Lot lot = sim.LotCurrent;
            if (lot == null || sim.SimDescription == null) return;
            ulong cook = sim.SimDescription.SimDescriptionId;
            foreach (IPartOfCookingProcess part in lot.GetObjects<IPartOfCookingProcess>())
            {
                CookingProcess process = part == null ? null : part.CookingProcess;
                if (process != null && !process.BornToCookEnhanced && process.PreparerId == cook) process.BornToCookEnhanced = true;
            }
        }
    }

    // Also settles the fortunes that shape relationships.
    public static class HarmonyBlessing
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo Callback = typeof(SocialRuleRHS).GetField("mProceduralEffectAfterUpdate", Hidden);
        private static readonly FieldInfo Highest = typeof(LongTermRelationship).GetField("mHighestLiking", Hidden);
        private static readonly MethodInfo Haunting = typeof(LongTermRelationship).GetMethod("UpdateHauntedSimGhostRelationship", Hidden);
        private static readonly MethodInfo Blessed = typeof(HarmonyBlessing).GetMethod("Settle", BindingFlags.Static | BindingFlags.Public);
        private static readonly long Stale = SimClock.ConvertToTicks(1f, TimeUnit.Hours);
        [Persistable(false)] private static readonly Dictionary<SocialRuleRHS, MethodInfo> Originals = new Dictionary<SocialRuleRHS, MethodInfo>();
        [Persistable(false)] private static readonly Dictionary<LongTermRelationship, Baseline> Baselines = new Dictionary<LongTermRelationship, Baseline>();
        [Persistable(false)] private static EventListener socials;
        [Persistable(false)] private static bool installed;

        private sealed class Baseline
        {
            internal float Liking;
            internal LongTermRelationshipTypes State;
            internal long Stamp;
            internal Sim Actor, Target;
            internal SocialInteractionA Interaction;
            internal SocialRule Effect;
        }

        internal static void Sync(bool wanted)
        {
            if (wanted && !installed) Install();
            else if (!wanted && installed) Remove();
            if (installed) DrainDeferred();
        }

        private static bool Shapes(Sim sim) { return GenieBlessings.Has(sim, Blessing.Harmony) || MysticFortunes.Relates(sim); }

        private static void Install()
        {
            installed = true;
            foreach (SocialRuleRHS rule in SocialRules.All())
            {
                if (Originals.ContainsKey(rule)) continue;
                MethodInfo original = Callback.GetValue(rule) as MethodInfo;
                // Native Unicorn rolls are conditional on a non-null after-update callback.
                if (original == null) continue;
                Originals[rule] = original;
                Callback.SetValue(rule, Blessed);
            }
            socials = EventTracker.AddListener(EventTypeId.kSocialInteraction, OnSocial);
        }

        internal static void Remove()
        {
            List<SocialRuleRHS> restored = new List<SocialRuleRHS>();
            foreach (KeyValuePair<SocialRuleRHS, MethodInfo> pair in Originals)
            {
                if (Callback.GetValue(pair.Key) != (object)Blessed) continue;
                Callback.SetValue(pair.Key, pair.Value);
                restored.Add(pair.Key);
            }
            foreach (SocialRuleRHS rule in restored) Originals.Remove(rule);
            Baselines.Clear();
            installed = false;
            MagicLifecycle.RemoveListener(ref socials);
        }

        public static void Settle(Sim actor, Sim target, string interaction, ActiveTopic topic, InteractionInstance i)
        {
            SocialInteractionA social = i as SocialInteractionA;
            SocialRule effect = social == null ? null : social.TargetEffect;
            Relationship relation = actor == null || target == null ? null : Relationship.Get(actor, target, false);
            Baseline baseline;
            if (relation != null && relation.LTR != null && Baselines.TryGetValue(relation.LTR, out baseline)
                && baseline.Interaction != null && !Object.ReferenceEquals(baseline.Interaction, i))
                Baselines.Remove(relation.LTR);
            else Correct(actor, target, effect);
            MethodInfo original;
            if (effect == null || effect.RHS == null || !Originals.TryGetValue(effect.RHS, out original) || original == null) return;
            SocialRuleRHS.ProceduralEffectDelegate call =
                Delegate.CreateDelegate(typeof(SocialRuleRHS.ProceduralEffectDelegate), original) as SocialRuleRHS.ProceduralEffectDelegate;
            if (call != null) call(actor, target, interaction, topic, i);
        }

        private static ListenerAction OnSocial(Event args)
        {
            SocialEvent socialEvent = args as SocialEvent;
            if (socialEvent != null && socialEvent.WasRecipient) return ListenerAction.Keep;
            Sim actor = args.Actor as Sim;
            Sim target = args.TargetObject as Sim;
            if (actor == null || target == null || (!Shapes(actor) && !Shapes(target)))
                return ListenerAction.Keep;
            Relationship relation = Relationship.Get(actor, target, false);
            if (relation == null || relation.LTR == null) return ListenerAction.Keep;
            Prune();
            Baseline baseline = new Baseline();
            baseline.Liking = relation.LTR.Liking;
            baseline.State = relation.LTR.CurrentLTR;
            baseline.Stamp = SimClock.CurrentTicks;
            SocialInteractionA social = actor.CurrentInteraction as SocialInteractionA;
            if (social != null && social.Target == target && social.TargetEffect != null && social.TargetEffect.RHS != null
                && Callback.GetValue(social.TargetEffect.RHS) == null)
            {
                baseline.Actor = actor; baseline.Target = target;
                baseline.Interaction = social; baseline.Effect = social.TargetEffect;
            }

            Baseline previous;
            if (baseline.Interaction != null && Baselines.TryGetValue(relation.LTR, out previous)
                && Object.ReferenceEquals(previous.Interaction, baseline.Interaction)) return ListenerAction.Keep;
            Baselines[relation.LTR] = baseline;
            if (baseline.Interaction != null)
                JournalBootstrap.RunLater(delegate { TryDeferred(relation.LTR, baseline); });
            return ListenerAction.Keep;
        }

        // The event precedes the liking update. A deferred task may run while the
        // native social is still yielding; retain the baseline until it leaves the queue.
        private static void TryDeferred(LongTermRelationship ltr, Baseline baseline)
        {
            Baseline current;
            if (!Baselines.TryGetValue(ltr, out current) || !Object.ReferenceEquals(current, baseline)) return;
            Sim actor = baseline.Actor, target = baseline.Target;
            if (actor == null || target == null || actor.HasBeenDestroyed || target.HasBeenDestroyed
                || actor.InteractionQueue == null || baseline.Interaction.Cancelled
                || SimClock.CurrentTicks - baseline.Stamp > Stale || Callback.GetValue(baseline.Effect.RHS) != null)
            { Baselines.Remove(ltr); return; }
            if (actor.InteractionQueue.IsRunning(baseline.Interaction, true)) return;
            Correct(actor, target, baseline.Effect);
        }

        private static void DrainDeferred()
        {
            foreach (KeyValuePair<LongTermRelationship, Baseline> pair in new List<KeyValuePair<LongTermRelationship, Baseline>>(Baselines))
            {
                if (pair.Value.Interaction == null) continue;
                TryDeferred(pair.Key, pair.Value);
            }
        }

        private static void Correct(Sim actor, Sim target, SocialRule effect)
        {
            if (actor == null || target == null) return;
            Relationship relation = Relationship.Get(actor, target, false);
            LongTermRelationship ltr = relation == null ? null : relation.LTR;
            Baseline baseline;
            if (ltr == null || !Baselines.TryGetValue(ltr, out baseline)) return;
            Baselines.Remove(ltr);
            if (effect == null || effect.LHS == null || effect.LHS.LTROverride != 0 || SimClock.CurrentTicks - baseline.Stamp > Stale) return;
            if (!Shapes(actor) && !Shapes(target)) return;
            float change = ltr.LastChange;
            if (!BlessingRules.Attributed(baseline.Liking, change, ltr.Liking)) return;
            if (change < 0f && ltr.CurrentLTR != baseline.State) return;
            float factor = GenieBlessings.Has(actor, Blessing.Harmony) || GenieBlessings.Has(target, Blessing.Harmony)
                ? change > 0f ? BlessingRules.HarmonyGain : BlessingRules.HarmonyLoss : 1f;
            factor *= MysticFortunes.RelationshipFactor(actor, target, effect.LHS, baseline.Liking, change) * MysticFortunes.RelationshipFactor(target, actor, effect.LHS, baseline.Liking, change);
            if (factor == 1f) return;
            float liking = BlessingRules.ClampLiking(baseline.Liking + change * factor);
            ltr.SetLiking(liking);
            if (liking > (float)Highest.GetValue(ltr)) Highest.SetValue(ltr, liking);
            if (liking >= 0f) ltr.RemoveInteractionBit(LongTermRelationship.InteractionBits.MakeEnemy);
            NativeReflection.Call(Haunting, ltr, new object[] { relation.SimDescriptionA.CreatedSim, relation.SimDescriptionB.CreatedSim },
                "LongTermRelationship.UpdateHauntedSimGhostRelationship");
        }

        private static void Prune()
        {
            if (Baselines.Count < 32) return;
            long now = SimClock.CurrentTicks;
            List<LongTermRelationship> old = new List<LongTermRelationship>();
            foreach (KeyValuePair<LongTermRelationship, Baseline> pair in Baselines)
                if (now - pair.Value.Stamp > Stale) old.Add(pair.Key);
            foreach (LongTermRelationship ltr in old) Baselines.Remove(ltr);
        }
    }

    internal sealed class GenieMagicRegistration : SkillManager
    {
        internal static void Register()
        {
            Skill existing;
            if (sDictionary.TryGetValue((ulong)GenieMagicSkill.GenieGuid, out existing))
            {
                if (!(existing is GenieMagicSkill)) throw new InvalidOperationException("Arcana Genie Magic skill ID collision.");
                return;
            }
            GenieMagicSkill prototype = GenieMagicSkill.Prototype();
            if (prototype == null) return;
            sDictionary.Add((ulong)GenieMagicSkill.GenieGuid, prototype);
            sSkillEnumValues.AddNewEnumValue("ArcanaGenieMagic", GenieMagicSkill.GenieGuid);
        }
    }

    internal static class GenieWishMenu
    {
        [Persistable(false)] private static InteractionDefinition originalLampWish;

        private static readonly FieldInfo LampWish = typeof(OccultGenie.MakeWish).GetField("Singleton", BindingFlags.Public | BindingFlags.Static);

        internal static void Prepare()
        {
            if (LampWish == null) throw new InvalidOperationException("Missing native MakeWish singleton.");
            InteractionDefinition current = LampWish.GetValue(null) as InteractionDefinition;
            if (current == GrantWish.LampSingleton) return;
            if (current == null || current.GetType().DeclaringType != typeof(OccultGenie.MakeWish)) return;
            originalLampWish = current;
            LampWish.SetValue(null, GrantWish.LampSingleton);
        }

        internal static void Restore()
        {
            if (originalLampWish != null && LampWish != null && LampWish.GetValue(null) == GrantWish.LampSingleton)
                LampWish.SetValue(null, originalLampWish);
            originalLampWish = null;
        }

        internal static bool IsLampWish(InteractionDefinition definition)
        {
            GrantWish.Definition arcana = definition as GrantWish.Definition;
            return arcana != null ? arcana.Mode == WishMode.Lamp : definition != null &&
                (definition == originalLampWish || definition.GetType().DeclaringType == typeof(OccultGenie.MakeWish));
        }

        internal static void Install(Sim sim)
        {
            if (sim == null) return;
            sim.Interactions.RemoveAll(delegate(InteractionObjectPair pair)
            { return pair.InteractionDefinition is GrantWish.Definition || originalLampWish != null && IsLampWish(pair.InteractionDefinition); });
            foreach (InteractionDefinition definition in GrantWish.Singletons) sim.AddInteraction(definition, true);
            if (originalLampWish != null) sim.AddInteraction(GrantWish.LampSingleton, true);
        }
    }

    [Persistable]
    internal sealed class WishRepoRequest
    {
        internal Lot Home;
        internal GameObject Target;
        internal long Deadline;
    }

    internal static class WishRepossession
    {
        [PersistableStatic] internal static List<WishRepoRequest> sRequests;
        internal static bool Request(Sim wisher)
        {
            Lot home = wisher.LotHome;
            Repoman service = Repoman.Instance;
            if (home == null || home.Household != wisher.Household || service == null) return false;
            if (service.IsServiceRequested(home) || service.IsAnySimAssignedToLot(home)) return false;
            if (sRequests == null) sRequests = WorldStateOwnership.Own("repo", new List<WishRepoRequest>());
            foreach (WishRepoRequest existing in sRequests) if (existing != null && existing.Home == home) return false;
            GameObject item = RepomanSituation.FindObjectToRepossess(home, 1000, new GetRepoCandidatesFunctor(new List<GameObject>()));
            if (item == null) return false;
            WishRepoRequest request = new WishRepoRequest();
            request.Home = home; request.Target = item; request.Deadline = WishState.After(24f);
            sRequests.Add(request);
            WishState.Wake();
            try { service.MakeServiceRequest(home, true, wisher.ObjectId, true); }
            catch { sRequests.Remove(request); throw; }
            return true;
        }

        internal static bool Waiting { get { return sRequests != null && sRequests.Count != 0; } }

        internal static void Tick()
        {
            if (!Waiting) return;
            foreach (WishRepoRequest request in new List<WishRepoRequest>(sRequests))
            {
                if (request == null || request.Home == null || !object.ReferenceEquals(LotManager.GetLot(request.Home.LotId), request.Home)
                    || request.Home.Household == null)
                { sRequests.Remove(request); continue; }
                if (Repoman.Instance == null) continue;
                GameObject registered = request.Target == null || request.Target.HasBeenDestroyed ? null
                    : Sims3.Gameplay.GlobalFunctions.ConvertGuidToObject<GameObject>(request.Target.ObjectId);
                if (request.Target != null && !request.Target.HasBeenDestroyed && registered == null
                    && SimClock.CurrentTicks < request.Deadline) continue;
                if (request.Target == null || request.Target.HasBeenDestroyed || request.Target.LotCurrent != request.Home
                    || !object.ReferenceEquals(registered, request.Target))
                {
                    Repoman.Instance.MakeServiceRequest(request.Home, false, ObjectGuid.InvalidObjectGuid);
                    sRequests.Remove(request);
                    continue;
                }
                Sim worker = Repoman.Instance.GetSimActiveOnLot(request.Home);
                RepomanSituation situation = worker == null ? null : ServiceSituation.FindServiceSituationInvolving(worker) as RepomanSituation;
                if (situation != null)
                {
                    situation.SetState(new WishRepoArrival(situation, request.Target));
                    sRequests.Remove(request);
                }
                else if (SimClock.CurrentTicks >= request.Deadline)
                {
                    Repoman.Instance.MakeServiceRequest(request.Home, false, ObjectGuid.InvalidObjectGuid);
                    sRequests.Remove(request);
                }
            }
        }
        internal static void ResetSaved() { sRequests = null; }
    }

    [Persistable]
    public sealed class WishRepoArrival : ChildSituation<RepomanSituation>
    {
        private GameObject item;
        public WishRepoArrival() { }
        public WishRepoArrival(RepomanSituation parent, GameObject target) : base(parent) { item = target; }
        public override void Init(RepomanSituation parent)
        {
            if (item == null || item.HasBeenDestroyed || !item.CanBeRepossessed(true)) { parent.SetToLeave(); return; }
            parent.OnServiceStarting();
            parent.Worker.SetHiddenFlags(HiddenFlags.Nothing);
            parent.Worker.FadeIn();
            ForceSituationSpecificInteraction(parent.Lot, parent.Worker, ServiceSituation.WalkToLot<RepomanSituation, RepomanSituation.InitialRepomanNotifications>.DoWalkToLot.Singleton,
                null, Arrived, Failed);
        }
        private void Arrived(Sim worker, float value)
        {
            if (item == null || item.HasBeenDestroyed || item.LotCurrent != Parent.Lot || !item.CanBeRepossessed(true)) { Parent.SetToLeave(); return; }
            DebtFreeRepossess interaction = ForceSituationSpecificInteraction(item, worker, DebtFreeRepossess.Singleton,
                null, Finished, Failed) as DebtFreeRepossess;
            if (interaction == null) { Parent.SetToLeave(); return; }
            interaction.RepomanSituation = Parent;
        }
        private void Finished(Sim worker, float value) { Parent.SetToLeave(); }
        private void Failed(Sim worker, float value) { Parent.SetToLeave(); }
    }

    public sealed class DebtFreeRepossess : RepomanSituation.Repossess
    {
        public static readonly InteractionDefinition Singleton = new Definition();
        protected override bool RouteToRepossess()
        { return RepomanSituation != null && (RepomanSituation.RouteRepomanToObject(Target) || RepomanSituation.TeleportRepomanToObject(Target)); }
        protected override bool Run()
        {
            Household household = Target.LotCurrent == null ? null : Target.LotCurrent.Household;
            if (household == null) return false;
            bool inWorld = Target.InWorld;
            int debt = household.DelinquentFunds;
            int value = Target.Value;
            Sims3.Gameplay.Gameflow.Singleton.DisableSave(this, "Gameplay/Services/Repoman:ServiceType");
            try { return base.Run(); }
            finally
            {
                try
                {
                    if (inWorld && !Target.InWorld && household.ComeAndSeeOutOfWorldObjects.Contains(Target))
                        household.DelinquentFunds += WishRules.RepossessionCredit(debt, household.DelinquentFunds, value);
                }
                finally { Sims3.Gameplay.Gameflow.Singleton.EnableSave(this); }
            }
        }
        [DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, GameObject, DebtFreeRepossess>
        {
            protected override bool Test(Sim actor, GameObject target, bool autonomous, ref GreyedOutTooltipCallback tooltip)
            { return target != null && target.CanBeRepossessed(true); }
        }
    }

    internal sealed class WishEffectRegistration : SkillManager
    {
        internal static void Register()
        {
            Skill existing;
            if (sDictionary.TryGetValue((ulong)WishEffectSkill.WishGuid, out existing))
            {
                if (!(existing is WishEffectSkill)) throw new InvalidOperationException("Arcana wish record skill ID collision.");
                return;
            }
            sDictionary.Add((ulong)WishEffectSkill.WishGuid, WishEffectSkill.Prototype());
            sSkillEnumValues.AddNewEnumValue("ArcanaWishEffects", WishEffectSkill.WishGuid);
        }
    }

    internal static class WishAging
    {
        internal static bool LoseDays(Sim sim, float days, bool nextStage)
        {
            SimDescription desc = sim.SimDescription;
            AgingState state = desc.AgingState;
            AgingManager manager = AgingManager.Singleton;
            if (manager == null || !manager.Enabled || state == null || state.IsAgingInProgress() || desc.IsPregnant) return false;
            if (!desc.Elder)
            {
                float remaining = manager.AgingYearsToSimDays(manager.GetCurrentAgingStageLength(desc) - desc.YearsSinceLastAgeTransition);
                if (nextStage || remaining < days)
                {
                    CASAgeGenderFlags oldAge = desc.Age;
                    manager.AgeTransitionWithoutCake(sim);
                    return desc.Age != oldAge || state.IsAgingInProgress() || sim.InteractionQueue.HasInteractionOfType(AgeUp.Singleton);
                }
            }
            state.ExtendAgingState(-days);
            return true;
        }

        [Persistable(false)] private static readonly List<WishYouthPayment> Pending = new List<WishYouthPayment>();

        internal static bool IsReserved(Sim first, Sim second)
        {
            foreach (WishYouthPayment payment in Pending)
                if (payment.Involves(first) || payment.Involves(second)) return true;
            return false;
        }

        internal static bool IsSponsor(Sim sim)
        {
            foreach (WishYouthPayment payment in Pending)
                if (payment.Mode != WishMode.Lamp && payment.Genie == sim) return true;
            return false;
        }

        internal static bool QueueYouth(Sim actor, Sim genie, Sim sim, WishMode mode, GenieLamp lamp)
        {
            if (!WishAgeDown.CanRun || sim.InteractionQueue == null || IsReserved(genie, sim) ||
                sim.InteractionQueue.HasInteractionOfType(AgeDown.Singleton)) return false;
            WishRecord record = WishState.Read(sim.SimDescription, false);
            if (record != null && record.YouthPending) return false;
            WishAgeDown job = WishAgeDown.Singleton.CreateInstance(sim, sim, new InteractionPriority(InteractionPriorityLevel.Aging), false, false) as WishAgeDown;
            if (job == null) return false;
            WishYouthPayment payment = new WishYouthPayment(job, actor, genie, sim, mode, lamp);
            job.Payment = payment;
            Pending.Add(payment);
            try
            {
                Sims3.Gameplay.Gameflow.Singleton.DisableSave(payment.Job, "Arcana.Genie.Wish.Dialog.Youth");
                if (sim.InteractionQueue.Add(job)) return true;
            }
            catch
            {
                Release(payment);
                throw;
            }
            Release(payment);
            return false;
        }

        internal static bool IsPending(WishYouthPayment payment) { return Pending.Contains(payment); }

        internal static void Release(WishYouthPayment payment)
        {
            if (Pending.Remove(payment))
                Sims3.Gameplay.Gameflow.Singleton.EnableSave(payment.Job);
        }

        internal static void Clear()
        {
            foreach (WishYouthPayment payment in Pending.ToArray()) Release(payment);
        }

        internal static void Tick()
        {
            foreach (WishYouthPayment payment in Pending.ToArray())
            {
                Sim sim = payment.Wisher;
                if (payment.Job.NativeExecuting || sim.CurrentInteraction == payment.Job) continue;
                if (sim.HasBeenDestroyed || sim.InteractionQueue == null || SimClock.CurrentTicks >= payment.Expires || !IsQueued(sim, payment.Job))
                    Release(payment);
            }
        }

        private static bool IsQueued(Sim sim, InteractionInstance job)
        {
            foreach (InteractionInstance queued in sim.InteractionQueue.InteractionList)
                if (queued == job) return true;
            return false;
        }

        internal static void Poll(Sim sim, WishRecord state)
        {
            if (!state.YouthPending) return;
            if (sim.SimDescription.YoungAdult)
            {
                state.YouthPending = false;
                SimDescription viewer = SimDescription.Find(state.YouthViewer);
                WishFeedback.Show(viewer == null || viewer.CreatedSim == null ? sim : viewer.CreatedSim, sim,
                    WishFeedback.SuccessKey(WishKind.Youth, false), sim.SimDescription.FirstName);
            }
            else if (!(sim.CurrentInteraction is WishAgeDown) && sim.InteractionQueue != null &&
                !sim.InteractionQueue.HasInteractionOfType(WishAgeDown.Singleton)) state.YouthPending = false;
        }
    }

    internal sealed class WishYouthPayment
    {
        internal readonly WishAgeDown Job;
        internal readonly Sim Actor, Genie, Wisher;
        internal readonly WishMode Mode;
        private readonly GenieLamp lamp;
        internal readonly long Expires;
        private readonly WishCommit commit;

        internal WishYouthPayment(WishAgeDown job, Sim actor, Sim genie, Sim wisher, WishMode mode, GenieLamp lamp)
        {
            Job = job; Actor = actor; Genie = genie; Wisher = wisher; Mode = mode; this.lamp = lamp;
            Expires = WishState.After(1f);
            commit = new WishCommit(Settle);
        }

        internal bool Involves(Sim sim) { return sim != null && (sim == Genie || sim == Wisher); }

        internal bool CanStart()
        {
            if (!WishAging.IsPending(this) || Actor.HasBeenDestroyed || Genie.HasBeenDestroyed || Wisher.HasBeenDestroyed || SimClock.CurrentTicks >= Expires) return false;
            if (Mode == WishMode.Lamp) return WishLamp.Lamp(Genie) == lamp && WishLamp.Allowed(Genie, Wisher);
            CastingRules rules = MagicCasters.ReadRules(Genie);
            GenieMagicSkill skill = GeniePower.Read(Genie.SimDescription, false);
            return skill != null && (Mode == WishMode.Guaranteed
                ? WishRules.GuaranteeAvailable(skill.Power, rules.LawOfTheLamp, skill.GuaranteeReady, SimClock.CurrentTicks)
                : WishRules.OrdinaryAvailable(skill.Power, skill.Capacity, skill.IsExhausted));
        }

        internal void Complete()
        {
            if (Wisher.SimDescription.YoungAdult) commit.EffectApplied();
        }

        private void Settle()
        {
            GenieMagicSkill skill = Mode == WishMode.Lamp ? null : GeniePower.Read(Genie.SimDescription, false);
            GenieWishes.Pay(Genie, Wisher, WishKind.Youth, Mode, lamp, skill, true);
            WishFeedback.Show(Actor, Wisher, WishFeedback.SuccessKey(WishKind.Youth, false), Wisher.SimDescription.FirstName);
            GenieWishes.AfterCommit(Actor, Genie, Wisher, WishKind.Youth, Mode, skill, true, false, string.Empty, 0);
        }
    }

    [Persistable]
    public sealed class WishAgeDown : Interaction<Sim, Sim>
    {
        internal static readonly InteractionDefinition Singleton = new Definition();
        [Persistable(false)] internal WishYouthPayment Payment;
        [Persistable(false)] private bool nativeExecuting;
        internal bool NativeExecuting { get { return nativeExecuting; } }
        private const BindingFlags InternalInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly MethodInfo NativeRun = typeof(AgeDown).GetMethod("RunNonPersistable", InternalInstance);
        private static readonly MethodInfo NativePrivacy = typeof(AgeDown).GetMethod("CheckForPrivacy", InternalInstance);
        private static readonly FieldInfo AgingActive = typeof(AgeDown).GetField("ActiveAgingInteraction", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly FieldInfo OriginalOutfit = typeof(AgingState).GetField("mOriginalOutfitKey", InternalInstance);
        internal static bool CanRun { get { return NativeRun != null && NativePrivacy != null && AgingActive != null && OriginalOutfit != null; } }

        protected override bool Run()
        {
            SimDescription sim = Actor.SimDescription;
            WishRecord legacy = WishState.Read(sim, false);
            if (Payment != null ? !Payment.CanStart() : legacy == null || !legacy.YouthPending) return false;
            if (!CanRun || sim.AgingState == null || sim.IsPregnant || sim.YoungAdult || Actor.BuffManager.HasTransformBuff()) return false;
            AgeDown native = AgeDown.Singleton.CreateInstance(Actor, Actor, GetPriority(), false, false) as AgeDown;
            if (native == null || !(bool)NativeReflection.Call(NativePrivacy, native, null, "AgeDown.CheckForPrivacy")) return false;
            while ((bool)AgingActive.GetValue(null))
            {
                if (Cancelled || Payment != null && !Payment.CanStart()) return false;
                if (Actor.WaitForExitReason(Sim.kWaitForExitReasonDefaultTime, ExitReason.Default)) return false;
            }
            if (Cancelled || Actor.HasExitReason(ExitReason.Default) || Payment != null && !Payment.CanStart()
                || sim.IsPregnant || sim.YoungAdult || Actor.BuffManager.HasTransformBuff()) return false;
            if (Actor.InteractionQueue.HasInteractionOfType(AgeDown.Singleton)) return false;
            native.OriginalAge = sim.Age;
            native.NewAge = CASAgeGenderFlags.YoungAdult;
            native.OriginalSimOutfit = Actor.CurrentOutfit;
            OriginalOutfit.SetValue(sim.AgingState, native.OriginalSimOutfit.Key);
            bool legacySaveLock = Payment == null;
            if (legacySaveLock) Sims3.Gameplay.Gameflow.Singleton.DisableSave(this, "Arcana.Genie.Wish.Dialog.Youth");
            AgingActive.SetValue(null, true);
            nativeExecuting = true;
            bool nativeReturned = false;
            bool aged = false;
            try
            {
                aged = (bool)NativeReflection.Call(NativeRun, native, null, "AgeDown.RunNonPersistable");
                nativeReturned = true;
                if (aged && sim.MidlifeCrisisManager != null) sim.MidlifeCrisisManager.ForceEndCrisis(true);
                return aged;
            }
            finally
            {
                try
                {
                    try { if (nativeReturned && !aged) RemoveNativeFallback(); }
                    finally
                    {
                        if (Payment != null) Payment.Complete();
                        else if (legacy != null) WishAging.Poll(Actor, legacy);
                    }
                }
                finally
                {
                    try { native.Cleanup(); }
                    finally
                    {
                        nativeExecuting = false;
                        if (legacySaveLock) Sims3.Gameplay.Gameflow.Singleton.EnableSave(this);
                        else WishAging.Release(Payment);
                    }
                }
            }
        }

        private void RemoveNativeFallback()
        {
            foreach (InteractionInstance item in new List<InteractionInstance>(Actor.InteractionQueue.InteractionList))
            {
                AgeDown fallback = item as AgeDown;
                if (fallback != null && fallback.CallbackOnCompletion == null)
                    Actor.InteractionQueue.CancelInteraction(fallback, false);
            }
        }

        public override void Cleanup()
        {
            try { if (Payment != null && !nativeExecuting) WishAging.Release(Payment); }
            finally { base.Cleanup(); }
        }

        [Persistable, DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, Sim, WishAgeDown>
        {
            protected override bool Test(Sim actor, Sim target, bool autonomous, ref GreyedOutTooltipCallback tooltip)
            { return actor == target && actor.SimDescription.AgingState != null; }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair pair)
            { return JournalText.Get("Arcana.Genie.Wish.Dialog.Youth"); }
        }
    }

    internal static class WishState
    {
        private const int QuietMinutes = 5;
        [Persistable(false)] private static AlarmHandle alarm = AlarmHandle.kInvalidHandle;
        [Persistable(false)] private static EventListener work;
        [Persistable(false)] private static int quiet;
        [Persistable(false)] private static readonly List<Sim> touched = new List<Sim>();

        // Looks at the whole town on the next minute instead of waiting out a quiet spell.
        internal static void Wake() { quiet = 0; }

        internal static WishRecord Read(SimDescription sim, bool create)
        {
            if (sim == null || sim.SkillManager == null) return null;
            if (create) Wake();
            WishEffectSkill skill = sim.SkillManager.GetElement(WishEffectSkill.WishGuid) as WishEffectSkill;
            if (skill == null && create)
            {
                WishEffectRegistration.Register();
                sim.SkillManager.AddElement(WishEffectSkill.WishGuid);
                skill = sim.SkillManager.GetElement(WishEffectSkill.WishGuid) as WishEffectSkill;
            }
            return skill == null ? null : skill.Record;
        }

        internal static long After(float hours)
        { return SimClock.CurrentTicks + SimClock.ConvertToTicks(hours, TimeUnit.Hours); }

        internal static void Prepare()
        {
            WishEffectRegistration.Register();
            WishBuffs.Register();
            GenieWishMenu.Prepare();
        }

        internal static void Start()
        {
            Prepare(); GenieBlessings.Start(); Wake(); Tick();
            alarm = AlarmManager.Global.AddAlarmRepeating(1f, TimeUnit.Minutes, OnMinute, 1f, TimeUnit.Minutes,
                "Arcana wish effects", AlarmType.NeverPersisted, null);
            work = EventTracker.AddListener(EventTypeId.kWentToWork, OnWork);
        }
        internal static void Stop()
        {
            MagicLifecycle.RemoveAlarm(ref alarm);
            touched.Clear();
            GenieBlessings.Stop();
            MagicLifecycle.RemoveListener(ref work);
        }

        private static ListenerAction OnWork(Event args)
        {
            Sim sim = args.Actor as Sim;
            bool affected = false;
            if (sim != null) Update(sim, ref affected);
            return ListenerAction.Keep;
        }

        private static void OnMinute() { JournalBootstrap.TryRun(Tick); }

        // The whole town is searched every few minutes. In between, only the Sims that a Genie's magic has touched are kept up.
        internal static void Tick()
        {
            WishAging.Tick();
            if (quiet > 0) quiet--;
            else
            {
                quiet = QuietMinutes - 1;
                touched.Clear();
                touched.AddRange(Sims3.Gameplay.Queries.GetObjects<Sim>());
            }
            bool harmony = false;
            for (int i = touched.Count - 1; i >= 0; i--)
            {
                bool affected = false;
                try { if (Update(touched[i], ref affected)) harmony = true; }
                catch (ResetException) { throw; }
                catch (Exception error) { JournalBootstrap.Report(error); }
                if (!affected) touched.RemoveAt(i);
            }
            WishRepossession.Tick();
            WishLamp.Tick();
            HarmonyBlessing.Sync(harmony || MysticFortunes.AnyRelationships);
        }

        private static bool Update(Sim sim, ref bool affected)
        {
            if (sim == null || sim.HasBeenDestroyed || sim.SimDescription == null || sim.BuffManager == null) return false;
            GenieMagicSkill power = GeniePower.Read(sim.SimDescription, false);
            WishBuffs.SyncExhaustion(sim, power);
            WishBuffs.Refresh(sim);
            WishEffectSkill travel = sim.SkillManager == null ? null : sim.SkillManager.GetElement(WishEffectSkill.WishGuid) as WishEffectSkill;
            if (power != null || travel != null) affected = true;
            if (travel != null) travel.RestoreTravelBuffs(sim);
            WishRecord state = travel == null ? null : travel.Record;
            if (state == null) return false;
            GenieBlessings.Update(sim, state);
            UpdateConsequences(sim, state);
            return state.BlessingEnds[(int)Blessing.Harmony] > SimClock.CurrentTicks;
        }

        private static void UpdateConsequences(Sim sim, WishRecord state)
        {
            LampRetreat.Check(sim, state);
            long now = SimClock.CurrentTicks;
            WishConsequences.UpdateWorld(sim, state, now);
            WishFate.Update(sim, state);
            WishAging.Poll(sim, state);
            if (state.LoveRevealAt > 0 && state.LoveRevealAt <= now && WishConsequences.EndLove(sim, state) && state.TakeLoveReveal(now))
            {
                GenieOutcomeBuffs.Give(sim, "LoveUnwished", 24f);
                WishFeedback.Show(sim, sim, "Arcana.Genie.Wish.Failure.LoveReveal", sim.SimDescription.FirstName);
            }
            EndJoy(sim, state, now);
            if (state.JoyEnds > now && state.ConcealedJoy) WishBuffs.ShowConcealedJoy(sim);
            if (!state.CareerPending) return;
            Occupation career = sim.SimDescription.CareerManager == null ? null : sim.SimDescription.CareerManager.Occupation;
            if (now >= state.CareerExpires || career == null || career.Guid != state.CareerGuid)
            { ClearCareer(sim, state); return; }
            if (state.WaitForCurrentShift)
            {
                if (!career.IsAtWork) state.WaitForCurrentShift = false;
                return;
            }
            if (career.IsAtWork)
            {
                float performance = WishRules.NormalizedPerformance(career.Performance, career is XpBasedCareer);
                if (!state.WorkStarted)
                {
                    state.WorkStarted = true;
                    state.LastPerformance = performance;
                    state.LastCareerLevel = career.Level;
                    state.PenaltyRemaining = WishRules.CareerPenalty;
                    WishBuffs.GiveWrong(sim, 24f, -10);
                }
                if (career.Level != state.LastCareerLevel) { ClearCareer(sim, state); return; }
                float gained = Math.Max(0f, performance - state.LastPerformance);
                float withheld = Math.Min(gained, state.PenaltyRemaining);
                if (withheld > 0f)
                {
                    XpBasedCareer xp = career as XpBasedCareer;
                    float units = xp != null && career.Performance > 0f ? xp.Experience / career.Performance / 100f : 1f;
                    career.UpdatePerformanceOrExperience(-withheld * units);
                    state.PenaltyRemaining -= withheld;
                }
                state.LastPerformance = WishRules.NormalizedPerformance(career.Performance, career is XpBasedCareer);
            }
            else if (state.WorkStarted) ClearCareer(sim, state);
        }

        internal static void JoyExpired(Sim sim)
        {
            WishRecord state = sim == null ? null : Read(sim.SimDescription, false);
            if (state != null && state.JoyEnds > 0) EndJoy(sim, state, SimClock.CurrentTicks);
        }

        private static void EndJoy(Sim sim, WishRecord state, long now)
        {
            if (!state.TakeJoyEnd(now)) return;
            bool concealed = state.ConcealedJoy;
            state.ConcealedJoy = false;
            sim.BuffManager.RemoveElement(WishBuffs.ConcealedHappiness);
            sim.BuffManager.RemoveElement(WishBuffs.BorrowedJoy);
            if (state.SadEnds > now)
            {
                GenieOutcomeBuffs.Give(sim, "JoyGone", SimClock.ConvertFromTicks(state.SadEnds - now, TimeUnit.Hours));
                if (concealed) WishFeedback.Show(sim, sim, "Arcana.Genie.Wish.Failure.HappinessReveal", sim.SimDescription.FirstName);
            }
        }

        private static void ClearCareer(Sim sim, WishRecord state)
        {
            state.CareerPending = false; state.CareerGuid = (OccupationNames)0; state.WorkStarted = false; state.PenaltyRemaining = 0;
            sim.BuffManager.RemoveElement(WishBuffs.CareerSetback);
        }
    }
}
