namespace Arcana
{
    using global::Sims3.Gameplay.ActorSystems;
    using global::System;
    using global::System.Collections.Generic;
    using global::System.Reflection;
    using global::Sims3.Gameplay.Abstracts;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.CAS;
    using global::Sims3.Gameplay.Controllers;
    using global::Sims3.Gameplay.Core;
    using global::Sims3.Gameplay.Interactions;
    using global::Sims3.Gameplay.Services;
    using global::Sims3.Gameplay.Situations;
    using global::Sims3.Gameplay.Socializing;
    using global::Sims3.Gameplay.UI;
    using global::Sims3.Gameplay.Utilities;
    using global::Sims3.SimIFace;
    using global::Sims3.SimIFace.CAS;
    using global::Sims3.UI;

    #region Settings

    // The game finds ARCMysticTuning.xml by this class's full name.
    public static class MysticTuning
    {
        [Tunable] public static int kServiceFee = 0;
        [Tunable] public static float kArrivalDelayMinutes = 30f;
        [Tunable] public static float kVisitHours = 5f;
        [Tunable] public static float kExtraHoursAfterSocializing = 0.5f;
        [Tunable] public static int kRouteAttempts = 3;

        [Tunable] public static float kStockRefreshHours = 48f;
        [Tunable] public static float[] kLovePotionStock = { 1f, 3f };
        [Tunable] public static float kLovePotionChance = 100f;
        [Tunable] public static float[] kFairyDustStock = { 2f, 5f };
        [Tunable] public static float kFairyDustChance = 85f;
        [Tunable] public static float[] kTarotDeckStock = { 1f, 1f };
        [Tunable] public static float kTarotDeckChance = 100f;
        [Tunable] public static int kIngredientChoices = 6;
        [Tunable] public static float[] kIngredientStock = { 2f, 6f };
        [Tunable] public static int kGemChoices = 4;
        [Tunable] public static float[] kGemStock = { 1f, 2f };
        [Tunable] public static int kEnchantedChoices = 3;
        [Tunable] public static float[] kEnchantedStock = { 1f, 1f };

        [Tunable] public static int kLovePotionPrice = 150;
        [Tunable] public static int kFairyDustPrice = 45;
        [Tunable] public static int kTarotDeckPrice = 666;
        [Tunable] public static float kIngredientMarkup = 1.5f;
        [Tunable] public static float kGemMarkup = 1.25f;
        [Tunable] public static int kMostNativeValue = 500;
        [Tunable] public static float[] kEnchantmentPrices = { 120f, 260f };

        [Tunable] public static float kIrresistibleHours = 6f;
        [Tunable] public static int kIrresistibleMood = 15;

        [Tunable] public static int kBlindDateLeastFee = 50;
        [Tunable] public static int kBlindDateMostFee = 5000;
        [Tunable] public static int kBlindDateFeeStep = 25;
        [Tunable] public static int kBlindDateFirstFee = 1000;
        [Tunable] public static float[] kBlindDateTiers = { 500f, 1000f, 2500f, 4000f };
        [Tunable] public static float[] kBlindDatePreference = { 1f, 3f, 8f };
        [Tunable] public static int kBlindDateBestChoices = 3;
        [Tunable] public static float kBlindDateAwfulTrait = 60f;
        [Tunable] public static float kBlindDateOppositeTrait = 30f;
        [Tunable] public static int kBlindDateTries = 3;
        [Tunable] public static float kBlindDateDelayMinutes = 30f;
        [Tunable] public static float kBlindDateWaitMinutes = 120f;

        [Tunable] public static int kFortunePrice = 100;
        [Tunable] public static float kReadingLeastLiking = -40f;
        [Tunable] public static float kReadingLiking = 8f;
        [Tunable] public static float kFortuneCooldownDays = 3f;
        [Tunable] public static float kFortuneHours = 24f;
        [Tunable] public static float kDeathHours = 12f;
        [Tunable] public static float kLoversAttraction = 25f;
        [Tunable] public static float kHierophantLearning = 0.25f;
        [Tunable] public static float kPriestessExperience = 0.5f;
        [Tunable] public static float kEmperorPerformance = 0.25f;
        [Tunable] public static float kChariotLearning = 0.25f;
        [Tunable] public static float kChariotRecovery = 2f;
        [Tunable] public static float kStrengthFightBonus = 0.2f;
        [Tunable] public static float kHermitSocialDecay = 0.25f;
        [Tunable] public static float kHermitRelationships = -0.25f;
        [Tunable] public static float kJusticeRelationships = 0.25f;
        [Tunable] public static float kHangedManProgress = -0.25f;
        [Tunable] public static float kTemperanceDuration = 0.75f;
        [Tunable] public static float kDevilJealousy = 20f;
        [Tunable] public static float kStarHappiness = 0.5f;
        [Tunable] public static float kJudgementRelationships = 0.5f;
        [Tunable] public static float kWorldBonus = 0.25f;
        [Tunable] public static int kFoolMood = 10;
        [Tunable] public static int kEmpressMood = 15;
        [Tunable] public static int kEmperorMood = 15;
        [Tunable] public static int kChariotMood = 15;
        [Tunable] public static int kStrengthMood = 15;
        [Tunable] public static int kHangedManMood = -10;
        [Tunable] public static int kTemperanceMood = 10;
        [Tunable] public static int kDevilMood = 10;
        [Tunable] public static int kStarMood = 20;
        [Tunable] public static int kWorldMood = 30;
        [Tunable] public static int kWheelMood = 15;
        [Tunable] public static int kTowerMood = -15;
        [Tunable] public static float kMagicianRegeneration = 0.5f;
        [Tunable] public static int kDeathMood = -20;
        [Tunable] public static int kSunMood = 25;
        [Tunable] public static float kSunDecay = 0.75f;
        [Tunable] public static float kMoonAccuracy = 10f;

