namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::System.Reflection;
    using global::Sims3.Gameplay;
    using global::Sims3.Gameplay.Abstracts;
    using global::Sims3.Gameplay.ActorSystems;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.CAS;
    using global::Sims3.Gameplay.Core;
    using global::Sims3.Gameplay.EventSystem;
    using global::Sims3.Gameplay.Interactions;
    using global::Sims3.Gameplay.Objects.Alchemy;
    using global::Sims3.Gameplay.Skills;
    using global::Sims3.Gameplay.Utilities;
    using global::Sims3.SimIFace;

    internal static class MagicLifecycle
    {
        private static readonly FieldInfo SkillMultipliers = typeof(InteractionInstance).GetField("mSkillMultipliers",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly Dictionary<ulong, WeakReference> practice = new Dictionary<ulong, WeakReference>();
        private static EventListener instantiated, householdSelected;
        private static EventListener practiced, practicedForTips;
        private static EventListener bought, pickedUp;
        private static EventListener becameOccult, addedOccult;
        private static EventListener enchantedBuff, enchantedDream, enchantedHarvest, enchantedInventory;
        private static AlarmHandle upkeep = AlarmHandle.kInvalidHandle;
        private static readonly Dictionary<ulong, WeakReference> pendingObjects = new Dictionary<ulong, WeakReference>();
        private static readonly Dictionary<ulong, WeakReference> retryObjects = new Dictionary<ulong, WeakReference>();
        private static bool registrationPending, registrationActive;
        private static int registrationVersion;

        internal static bool CastingInstalled { get { return SpellKnowledgeGates.Installed; } }

        internal static void Prepare()
        {
            if (GameUtils.IsInstalled(ProductVersion.EP7))
            {
                MagicRecovery.RegisterFizzle();
                FairyMoodlets.Register();
            }
        }

        internal static void Start()
        {
            if (!GameUtils.IsInstalled(ProductVersion.EP7))
                return;

            MagicRecovery.RegisterFizzle();
            FairyMoodlets.Register();
            SpellKnowledgeGates.Prepare();
            NativeSpellCosts.Start();
            registrationActive = true;
            World.OnObjectPlacedInLotEventHandler += OnPlaced;
            instantiated = EventTracker.AddListener(EventTypeId.kSimInstantiated, OnInstantiated);
            householdSelected = EventTracker.AddListener(EventTypeId.kHouseholdSelected, OnHouseholdSelected);
            InWorldState.InWorldSubStateChanging += OnSubStateChanging;
            if (!GameStates.IsCasState && !GameStates.IsEditTownState)
                GrimoireSupply.ReconcileStartingBooks(GrimoireSupply.StartingHousehold());
            practiced = EventTracker.AddListener(EventTypeId.kPracticedSpellcasting, OnPractice);
            practicedForTips = EventTracker.AddListener(EventTypeId.kPracticedSpellcastingForTips, OnPractice);
            bought = EventTracker.AddListener(EventTypeId.kBoughtObject, OnBought);
            pickedUp = EventTracker.AddListener(EventTypeId.kInventoryObjectAdded, OnPickedUp);
            becameOccult = EventTracker.AddListener(EventTypeId.kBecameOccult, OnBecameOccult);
            addedOccult = EventTracker.AddListener(EventTypeId.kBeAnOccult, OnAddedOccult);
            enchantedBuff = EventTracker.AddListener(EventTypeId.kGotBuff, EnchantmentEffects.OnBuff);
            enchantedDream = EventTracker.AddListener(EventTypeId.kPromisedDreamCompleted, EnchantmentEffects.OnDream);
            enchantedHarvest = EventTracker.AddListener(EventTypeId.kHarvestedHarvestable, EnchantmentEffects.OnHarvest);
            EnchantmentNative.Start();
            foreach (Sims3.Gameplay.Abstracts.GameObject target in Sims3.Gameplay.Queries.GetObjects<Sims3.Gameplay.Abstracts.GameObject>())
            {
                InstallInteractions(target);
            }
            SpellKnowledgeGates.InstallFor(Sims3.Gameplay.Core.Terrain.Singleton);
            GenieRain.Restore();
            Sim[] loadedSims = Sims3.Gameplay.Queries.GetObjects<Sim>();
            LovePotion.Forget();
            MysticFortunes.Clear();
            foreach (Sim sim in loadedSims)
            {
                LovePotion.Adopt(sim);
                MysticFortunes.Adopt(sim);
            }
            EnchantmentRuntime.AdoptAll(loadedSims);
            EnchantmentRuntime.RefreshAll(loadedSims);
            enchantedInventory = EventTracker.AddListener(EventTypeId.kInventoryObjectAdded, EnchantmentRuntime.OnInventoryAdded);
            EnchantmentRuntime.StartContextWatch();
            EnchantmentEffects.RestoreMoodlets(loadedSims);
            MagicRecovery.RefreshAll(loadedSims);
            FairyNeeds.RefreshAll(loadedSims);
            foreach (Sim sim in loadedSims) MotiveDecay.Sync(sim);
            upkeep = AlarmManager.Global.AddAlarmRepeating(5f, TimeUnit.Minutes, RunUpkeep, 5f, TimeUnit.Minutes,
                "Arcana magic upkeep", AlarmType.NeverPersisted, null);
        }

        internal static void Stop()
        {
            InWorldState.InWorldSubStateChanging -= OnSubStateChanging;
            RemoveListener(ref instantiated);
            RemoveListener(ref householdSelected);
            RemoveListener(ref practiced);
            RemoveListener(ref practicedForTips);
            RemoveListener(ref bought);
            RemoveListener(ref pickedUp);
            RemoveListener(ref becameOccult);
            RemoveListener(ref addedOccult);
            GrimoireSupply.Clear();
            RemoveEnchantmentListeners();
            RemoveAlarm(ref upkeep);
            EnchantmentRuntime.Clear();
            LovePotion.Forget();
            MysticFortunes.Clear();
            StopRegistration();
            FairyMenu.ClearRegistration();
            MagicRecovery.RestoreAll();
            NativeSpellCosts.Stop();
            FairyAuraAddition.Clear();
            practice.Clear();
            GenieRain.Clear();
        }
        private static void RemoveEnchantmentListeners()
        {
            RemoveListener(ref enchantedBuff);
            RemoveListener(ref enchantedDream);
            RemoveListener(ref enchantedHarvest);
            RemoveListener(ref enchantedInventory);
            EnchantmentNative.Stop();
        }

        internal static void RemoveListener(ref EventListener listener)
        {
            if (listener != null) EventTracker.RemoveListener(listener);
            listener = null;
        }

        internal static void RemoveAlarm(ref AlarmHandle alarm)
        {
            if (alarm != AlarmHandle.kInvalidHandle && AlarmManager.Global != null) AlarmManager.Global.RemoveAlarm(alarm);
            alarm = AlarmHandle.kInvalidHandle;
        }

        private static void RunUpkeep()
        {
            Sim[] sims = Sims3.Gameplay.Queries.GetObjects<Sim>();
            Dictionary<Sim, bool> refreshedNeeds = new Dictionary<Sim, bool>();
            JournalBootstrap.TryRun(MysticFortunes.Tick);
            JournalBootstrap.TryRun(delegate { MagicRecovery.RefreshAll(sims); });
            JournalBootstrap.TryRun(delegate { GeniePower.RegenerateAll(5f, sims); });
            JournalBootstrap.TryRun(delegate { FairyPower.RegenerateAll(5f, sims, refreshedNeeds); });
            JournalBootstrap.TryRun(delegate { FairyNeeds.RefreshAll(sims, refreshedNeeds); });
            JournalBootstrap.TryRun(delegate { ElfshotIllness.Upkeep(sims, 5f); });
            JournalBootstrap.TryRun(delegate { MagicCasters.UpdateAllHands(sims); });
            JournalBootstrap.TryRun(delegate { FairyMenu.Reconcile(sims); });
            JournalBootstrap.TryRun(RetryRegistration);
            JournalBootstrap.TryRun(delegate { EnchantmentRuntime.Tick(sims); });
        }

        private static void OnSubStateChanging(InWorldState.SubState previous, InWorldState.SubState next)
        {
            if (next != InWorldState.SubState.LiveMode) return;

            JournalBootstrap.TryRun(delegate
            {
                Household household = GrimoireSupply.StartingHousehold();
                GrimoireSupply.ReconcileStartingBooks(household);
            });
            JournalBootstrap.RefreshMeterNow();
            JournalBootstrap.RefreshMeter();
        }

        private static ListenerAction OnHouseholdSelected(Event args)
        {
            HouseholdUpdateEvent selected = args as HouseholdUpdateEvent;
            if (selected != null)
                GrimoireSupply.ReconcileStartingBooks(selected.Household);

            JournalBootstrap.RefreshMeter();
            return ListenerAction.Keep;
        }

        private static ListenerAction OnInstantiated(Event args)
        {
            Sim sim = args.Actor as Sim ?? args.TargetObject as Sim;
            if (sim != null)
            {
                WishState.Wake();
                JournalBootstrap.RunLater(delegate
                {
                    if (sim.HasBeenDestroyed) return;
                    SpellKnowledgeGates.InstallFor(sim);
                    FairyNeeds.Refresh(sim);
                    FairyAging.ApplyTravel(sim);
                    LovePotion.Adopt(sim);
                    MysticFortunes.Adopt(sim);
                    EnchantmentRuntime.Adopt(sim);
                    EnchantmentRuntime.AdoptPresentation(sim);
                    EnchantmentEffects.ReconcileSavedMoodlets(sim, SharedPower.Partner(sim) != null);
                    EnchantmentEffects.ReconcileStudy(sim);
                    MotiveDecay.Sync(sim);
                });
            }
            return ListenerAction.Keep;
        }

        private static ListenerAction OnBecameOccult(Event args)
        {
            Sim sim = args.Actor as Sim;

            if (sim != null)
            {
                bool grant = GrimoireSupply.ConsumeConversion(sim);
                JournalBootstrap.RunLater(delegate
                {
                    if (sim.HasBeenDestroyed) return;
                    if (grant) GrimoireSupply.GrantForConversion(sim);
                    FairyMenu.Install(sim);
                    MagicCasters.UpdateHands(sim);
                    FairyNeeds.Refresh(sim);
                });
            }
            return ListenerAction.Keep;
        }

        private static ListenerAction OnAddedOccult(Event args)
        {
            ListenerAction result = GrimoireSupply.ObserveOccultAddition(args);
            Sim sim = args.Actor as Sim;
            if (sim != null)
            {
                if (Household.ActiveHousehold != null && sim.Household == Household.ActiveHousehold
                    && !GameStates.IsCasState && !GameStates.IsEditTownState)
                    GrimoireSupply.GrantForCas(sim, Household.ActiveHousehold);
                JournalBootstrap.RunLater(delegate { FairyMenu.Install(sim); FairyNeeds.Refresh(sim); });
            }
            return result;
        }

        private static void StopRegistration()
        {
            registrationActive = false;
            World.OnObjectPlacedInLotEventHandler -= OnPlaced;
            pendingObjects.Clear();
            retryObjects.Clear();
            registrationPending = false;
            registrationVersion++;
        }

        private static void OnPlaced(object sender, EventArgs args)
        {
            World.OnObjectPlacedInLotEventArgs placed = args as World.OnObjectPlacedInLotEventArgs;
            if (placed != null) QueueRegistration(placed.ObjectId.Value, null);
        }

        private static ListenerAction OnBought(Event args)
        {
            Sims3.Gameplay.Abstracts.GameObject target = args.TargetObject as Sims3.Gameplay.Abstracts.GameObject;
            if (target != null) QueueRegistration(target.ObjectId.Value, target);
            return ListenerAction.Keep;
        }

        // New books reach Sims from shops, rewards and careers without being placed or bought.
        private static ListenerAction OnPickedUp(Event args)
        {
            AlchemyAccess.Install(args.TargetObject as Sims3.Gameplay.Abstracts.GameObject);
            return ListenerAction.Keep;
        }

        private static void QueueRegistration(ulong id, Sims3.Gameplay.Abstracts.GameObject target)
        {
            if (!registrationActive || id == 0UL) return;
            if (target != null || !pendingObjects.ContainsKey(id))
                pendingObjects[id] = target == null ? null : new WeakReference(target);
            retryObjects.Remove(id);
            if (registrationPending) return;
            registrationPending = true;
            int version = registrationVersion;
            JournalBootstrap.RunLater(delegate
            {
                if (!registrationActive || version != registrationVersion) return;
                registrationPending = false;
                Dictionary<ulong, WeakReference> batch = new Dictionary<ulong, WeakReference>(pendingObjects);
                pendingObjects.Clear();

                foreach (KeyValuePair<ulong, WeakReference> entry in batch) retryObjects[entry.Key] = entry.Value;
                Dictionary<ulong, bool> installed = new Dictionary<ulong, bool>();
                foreach (KeyValuePair<ulong, WeakReference> entry in batch)
                    if (RegisterObject(entry.Key, entry.Value, installed)) retryObjects.Remove(entry.Key);
            });
        }

        private static void RetryRegistration()
        {
            if (retryObjects.Count == 0) return;
            Dictionary<ulong, WeakReference> batch = new Dictionary<ulong, WeakReference>(retryObjects);
            Dictionary<ulong, bool> installed = new Dictionary<ulong, bool>();
            foreach (KeyValuePair<ulong, WeakReference> entry in batch)
            {
                retryObjects.Remove(entry.Key);
                RegisterObject(entry.Key, entry.Value, installed);
            }
        }

        private static void InstallInteractions(Sims3.Gameplay.Abstracts.GameObject target)
        {
            // Covers every object in the town, so one bad custom object must not stop the rest.
            try
            {
                if (target is AlchemyStation) SpellStudyStations.Install((AlchemyStation)target);
                SpellKnowledgeGates.InstallFor(target);
            }
            catch (ResetException) { throw; }
            catch (Exception error) { JournalBootstrap.Report(error); }
        }

        private static void InstallPlaced(Sims3.Gameplay.Abstracts.GameObject target, Dictionary<ulong, bool> installed)
        {
            if (target == null || target.HasBeenDestroyed || target is Sim || installed.ContainsKey(target.ObjectId.Value)) return;
            EnchantmentRuntime.CheckPlacement(target);
            InstallInteractions(target);
            installed[target.ObjectId.Value] = true;
        }

        private static bool RegisterObject(ulong id, WeakReference hint, Dictionary<ulong, bool> installed)
        {
            Sims3.Gameplay.Abstracts.GameObject target = global::Sims3.Gameplay.GlobalFunctions.ConvertGuidToObject<Sims3.Gameplay.Abstracts.GameObject>(new ObjectGuid(id));
            if (target == null && hint != null) target = hint.Target as Sims3.Gameplay.Abstracts.GameObject;
            if (target == null || target.HasBeenDestroyed || target.ObjectId.Value != id) return false;
            InstallPlaced(target, installed);

            Sims3.Gameplay.Core.Lot lot = target as Sims3.Gameplay.Core.Lot;
            if (lot != null)
                foreach (Sims3.Gameplay.Abstracts.GameObject member in lot.GetObjects<Sims3.Gameplay.Abstracts.GameObject>())
                    InstallPlaced(member, installed);
            return true;
        }

        private static ListenerAction OnPractice(Event args)
        {
            Sim sim = args.Actor as Sim;
            if (!CastingContext.IsWitch(sim) || SkillMultipliers == null)
            {
                return ListenerAction.Keep;
            }

            MagicWand.PracticeSpellCasting interaction = sim.CurrentInteraction as MagicWand.PracticeSpellCasting;
            if (interaction == null || !interaction.HasCommodityUpdate(CommodityKind.SkillSpellcasting))
            {
                return ListenerAction.Keep;
            }

            ulong id = sim.SimDescription.SimDescriptionId;
            WeakReference previous;
            if (practice.TryGetValue(id, out previous) && previous.Target == interaction)
            {
                return ListenerAction.Keep;
            }

            Dictionary<SkillNames, float> multipliers = SkillMultipliers.GetValue(interaction) as Dictionary<SkillNames, float>;
            float current;
            if (multipliers != null && multipliers.TryGetValue(SkillNames.Spellcasting, out current))
            {
                interaction.AlterSkillUpdateMultiplier(CommodityKind.SkillSpellcasting, current * (CastingRules.PracticeExperience - 1f));
                practice[id] = new WeakReference(interaction);
            }
            return ListenerAction.Keep;
        }
    }

    internal static class MagicRecovery
    {
        private const float FizzleMinutes = 300f;
        private const int FizzleMood = -10;
        private const string FizzleName = "Arcana.Witch.Fizzle.Name";
        internal static readonly BuffNames FizzleBuff = (BuffNames)ResourceUtils.HashString64("ArcanaWitchFizzle");
        private static readonly Dictionary<Motive, DecayOverride> overrides = new Dictionary<Motive, DecayOverride>();

        internal static void RegisterFizzle()
        {
            ulong id = (ulong)FizzleBuff;
            if (!BuffManager.BuffDictionary.ContainsKey(id))
            {
                Buff.BuffData data = OccultMoodlets.Data(FizzleBuff, FizzleName, FizzleMoodlet.DescriptionKey(CasterKind.Witch),
                    FizzleMood, FizzleMinutes / 60f, false);
                data.mThumbString = FizzleMoodlet.IconName(CasterKind.Witch);
                data.mThumbKey = ResourceKey.CreatePNGKey(data.mThumbString, 0u);
                data.mBuffCategory = BuffCategory.Physical;
                data.mProductVersion = ProductVersion.EP7;
                OccultMoodlets.Add(FizzleBuff, new FizzleMoodlet(data), FizzleName);
            }
        }

        internal static void Fizzle(Sim sim, CastingRules rules)
        {
            Give(sim, rules.FizzleDuration);
            if (!rules.Innate) Refresh(sim, rules);
        }

        internal static void Give(Sim sim, float duration)
        {
            BuffManager buffs = sim.BuffManager;
            buffs.RemoveElement(FizzleBuff);
            // The HUD refreshes its moodlet grid last, so an earlier listener failing mid-cast hides the new moodlet.
            // Repeat the notification once the cast's callback has returned, as Buff.OnReAddition does.
            AlarmManager.Global.AddAlarm(0f, TimeUnit.Seconds, buffs.OnBuffsChanged, "Arcana Fizzle Buffs Changed", AlarmType.DeleteOnReset, sim);
            buffs.AddElementIgnoreDelay(FizzleBuff, FizzleMood, FizzleMinutes * duration, Origin.FromSpell);
        }

        internal static PowerRecovery AppliedRegeneration(Motive motive)
        {
            DecayOverride current;
            return motive != null && overrides.TryGetValue(motive, out current) && motive.Tuning == current.Current
                ? current.Regeneration : PowerRecovery.Baseline;
        }

        internal static void RefreshAll(Sim[] sims)
        {
            Dictionary<Motive, bool> present = new Dictionary<Motive, bool>();
            foreach (Sim sim in sims)
            {
                if (!CastingContext.IsWitch(sim) || sim.Motives == null || sim.BuffManager == null)
                {
                    continue;
                }
                Motive motive = Refresh(sim, CastingContext.ReadRules(sim));
                if (motive != null)
                {
                    present[motive] = true;
                }
            }

            List<Motive> old = new List<Motive>();
            foreach (KeyValuePair<Motive, DecayOverride> pair in overrides)
            {
                if (!present.ContainsKey(pair.Key))
                {
                    pair.Value.Restore(pair.Key);
                    old.Add(pair.Key);
                }
            }
            foreach (Motive motive in old)
            {
                overrides.Remove(motive);
            }
        }

        internal static void RestoreAll()
        {
            foreach (KeyValuePair<Motive, DecayOverride> pair in overrides)
            {
                pair.Value.Restore(pair.Key);
            }
            overrides.Clear();
        }

        private static Motive Refresh(Sim sim, CastingRules rules)
        {
            Motive motive = sim.Motives.GetMotive(CommodityKind.MagicFatigue);
            if (motive == null || motive.Tuning == null)
            {
                return null;
            }

            PowerRecovery regeneration = rules.RegenerationFactors(sim.IsSleeping, SimClock.Hours24 < 4, sim.BuffManager.HasElement(FizzleBuff));
            float rate = regeneration.Rate;
            DecayOverride previous;
            if (overrides.TryGetValue(motive, out previous))
            {
                if (motive.Tuning == previous.Current && rate == previous.Regeneration.Rate)
                {
                    previous.Regeneration = regeneration;
                    return motive;
                }
                previous.Restore(motive);
                overrides.Remove(motive);
            }
            if (rate == 1f)
            {
                if (regeneration.Hour != 1f || regeneration.Fizzle != 1f || regeneration.Coven != 1f ||
                    regeneration.Rank != 1f || regeneration.Rest != 1f)
                {
                    overrides.Add(motive, new DecayOverride(motive.Tuning, motive.Tuning, regeneration));
                }
                return motive;
            }

            MotiveTuning original = motive.Tuning;
            MotiveTuning adjusted = MotiveDecay.Scaled(original, rate);
            if (adjusted == null)
            {
                return motive;
            }

            motive.Tuning = adjusted;
            overrides.Add(motive, new DecayOverride(original, adjusted, regeneration));
            return motive;
        }

        private sealed class DecayOverride
        {
            internal readonly MotiveTuning Current;
            internal PowerRecovery Regeneration;
            private readonly MotiveTuning original;

            internal DecayOverride(MotiveTuning original, MotiveTuning current, PowerRecovery regeneration)
            {
                this.original = original;
                Current = current;
                Regeneration = regeneration;
            }

            internal void Restore(Motive motive)
            {
                if (motive.Tuning == Current)
                {
                    motive.Tuning = original;
                }
            }
        }
    }

    // One moodlet for every caster. Each instance only picks the description and icon for the Sim's occult.
    internal sealed class FizzleMoodlet : Buff
    {
        private const string NativePrefix = "Gameplay/Excel/buffs/BuffList:";

        internal FizzleMoodlet(BuffData data) : base(data) { }

        internal static string DescriptionKey(CasterKind kind)
        {
            switch (kind)
            {
                case CasterKind.Fairy: return "Arcana.Fairy.Fizzle.Description";
                case CasterKind.Genie: return "Arcana.Genie.Fizzle.Description";
                default: return "Arcana.Witch.Fizzle.Description";
            }
        }

        internal static string IconName(CasterKind kind) { return "Arcana.Moodlet." + kind + "Fizzle"; }

        // The game calls this on the Sim's own copy, before the HUD hears of it.
        public override void OnAddition(BuffManager manager, BuffInstance instance, bool travelReaddition)
        {
            CasterKind kind;
            if (!MagicCasters.TryKind(manager.Actor, out kind)) return;
            instance.mDescription = NativePrefix + DescriptionKey(kind);
            instance.SetThumbnail(IconName(kind), 0u, null);
        }
    }

    internal static class MotiveDecay
    {
        private const string NamePrefix = "Gameplay/Excel/buffs/BuffList:";
        // Vigor has no end of its own. Its share is renewed while the charm is carried and runs out if Arcana is removed.
        private const float VigorMinutes = 1440f;
        // The game multiplies need decay by up to three of these moodlets.
        private static readonly BuffNames[] Slots = { BuffNames.CommodityDecayModifier2, BuffNames.CommodityDecayModifier1, BuffNames.CommodityDecayModifier };
        private static readonly CommodityKind[] Needs =
        {
            CommodityKind.Hunger, CommodityKind.VampireThirst, CommodityKind.Bladder, CommodityKind.Energy,
            CommodityKind.Fun, CommodityKind.Social, CommodityKind.Hygiene, CommodityKind.Fatigue
        };

        // One moodlet carries every Arcana effect on a Sim's needs. It is worked out from the effects that are active now,
        // so they can start and end in any order. Moodlets of the game's own are left alone.
        internal static void Sync(Sim sim)
        {
            BuffManager buffs = sim.BuffManager;
            if (buffs == null) return;
            float blessed = GenieBlessings.MinutesLeft(sim, Blessing.Vitality), fated = MysticFortunes.NeedMinutes(sim);
            bool vigor = EnchantmentEffects.HasVigor(sim);
            float minutes = vigor ? VigorMinutes : Math.Max(blessed, fated);
            bool kept = false;
            foreach (BuffNames slot in Slots)
            {
                BuffCommodityDecayModifier.BuffInstanceCommodityDecayModifier own = buffs.GetElement(slot) as BuffCommodityDecayModifier.BuffInstanceCommodityDecayModifier;
                if (own == null || own.mBuffName == null || !own.mBuffName.StartsWith(NamePrefix + "Arcana.", StringComparison.Ordinal)) continue;
                kept = minutes > 0f && own.mBuffName == NamePrefix + "Arcana.SlowNeeds.Name";
                if (kept)
                    foreach (CommodityKind need in Needs)
                        if (Math.Abs(own.GetCommodityMultiplier(need) - Factor(sim, need, blessed > 0f, vigor)) > 0.001f) { kept = false; break; }
                if (!kept) buffs.RemoveElement(slot);
                else own.TimeoutCount = minutes;
                break;
            }
            if (kept || minutes <= 0f) return;
            foreach (BuffNames slot in Slots)
            {
                if (buffs.HasElement(slot)) continue;
                if (!buffs.AddElementIgnoreDelay(slot, 0, minutes, Origin.None)) return;
                BuffCommodityDecayModifier.BuffInstanceCommodityDecayModifier own = buffs.GetElement(slot) as BuffCommodityDecayModifier.BuffInstanceCommodityDecayModifier;
                if (own == null) return;
                own.SetCustomBuffInstanceName("Arcana.SlowNeeds.Name");
                own.SetCustomBuffInstanceDescription("Arcana.SlowNeeds.Description");
                own.SetThumbnail("Arcana.Moodlet." + "EnchantedVigor", 0u, null);
                foreach (CommodityKind need in Needs) own.AddCommodityMultiplier(need, Factor(sim, need, blessed > 0f, vigor));
                buffs.OnBuffsChanged();
                return;
            }
        }

        // Fatigue decays toward rested, so there a higher factor is a faster recovery.
        private static float Factor(Sim sim, CommodityKind need, bool blessed, bool vigor)
        {
            float factor = MysticFortunes.NeedFactor(sim, need);
            if (need == CommodityKind.Fatigue) return blessed ? factor * BlessingRules.FatigueRecovery : factor;
            if (blessed && need != CommodityKind.VampireThirst) factor *= BlessingRules.NeedDecay;
            if (vigor && need == CommodityKind.Energy) factor *= EnchantmentTuning.VigorFatigueFactor;
            return factor;
        }

        private static readonly FieldInfo DecayCurve = typeof(MotiveTuning).GetField("mMotiveDecayCurve", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo BuffTriggers = typeof(MotiveTuning).GetField("mBuffTriggers", BindingFlags.Instance | BindingFlags.NonPublic);

        internal static MotiveTuning Scaled(MotiveTuning original, float factor)
        {
            MotiveTuning adjusted = NativeReflection.Clone(original);
            if (original.DecayType == DecayType.VariableDecayByMoodlet && original.BuffTriggers != null)
            {
                List<MotiveTuning.MotiveBuffTrigger> triggers = new List<MotiveTuning.MotiveBuffTrigger>();
                foreach (MotiveTuning.MotiveBuffTrigger item in original.BuffTriggers)
                {
                    MotiveTuning.MotiveBuffTrigger copy = NativeReflection.Clone(item);
                    if (copy.mDecay > 0f)
                    {
                        copy.mDecay *= factor;
                    }
                    triggers.Add(copy);
                }
                BuffTriggers.SetValue(adjusted, triggers);
                return adjusted;
            }
            if ((original.DecayType == DecayType.FixedDecay || original.DecayType == DecayType.DecayToZero) && original.MotiveDecayCurve != null)
            {
                Curve curve = new Curve();
                curve.Points = new List<Vector2>();
                foreach (Vector2 point in original.MotiveDecayCurve.Points)
                {
                    curve.Points.Add(new Vector2(point.x, point.y < 0f ? point.y * factor : point.y));
                }
                DecayCurve.SetValue(adjusted, curve);
                return adjusted;
            }
            return null;
        }
    }

    internal static class MagicSuppression
    {
        internal const string Bane = "household_occultists_bane";

        internal static bool Blocks(Sim actor, GameObject target)
        {
            return OnLot(actor == null ? null : actor.LotCurrent) || OnLot(target == null ? null : target.LotCurrent);
        }

        internal static bool OnLot(Lot lot)
        {
            return EnchantmentRuntime.BaneOn(lot);
        }
    }
}