        [Tunable] public static float kLampChance = 2f;
        [Tunable] public static float kLampChancePerMilestone = 1f;
        [Tunable] public static float kLampMostChance = 5f;
        [Tunable] public static float kLampHour = 22f;
        [Tunable] public static int kLampBooks = 5;
        [Tunable] public static int kLampMasterpieces = 5;
        [Tunable] public static int kLampCelebrityLevel = 4;

        internal static int Amount(float[] range)
        {
            if (range == null || range.Length == 0) return 1;
            int least = Math.Max(1, (int)range[0]);
            int most = range.Length > 1 ? Math.Max(least, (int)range[1]) : least;
            return RandomUtil.GetInt(least, most);
        }

        internal static int EnchantmentPrice(int tier)
        {
            float[] prices = kEnchantmentPrices;
            if (prices == null || prices.Length == 0) return 0;
            return (int)prices[Math.Min(Math.Max(0, tier), prices.Length - 1)];
        }
    }

    #endregion

    #region Saved identity

    [Persistable]
    internal sealed class MysticRecord
    {
        internal ulong SimId;
        internal int LookVersion;
        internal List<MysticWare> Wares;
        internal List<ulong> AwaitingPlacement;
        internal long RefreshAt;
        internal List<ulong> LampHouseholds;
        internal int LampDay;
        internal ulong CrystalBall;
        internal BlindDate Date;
    }

    // Owns the one Mystic of each world: who she is and what she still has for sale.
    internal static class MysticRegistry
    {
        private const string Marker = "ArcanaMystic";
        private static readonly TraitNames[] Personality =
        {
            TraitNames.Friendly, TraitNames.Charismatic, TraitNames.Eccentric, TraitNames.GathererTrait, TraitNames.NightOwlTrait
        };

        [PersistableStatic] private static MysticRecord sRecord;

        internal static MysticRecord Record
        {
            get
            {
                if (sRecord == null) sRecord = WorldStateOwnership.Own("mystic", new MysticRecord());
                return sRecord;
            }
        }

        internal static void ReconcileWorld(bool transitioning) { WorldStateOwnership.Reconcile("mystic", ref sRecord, transitioning); }

        internal static void ClearSaved() { sRecord = null; }

        internal static bool IsMystic(SimDescription sim)
        {
            return sim != null && sRecord != null && sRecord.SimId != 0UL && sim.SimDescriptionId == sRecord.SimId;
        }

        private static bool Usable(SimDescription sim)
        {
            return sim != null && sim.IsValidDescription && sim.IsHuman && sim.IsFemale && !sim.IsDead && !sim.IsGhost
                && sim.Household != null && sim.Household == Household.NpcHousehold;
        }

        private static List<SimDescription> All()
        {
            List<SimDescription> found = new List<SimDescription>();
            if (Household.NpcHousehold == null) return found;
            foreach (SimDescription sim in Household.NpcHousehold.AllSimDescriptions)
                if (sim != null && (IsMystic(sim) || sim.BioUnlocalized == Marker)) found.Add(sim);
            return found;
        }

        private static SimDescription Recorded
        {
            get { return All().Find(delegate(SimDescription sim) { return IsMystic(sim) && !sim.IsDead && !sim.IsGhost; }); }
        }

        // A recorded Mystic who is alive but not ready yields nobody, so no one takes her place.
        internal static SimDescription Find()
        {
            SimDescription recorded = Recorded;
            if (recorded != null) return Usable(recorded) ? recorded : null;
            return All().Find(Usable);
        }

        internal static SimDescription Adopt()
        {
            SimDescription mystic = Find();
            if (mystic != null)
            {
                Record.SimId = mystic.SimDescriptionId;
                SetName(mystic);
            }
            return mystic;
        }

        internal static SimDescription Ensure()
        {
            if (Household.NpcHousehold == null) return null;
            SimDescription mystic = Find();
            if (mystic == null && Recorded != null) return null;
            if (mystic != null && Record.LookVersion == MysticAppearance.Version && MysticAppearance.IsDressed(mystic))
            {
                Settle(mystic);
                return mystic;
            }
            SimOutfit outfit = MysticAppearance.Build();
            bool own = outfit != null;
            if (!own)
            {
                if (mystic != null && MysticAppearance.IsDressed(mystic))
                {
                    Settle(mystic);
                    return mystic;
                }
                outfit = MysticAppearance.BuildSpare();
                if (outfit == null) return null;
            }
            if (mystic == null)
            {
                mystic = new SimDescription(outfit);
                mystic.HomeWorld = GameUtils.GetCurrentWorld();
                mystic.Bio = Marker;
                mystic.TraitManager.RemoveAllElements();
                foreach (TraitNames trait in Personality) mystic.TraitManager.AddElement(trait);
                Household.NpcHousehold.Add(mystic);
            }
            MysticAppearance.Dress(mystic, outfit);
            Record.SimId = mystic.SimDescriptionId;
            Record.LookVersion = own ? MysticAppearance.Version : 0;
            Settle(mystic);
            return mystic;
        }

        private static void SetName(SimDescription mystic)
        {
            mystic.FirstName = JournalText.Get("Arcana.Mystic.FirstName");
            mystic.LastName = JournalText.Get("Arcana.Mystic.LastName");
        }

        private static void Settle(SimDescription mystic)
        {
            SetName(mystic);
            mystic.IsNeverSelectable = true;
            mystic.AgingEnabled = false;
            mystic.Marryable = false;
            mystic.Contactable = false;
            mystic.CanBeKilledOnJob = false;
            mystic.CanStartFires = false;
            mystic.SetVirtualLot(null);
        }
    }

    #endregion

    #region Outfit

    // One fixed look, built only from named parts. Raise Version to dress existing Mystics again.
    internal static class MysticAppearance
    {
        internal const int Version = 2;
        private const uint CasPart = 0x034AEECB;

        private static readonly ResourceKey Hair = new ResourceKey(0xDD8D0C36D1E61535, CasPart, 0u);
        private static readonly ResourceKey Gown = new ResourceKey(0x72A1727329504BB8, CasPart, 0u);
        private static readonly ResourceKey Shoes = new ResourceKey(0xF1862DA26F2CFCD1, CasPart, 0u);
        private static readonly ResourceKey Jewelry = new ResourceKey(0x0198FB597C66E131, CasPart, 0u);

        private static readonly OutfitCategories[] Worn =
        {
            OutfitCategories.Everyday, OutfitCategories.Formalwear, OutfitCategories.Sleepwear, OutfitCategories.Swimwear,
            OutfitCategories.Athletic, OutfitCategories.Career, OutfitCategories.Outerwear
        };

        internal static SimOutfit Build() { return Compose(true); }

        internal static SimOutfit BuildSpare() { return Uniform(Compose(false)); }

        private static SimOutfit Compose(bool own)
        {
            using (SimBuilder builder = new SimBuilder())
            {
                builder.Age = CASAgeGenderFlags.Adult;
                builder.Gender = CASAgeGenderFlags.Female;
                builder.Species = CASAgeGenderFlags.Human;
                builder.TextureSize = 1024u;
                builder.UseCompression = true;
                builder.SkinTone = new ResourceKey(16764603368953075979UL, 55867754u, 0u);
                builder.SkinToneIndex = 0.4f;
                if (own && !(Wear(builder, Gown) && Wear(builder, Hair) && Wear(builder, Shoes) && Wear(builder, Jewelry))) return null;

                SimDescriptionCore colors = new SimDescriptionCore();
                colors.HomeWorld = WorldName.Undefined;
                Color brown = new Color(97, 56, 23);
                colors.ActiveHairColors = new Color[] { brown, new Color(48, 38, 28), new Color(120, 74, 43), new Color(74, 48, 30) };
                colors.ActiveEyebrowColor = brown;
                OutfitUtils.AddMissingParts(builder, OutfitCategories.Everyday, false, colors, false);
                OutfitUtils.SetAutomaticModifiers(builder);
                SimOutfit outfit = new SimOutfit(builder.CacheOutfit(own ? "ArcanaMystic" : "ArcanaMysticPlain"));
                return outfit.IsValid ? outfit : null;
            }
        }

        private static bool Wear(SimBuilder builder, ResourceKey key)
        {
            CASPart part = new CASPart(key);
            return part.Key.InstanceId == key.InstanceId && OutfitUtils.AddPartAndPreset(builder, part, 0u);
        }

        private static SimOutfit Uniform(SimOutfit plain)
        {
            SimOutfit uniform, dressed;
            if (plain == null) return null;
            using (SimBuilder builder = new SimBuilder())
                return OutfitUtils.TryGenerateSimOutfit("career_mystic1_female", ProductVersion.EP7, out uniform)
                    && OutfitUtils.TryApplyUniformToOutfit(plain, uniform, new SimDescriptionCore(), "ArcanaMysticUniform", out dressed, builder)
                    ? dressed : plain;
        }

        internal static void Dress(SimDescription mystic, SimOutfit outfit)
        {
            foreach (OutfitCategories category in Worn)
            {
                mystic.RemoveOutfits(category, false, false);
                mystic.AddOutfit(outfit, category, true);
            }
            mystic.UpdateFromOutfit(OutfitCategories.Everyday);
        }

        internal static bool IsDressed(SimDescription mystic)
        {
            foreach (OutfitCategories category in Worn)
            {
                SimOutfit outfit = mystic.GetOutfitCount(category) == 1 ? mystic.GetOutfit(category, 0) : null;
                if (outfit == null || !outfit.IsValid) return false;
            }
            return true;
        }
    }

    #endregion

    #region Call Services

    // Adds one row to the native Call for Services list and passes everything else to the model it replaced.
    public sealed class MysticServicesModel : ServicesModel, IServicesModel
    {
        private const int RowId = 0x4D595354;
        internal readonly IServicesModel Native;

        internal MysticServicesModel(IServicesModel native) { Native = native; }

        private void Share()
        {
            ServicesModel native = Native as ServicesModel;
            if (native == null) return;
            native.Lot = Lot;
            native.SimGuid = SimGuid;
        }

        List<ServiceInfo> IServicesModel.GetServices()
        {
            Share();
            List<ServiceInfo> rows = Native.GetServices();
            if (Offered && !rows.Exists(delegate(ServiceInfo row) { return row.mServiceType == RowId; })) rows.Add(Row());
            return rows;
        }

        private bool Offered
        {
            get { return MysticVisits.Available && Lot != null && !Lot.IsWorldLot && Lot.Household != null && Lot.Household == Household.ActiveHousehold; }
        }

        private ServiceInfo Row()
        {
            bool busy = MysticVisits.Busy;
            ServiceInfo row = new ServiceInfo();
            row.mName = JournalText.Get("Arcana.Mystic.Service");
            row.mServiceType = RowId;
            row.mRequestedTns = busy ? BusyMessage() : JournalText.Get("Arcana.Mystic.Called");
            row.mCancelledTns = row.mAlreadyActiveToolTip = row.mActiveButMissingRequirementToolTip = string.Empty;
            row.mPrice = busy ? 0 : Math.Max(0, MysticTuning.kServiceFee);
            return row;
        }

        private string BusyMessage()
        {
            MysticSituation visit = MysticVisits.Current;
            if (visit == null) return JournalText.Get("Arcana.Mystic.Traveling");
            if (visit.Gift) return JournalText.Get("Arcana.Mystic.HeadingHome");
            if (visit.Lot != Lot) return JournalText.Get("Arcana.Mystic.VisitingElsewhere");
            if (visit.Phase == MysticPhase.Visiting) return JournalText.Get("Arcana.Mystic.AlreadyVisiting");
            if (visit.Phase == MysticPhase.Leaving) return JournalText.Get("Arcana.Mystic.HeadingHome");
            return JournalText.Get("Arcana.Mystic.Traveling");
        }

        bool IServicesModel.CanRequestServiceFromPhone(ServiceInfo row)
        {
            Share();
            return row.mServiceType == RowId ? Offered : Native.CanRequestServiceFromPhone(row);
        }

        bool IServicesModel.MakeServiceRequest(ServiceInfo row)
        {
            Share();
            if (row.mServiceType != RowId) return Native.MakeServiceRequest(row);
            return MysticVisits.Request(Lot, SimGuid);
        }
    }

    internal static class MysticPhone
    {
        private static readonly FieldInfo Model = typeof(Sims3.Gameplay.UI.Responder).GetField("mServicesModel", BindingFlags.Instance | BindingFlags.NonPublic);

        internal static void Install()
        {
            Sims3.Gameplay.UI.Responder responder = Sims3.UI.Responder.Instance as Sims3.Gameplay.UI.Responder;
            if (responder == null || Model == null) return;
            IServicesModel current = responder.ServicesModel;
            if (current is MysticServicesModel) return;
            Model.SetValue(responder, new MysticServicesModel(current));
        }

        internal static void Remove()
        {
            Sims3.Gameplay.UI.Responder responder = Sims3.UI.Responder.Instance as Sims3.Gameplay.UI.Responder;
            if (responder == null || Model == null) return;
            MysticServicesModel ours = Model.GetValue(responder) as MysticServicesModel;
            if (ours != null) Model.SetValue(responder, ours.Native);
        }
    }

    #endregion

    #region Dispatch

    // A native Service without a ServiceType of its own, so the game never lists, schedules or saves it as one of EA's.
    [Persistable]
    public sealed class MysticService : Service
    {
        public override ServiceType ServiceType { get { return ServiceType.None; } }

        protected override ServiceTuning Tuning { get { return new ServiceTuning(1, MysticTuning.kServiceFee, false, false, true); } }

        public override bool NPCIsAutomaticallyGreeted(Sim sim) { return false; }

        public override string GetServiceTopic(Sim serviceSim) { return null; }

        protected override bool NeedsAssignment(Lot lot) { return false; }

        protected override bool ShouldSimBeRemovedFromService(SimDescription sim) { return false; }

        protected override void SetServiceNPCProperties(SimDescription simDescription) { }

        protected override void SetTraits(SimDescription simDescription) { }

        protected override ServiceSituation InternalCreateSituation(Lot assignedLot, Sim createdSim, int cost, ObjectGuid requestingSim)
        {
            return new MysticSituation(this, assignedLot, createdSim, cost);
        }

        internal bool Gift;

        internal bool Send(Lot lot, SimDescription mystic, ObjectGuid caller)
        {
            Sim sim = CreateSim(lot, mystic);
            if (sim == null) return false;
            sim.CanBeFired = true;
            if (CreateSituation(lot, sim, Cost(), caller) != null) return true;
            mystic.Service = null;
            sim.Destroy();
            return false;
        }
    }

    internal static class MysticVisits
    {
        [Persistable(false)] private static bool requested;

        internal static bool Available { get { return GameUtils.IsInstalled(ProductVersion.EP7) && Household.NpcHousehold != null; } }

        internal static MysticSituation Current
        {
            get
            {
                SimDescription mystic = MysticRegistry.Find();
                return mystic == null ? null : ServiceSituation.FindServiceSituationInvolving(mystic.CreatedSim) as MysticSituation;
            }
        }

        internal static bool Busy { get { return requested || Current != null; } }

        internal static bool Request(Lot lot, ObjectGuid caller)
        {
            if (!Available || Busy || lot == null || lot.IsWorldLot || lot.Household == null) return false;
            requested = true;
            JournalBootstrap.RunLater(delegate
            {
                try
                {
                    if (Current == null && !Begin(lot, caller, false)) Tell("Arcana.Mystic.Unavailable", null, lot);
                }
                finally { requested = false; }
            });
            return true;
        }

        internal static bool RequestGift(Lot lot)
        {
            if (!Available || Busy || lot == null || lot.IsWorldLot) return false;
            requested = true;
            JournalBootstrap.RunLater(delegate
            {
                try { if (Current == null && !Begin(lot, ObjectGuid.InvalidObjectGuid, true)) MysticLamp.Failed(lot); }
                finally { requested = false; }
            });
            return true;
        }

        private static bool Begin(Lot lot, ObjectGuid caller, bool gift)
        {
            SimDescription mystic = MysticRegistry.Ensure();
            if (mystic == null) return false;
            Sim stray = mystic.CreatedSim;
            if (stray != null && !stray.HasBeenDestroyed) stray.Destroy();
            for (int i = 0; i < 30 && mystic.CreatedSim != null; i++) Simulator.Sleep(0u);
            return mystic.CreatedSim == null && new MysticService { Gift = gift }.Send(lot, mystic, caller);
        }

        internal static void Tell(string key, Sim speaker, Lot lot) { Say(JournalText.Get(key), speaker, lot); }

        internal static void Say(string text, Sim speaker, Lot lot)
        {
            if (lot == null || lot.Household == null || lot.Household != Household.ActiveHousehold) return;
            StyledNotification.Show(new StyledNotification.Format(text, speaker == null ? ObjectGuid.InvalidObjectGuid : speaker.ObjectId,
                StyledNotification.NotificationStyle.kSimTalking));
        }

        internal static void Start()
        {
            requested = false;
            Sims3.Gameplay.Objects.Arcana.TarotDeck.RemoveProps();
            if (!Available) return;
            MysticPhone.Install();
            JournalBootstrap.RunLater(MysticStock.Unpack);
            MysticCrystalBall.Remove();
            MysticLamp.Start();
            BlindDate.Resume();
            SimDescription mystic = MysticRegistry.Adopt();
            Sim sim = mystic == null ? null : mystic.CreatedSim;
            if (sim == null || sim.HasBeenDestroyed) return;
            MysticSituation visit = Current;
            if (visit != null) JournalBootstrap.RunLater(visit.Resume);
            else
            {
                mystic.Service = null;
                sim.Destroy();
            }
        }

        internal static void Stop()
        {
            requested = false;
            MysticLamp.Stop();
            BlindDate.Pause();
            MysticShop.Close();
            MysticPhone.Remove();
            MysticMenu.Clear();
        }
    }

    #endregion

    #region Arrival, visit and departure

    public enum MysticPhase { Waiting, Arriving, Visiting, Leaving }

    // One visit: a wait off screen, the walk to the house, the visit, and the walk away.
    [Persistable]
    public sealed class MysticSituation : ServiceSituation
    {
        internal MysticPhase Phase;
        internal long Due;
        internal int Attempts;
        internal bool Gift, Delivered;
        private bool shown, farewell;

        public MysticSituation() { }

        public MysticSituation(Service service, Lot lot, Sim worker, int cost) : base(service, lot, worker, cost)
        {
            worker.AssignRole(this);
            worker.Autonomy.Motives.MaxEverything();
            worker.Autonomy.Motives.FreezeDecayEverythingExcept();
            worker.Autonomy.AllowedToRunMetaAutonomy = false;
            MysticService sender = service as MysticService;
            Gift = sender != null && sender.Gift;
            Due = SimClock.CurrentTicks + SimClock.ConvertToTicks(Gift ? 1f : Math.Max(1f, MysticTuning.kArrivalDelayMinutes), TimeUnit.Minutes);
            SetState(new MysticWaiting(this));
        }

        internal float HoursLeft
        {
            get { return Math.Max(1f / 60f, SimClock.ConvertFromTicks(Math.Max(0L, Due - SimClock.CurrentTicks), TimeUnit.Hours)); }
        }

        internal bool CanTrade { get { return Phase == MysticPhase.Visiting && !SituationExited; } }

        internal bool ShowForWalk()
        {
            if (shown) return true;
            if (Phase != MysticPhase.Arriving) return false;
            Vector3 start;
            if (!FindFootpath(Lot, out start)) return false;
            Worker.SetPosition(start);
            if (LotManager.GetLotAtPoint(Worker.Position) == Lot || (Worker.Position - start).LengthSqr() > 4f) return false;
            shown = true;
            Attempts = 0;
            MakeServiceSimVisible();
            if (!Gift) JournalBootstrap.TryRun(delegate { MysticMenu.Install(Worker); });
            return true;
        }

        internal static bool FindFootpath(Lot lot, out Vector3 point)
        {
            Vector3 door = lot.EntryPoint();
            point = Vector3.Invalid;
            if (door == Vector3.Invalid) return false;
            foreach (float radius in new float[] { 45f, 100f, 200f })
            {
                Vector3[] points;
                Quaternion[] orientations;
                if (!World.FindPlaceOnRoadOffScreen(null, door, FindPlaceOnRoadOption.FootpathOrSidewalk,
                    radius, out points, out orientations) || points == null) continue;
                foreach (Vector3 p in points)
                {
                    if (p == Vector3.Invalid || (p - door).LengthSqr() < 64f || LotManager.GetLotAtPoint(p) == lot) continue;
                    point = p;
                    return true;
                }
            }
            return false;
        }

        internal bool Shown { get { return shown; } }

        internal void Welcome()
        {
            if (Phase == MysticPhase.Visiting) return;
            Phase = MysticPhase.Visiting;
            Attempts = 0;
            Due = SimClock.CurrentTicks + SimClock.ConvertToTicks(Math.Max(0.25f, MysticTuning.kVisitHours), TimeUnit.Hours);
            if (Cost > 0 && Lot.Household != null) Lot.Household.ModifyFamilyFunds(-Math.Min(Cost, Lot.Household.FamilyFunds));
            AddRelationshipWithEverySimInHousehold();
            MysticVisits.Tell("Arcana.Mystic.Arrived", Worker, Lot);
        }

        internal void Leave()
        {
            if (Phase == MysticPhase.Leaving || SituationExited) return;
            bool visited = Phase == MysticPhase.Visiting;
            Phase = MysticPhase.Leaving;
            Attempts = 0;
            if (!farewell && !Gift)
            {
                farewell = true;
                MysticVisits.Tell(visited ? "Arcana.Mystic.Leaving" : "Arcana.Mystic.Unavailable", Worker, Lot);
            }
            if (!shown) { Exit(); return; }
            SetState(new MysticLeaving(this));
        }

        internal void LeaveQuietly()
        {
            farewell = true;
            Leave();
        }

        internal MysticWalk Approach() { return Gift ? (MysticWalk)new MysticGifting(this) : new MysticArriving(this); }

        // Rebuilds the current step after loading or a reset, so exactly one timer or walk drives it.
        internal void Resume()
        {
            if (SituationExited || Worker == null || Worker.HasBeenDestroyed || Lot == null) return;
            Worker.CanBeFired = true;
            if (shown && !Gift) JournalBootstrap.TryRun(delegate { MysticMenu.Install(Worker); });
            switch (Phase)
            {
                case MysticPhase.Waiting: SetState(new MysticWaiting(this)); break;
                case MysticPhase.Arriving: SetState(Approach()); break;
                case MysticPhase.Visiting: SetState(new MysticVisiting(this)); break;
                default: SetState(new MysticLeaving(this)); break;
            }
        }

        public override void OnReset(Sim sim)
        {
            base.OnReset(sim);
            if (sim == Worker) JournalBootstrap.RunLater(Resume);
        }

        public override void SetToLeave() { Leave(); }
        public override void SetToFire(Sim serviceSim, Sim firer) { Leave(); }
        public override void SetToSocializing() { IsSocializing = false; }
        public override void EndService() { Exit(); }
    }

    [Persistable]
    public sealed class MysticWaiting : ChildSituation<MysticSituation>
    {
        private AlarmHandle alarm = AlarmHandle.kInvalidHandle;

        private MysticWaiting() { }
        public MysticWaiting(MysticSituation parent) : base(parent) { }

        public override void Init(MysticSituation parent)
        {
            alarm = AlarmManager.AddAlarm(parent.HoursLeft, TimeUnit.Hours, SetOff, "Arcana Mystic sets off", AlarmType.DeleteOnReset, parent.Worker);
        }

        private void SetOff()
        {
            Parent.Phase = MysticPhase.Arriving;
            Parent.SetState(Parent.Approach());
        }

        protected override void CleanUp()
        {
            AlarmManager.RemoveAlarm(alarm);
            base.CleanUp();
        }
    }

    // Walks with a limited number of tries. An alarm watches each one, because the game can drop a push without calling back.
    [Persistable]
    public abstract class MysticWalk : ChildSituation<MysticSituation>
    {
        private AlarmHandle retry = AlarmHandle.kInvalidHandle;

        private Vector3 lastPosition;
        private int stillChecks;

        protected MysticWalk() { }
        protected MysticWalk(MysticSituation parent) : base(parent) { }

        protected abstract InteractionDefinition Walk { get; }
        protected virtual Type Step { get { return typeof(MysticWalkIn); } }
        protected abstract void Done();
        protected abstract void GiveUp();

        public override void Init(MysticSituation parent)
        {
            Try();
        }

        private void Try()
        {
            if (SituationExited || Parent.SituationExited || Parent.Worker == null || Parent.Worker.HasBeenDestroyed) return;
            if (!Parent.ShowForWalk()) { OnFailed(Parent.Worker, 0f); return; }
            if (Parent.Phase == MysticPhase.Arriving)
            {
                if (AtDoor()) { Done(); return; }
                lastPosition = Parent.Worker.Position;
                stillChecks = 0;
                Watch();
                if (Parent.Worker.InteractionQueue.HasInteractionOfType(Step)) return;
            }
            ForceSituationSpecificInteraction(Lot, Parent.Worker, Walk, null, OnDone, OnFailed);
        }

        protected virtual bool AtDoor()
        {
            return Parent.Shown && Parent.Worker.LotCurrent == Lot
                && (VisitSituation.HasVisitorRungDoorbell(Parent.Worker) || Parent.Worker.IsGreetedOnLot(Lot));
        }

        private void Watch()
        {
            AlarmManager.RemoveAlarm(retry);
            retry = AlarmManager.AddAlarm(5f, TimeUnit.Minutes, CheckArrival, "Arcana Mystic arrival check",
                AlarmType.DeleteOnReset, Parent.Worker);
        }

        private void CheckArrival()
        {
            retry = AlarmHandle.kInvalidHandle;
            if (SituationExited || Parent.SituationExited || Parent.Phase != MysticPhase.Arriving
                || Parent.Worker == null || Parent.Worker.HasBeenDestroyed) return;
            Sim worker = Parent.Worker;
            if (AtDoor()) { Done(); return; }
            if (worker.InteractionQueue.HasInteractionOfType(Step))
            {
                if ((worker.Position - lastPosition).LengthSqr() > 0.25f) stillChecks = 0;
                else stillChecks++;
                lastPosition = worker.Position;
                if (stillChecks < 3) { Watch(); return; }

                ClearSituationSpecificInteractions();
                foreach (InteractionInstance entry in worker.InteractionQueue.InteractionList)
                {
                    if (entry.GetType() != Step || entry.Target != Lot) continue;
                    worker.InteractionQueue.CancelInteraction(entry.Id, ExitReason.RouteFailed);
                    break;
                }
            }
            OnFailed(worker, 0f);
        }

        private void OnDone(Sim sim, float x) { if (!SituationExited) Done(); }

        private void OnFailed(Sim sim, float x)
        {
            if (SituationExited || Parent.SituationExited || Parent.Worker.HasBeenDestroyed) return;
            if (++Parent.Attempts >= Math.Max(1, MysticTuning.kRouteAttempts)) GiveUp();
            else
            {
                AlarmManager.RemoveAlarm(retry);
                retry = AlarmManager.AddAlarm(2f, TimeUnit.Minutes, Try, "Arcana Mystic tries another way", AlarmType.DeleteOnReset, Parent.Worker);
            }
        }

        protected override void CleanUp()
        {
            AlarmManager.RemoveAlarm(retry);
            base.CleanUp();
        }
    }

    [Persistable]
    public sealed class MysticArriving : MysticWalk
    {
        private MysticArriving() { }
        public MysticArriving(MysticSituation parent) : base(parent) { }

        protected override InteractionDefinition Walk { get { return MysticWalkIn.Singleton; } }

        protected override void Done()
        {
            Parent.Welcome();
            Parent.SetState(new MysticVisiting(Parent));
        }

        protected override void GiveUp()
        {
            if (AtDoor()) Done();
            else Parent.Leave();
        }
    }

    [Persistable]
    public sealed class MysticVisiting : ChildSituation<MysticSituation>
    {
        private AlarmHandle alarm = AlarmHandle.kInvalidHandle;

        private MysticVisiting() { }
        public MysticVisiting(MysticSituation parent) : base(parent) { }

        public override void Init(MysticSituation parent) { Wait(); }

        private void Wait()
        {
            AlarmManager.RemoveAlarm(alarm);
            alarm = AlarmManager.AddAlarm(Parent.HoursLeft, TimeUnit.Hours, TimeUp, "Arcana Mystic visit ends", AlarmType.DeleteOnReset, Parent.Worker);
        }

        private void TimeUp()
        {
            if (MysticShop.IsServing(Parent.Worker)) Extend(0.25f);
            else Parent.Leave();
        }

        private void Extend(float hours)
        {
            long wanted = SimClock.CurrentTicks + SimClock.ConvertToTicks(hours, TimeUnit.Hours);
            if (Parent.Due >= wanted) return;
            Parent.Due = wanted;
            Wait();
        }

        public override void OnSocializedWith(Sim sim) { Extend(Math.Max(0f, MysticTuning.kExtraHoursAfterSocializing)); }

        protected override void CleanUp()
        {
            AlarmManager.RemoveAlarm(alarm);
            base.CleanUp();
        }
    }

    [Persistable]
    public sealed class MysticLeaving : MysticWalk
    {
        private MysticLeaving() { }
        public MysticLeaving(MysticSituation parent) : base(parent) { }

        protected override InteractionDefinition Walk { get { return MysticWalkOut.Singleton; } }

        public override void Init(MysticSituation parent)
        {
            CancelAutonomousInteractions(parent.Worker);
            base.Init(parent);
        }

        protected override void Done() { Parent.Exit(); }
        protected override void GiveUp() { Parent.Exit(); }
    }

    [Persistable]
    public class MysticWalkIn : VisitLot
    {
        public new static readonly InteractionDefinition Singleton = new Definition();

        protected override bool Run()
        {
            IgnoreOutdoorHosts = true;
            bool walking = Actor.RequestWalkStyle(Sim.WalkStyle.ForceWalk);
            try
            {
                if (!Target.HasVirtualResidentialSlots && Target.FindCallbox() == null)
                {
                    Door front = Target.FindFrontDoor();
                    if (front == null) return false;
                    if (Actor.LotCurrent != Target)
                    {
                        Route route = null;
                        Door reached = null;
                        Dictionary<Route.RouteOption, bool> options = new Dictionary<Route.RouteOption, bool>();
                        options[Route.RouteOption.EnablePlanningAsCar] = false;
                        bool approached = Target.RouteToDoor(front, Actor, Sim.MinDistanceFromDoorWhenVisiting + 1f,
                            Sim.MaxDistanceFromDoorWhenVisiting + 2f, ref reached, true, ref route, true, true, options, float.MaxValue);
                        if (Actor.HasExitReason(ExitReason.Canceled)) return false;
                        if (!approached) Actor.RemoveExitReason(ExitReason.RouteFailed);
                    }
                }
                bool completed = base.Run();
                return completed || (Actor.LotCurrent == Target && VisitSituation.HasVisitorRungDoorbell(Actor));
            }
            finally { if (walking) Actor.UnrequestWalkStyle(Sim.WalkStyle.ForceWalk); }
        }

        [Persistable, DoesntRequireTuning]
        public new sealed class Definition : VisitLot.Definition, IUsableDuringFire
        {
            protected override InteractionInstance CreateInstance(ref InteractionInstanceParameters parameters)
            {
                MysticWalkIn visit = new MysticWalkIn();
                visit.Init(ref parameters);
                return visit;
            }

            protected override string GetInteractionName(Sim actor, Lot target, InteractionObjectPair pair) { return JournalText.Get("Arcana.Mystic.WalkIn"); }
            protected override bool Test(Sim actor, Lot target, bool autonomous, ref GreyedOutTooltipCallback tooltip)
            {
                return actor.Service is MysticService && target != null && target.Household != null;
            }
        }
    }

    [Persistable]
    public sealed class MysticWalkOut : Interaction<Sim, Lot>, IPreventSocialization
    {
        public static readonly InteractionDefinition Singleton = new Definition();

        protected override bool Run()
        {
            MysticSituation visit = Actor.GetSituationOfType<MysticSituation>();
            if (visit != null && visit.Gift) RequestWalkStyle(Sim.WalkStyle.Run);
            Vector3 footpath;
            if (MysticSituation.FindFootpath(Target, out footpath) && WalkTo(footpath)) return true;
            if (Actor.HasExitReason(ExitReason.Canceled)) return false;
            uint hint = 0u;
            Vector3 outside = Vector3.Invalid;
            return LotManager.FindPlaceOutsideLot(Target, ref hint, ref outside) && WalkTo(outside);
        }

        private bool WalkTo(Vector3 point)
        {
            Route route = Actor.CreateRoute();
            route.SetOption(Route.RouteOption.EnablePlanningAsCar, false);
            route.DoRouteFail = false;
            return route.PlanToPointRadialRange(point, 0f, 4f).Succeeded() && Actor.DoRoute(route);
        }

        public bool SocializationAllowed(Sim simA, Sim simB) { return false; }

        public string GreyedOutTooltipText(Sim simA, Sim simB) { return JournalText.Get("Arcana.Mystic.OnHerWay"); }

        [Persistable, DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, Lot, MysticWalkOut>, IUsableDuringFire
        {
            protected override string GetInteractionName(Sim actor, Lot target, InteractionObjectPair pair) { return JournalText.Get("Arcana.Mystic.WalkOut"); }
            protected override bool Test(Sim actor, Lot target, bool autonomous, ref GreyedOutTooltipCallback tooltip) { return true; }
        }
    }

    #endregion

    #region Social interactions

    internal static class MysticMenu
    {
        private static readonly string[] Friendly =
        {
            "Chat", "Ask About Day", "Gossip", "Share Interests", "Tell Dramatic Story", "Talk About Great Outdoors", "Friendly Hug"
        };
        private const string Dismiss = "Dismiss";
        private static List<InteractionDefinition> definitions;

        internal static string[] Path { get { return new[] { JournalText.Get("Arcana.Mystic.Menu") }; } }

        private static List<InteractionDefinition> Definitions
        {
            get
            {
                if (definitions != null) return definitions;
                List<InteractionDefinition> built = new List<InteractionDefinition>();
                built.Add(PurchaseMagicalGoods.Singleton);
                built.Add(AskForBlindDate.Singleton);
                built.Add(AskForFortune.Singleton);
                Add(built, Dismiss, new string[0]);
                string[] path = { CommodityData.Get(CommodityTypes.Friendly).GetChangeToneText() };
                foreach (string social in Friendly) Add(built, social, path);
                return definitions = built;
            }
        }

        private static void Add(List<InteractionDefinition> built, string social, string[] path)
        {
            if (ActionData.Get(social) == null) return;
            SocialInteractionA.Definition definition = new SocialInteractionA.Definition(social, path, null, false);
            definition.DisallowInteractionNameCaching = true;
            built.Add(definition);
        }

        internal static void Install(Sim mystic)
        {
            if (mystic == null || mystic.HasBeenDestroyed) return;
            MysticSocialTests.Install();
            Remove(mystic);
            foreach (InteractionDefinition definition in Definitions) mystic.AddInteraction(definition, true);
        }

        private static void Remove(Sim mystic)
        {
            if (mystic.Interactions != null)
                mystic.Interactions.RemoveAll(delegate(InteractionObjectPair pair)
                {
                    return pair != null && Owns(pair.InteractionDefinition);
                });
        }

        private static bool Owns(InteractionDefinition definition)
        {
            SocialInteractionA.Definition social = definition as SocialInteractionA.Definition;
            return definition is PurchaseMagicalGoods.Definition || definition is AskForBlindDate.Definition || definition is AskForFortune.Definition
                || social != null && social.DisallowInteractionNameCaching && (social.ActionKey == Dismiss || Array.IndexOf(Friendly, social.ActionKey) >= 0);
        }

        internal static void Clear() { definitions = null; MysticSocialTests.Restore(); }
    }

    // Keeps the game's own vampire, werewolf and zombie socials away from her and leaves other mods' tests alone.
    internal static class MysticSocialTests
    {
        [Persistable(false)] private static readonly FieldInfo Test = typeof(ActionData).GetField("ProceduralTest");
        [Persistable(false)] private static readonly Dictionary<ActionData, MethodInfo> Originals = new Dictionary<ActionData, MethodInfo>();

        internal static void Install()
        {
            if (Test == null || Originals.Count != 0) return;
            foreach (string key in ActionData.AllActions)
            {
                ActionData action = ActionData.Get(key);
                MethodInfo original = action == null ? null : action.ProceduralTest;
                if (original == null || original.DeclaringType != typeof(SocialTest)) continue;
                MethodInfo guard = typeof(MysticSocialTests).GetMethod(original.Name, BindingFlags.Public | BindingFlags.Static);
                if (guard == null) continue;
                try { Test.SetValue(action, guard); }
                catch (FieldAccessException error) { JournalBootstrap.Report(error); return; }
                Originals.Add(action, original);
            }
        }

        internal static void Restore()
        {
            foreach (KeyValuePair<ActionData, MethodInfo> entry in Originals)
            {
                MethodInfo current = entry.Key.ProceduralTest;
                if (current != null && current.DeclaringType == typeof(MysticSocialTests))
                    Test.SetValue(entry.Key, entry.Value);
            }
            Originals.Clear();
        }

        private static bool Protected(Sim sim)
        {
            return sim != null && (sim.Service is MysticService || MysticRegistry.IsMystic(sim.SimDescription));
        }

        public static bool TestVampireDrink(Sim actor, Sim target, ActiveTopic topic, bool autonomous, ref GreyedOutTooltipCallback tooltip)
        {
            return !Protected(target) && SocialTest.TestVampireDrink(actor, target, topic, autonomous, ref tooltip);
        }

        public static bool TestVampireOfferToTurn(Sim actor, Sim target, ActiveTopic topic, bool autonomous, ref GreyedOutTooltipCallback tooltip)
        {
            return !Protected(target) && SocialTest.TestVampireOfferToTurn(actor, target, topic, autonomous, ref tooltip);
        }

        public static bool TestAskToTurn(Sim actor, Sim target, ActiveTopic topic, bool autonomous, ref GreyedOutTooltipCallback tooltip)
        {
            return !Protected(actor) && SocialTest.TestAskToTurn(actor, target, topic, autonomous, ref tooltip);
        }

        public static bool TestSimIsAWerewolfAndCanBite(Sim actor, Sim target, ActiveTopic topic, bool autonomous, ref GreyedOutTooltipCallback tooltip)
        {
            return !Protected(target) && SocialTest.TestSimIsAWerewolfAndCanBite(actor, target, topic, autonomous, ref tooltip);
        }

        public static bool TestSimAskingForWerewolfCurse(Sim actor, Sim target, ActiveTopic topic, bool autonomous, ref GreyedOutTooltipCallback tooltip)
        {
            return !Protected(actor) && SocialTest.TestSimAskingForWerewolfCurse(actor, target, topic, autonomous, ref tooltip);
        }

        public static bool TestIsActorZombifiedAndIsTargetEdible(Sim actor, Sim target, ActiveTopic topic, bool autonomous, ref GreyedOutTooltipCallback tooltip)
        {
            return !Protected(target) && SocialTest.TestIsActorZombifiedAndIsTargetEdible(actor, target, topic, autonomous, ref tooltip);
        }
    }

    #endregion
}
