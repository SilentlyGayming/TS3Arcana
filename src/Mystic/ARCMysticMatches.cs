namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::Sims3.Gameplay.ActorSystems;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.CAS;
    using global::Sims3.Gameplay.ChildAndTeenUpdates;
    using global::Sims3.Gameplay.Core;
    using global::Sims3.Gameplay.Interactions;
    using global::Sims3.Gameplay.Interfaces;
    using global::Sims3.Gameplay.Objects.Electronics;
    using global::Sims3.Gameplay.Situations;
    using global::Sims3.Gameplay.Skills;
    using global::Sims3.Gameplay.Socializing;
    using global::Sims3.Gameplay.Utilities;
    using global::Sims3.SimIFace;
    using global::Sims3.SimIFace.CAS;
    using global::Sims3.UI;

    #region Choosing a match

    internal sealed class MysticMatch
    {
        internal readonly Sim Sim;
        internal readonly float Score, Rank;

        internal MysticMatch(Sim sim, float score, float rank)
        {
            Sim = sim;
            Score = score;
            Rank = rank;
        }
    }

    internal static class MysticMatchmaker
    {
        internal const int Tiers = 5;
        private static readonly TraitNames[] Awful = { TraitNames.Evil, TraitNames.MeanSpirited, TraitNames.Slob };

        // The game's own attraction tuning, which it keeps private.
        private static readonly float[] BaseRandomAttraction = Tuned<float[]>("kBaseRandomAttraction");
        private static readonly float TraitModifier = Tuned<float>("kTraitModifier");
        private static readonly float BonusForMatchingOccult = Tuned<float>("kBonusForMatchingOccult");
        private static readonly float MatchingSignsBonus = Tuned<float>("kMatchingSignsBonus");
        private static readonly float CareerBonusPerLevel = Tuned<float>("kCareerBonusPerLevel");
        private static readonly float SkillBonusPerLevel = Tuned<float>("kSkillBonusPerLevel");
        private static readonly float CelebrityBonusPerLevel = Tuned<float>("kCelebrityBonusPerLevel");
        private static readonly float PerBuffModifier = Tuned<float>("kPerBuffModifier");
        private static readonly BuffNames[] PositiveBuffList = Tuned<BuffNames[]>("kPositiveBuffList");
        private static readonly BuffNames[] NegativeBuffList = Tuned<BuffNames[]>("kNegativeBuffList");

        internal static int Tier(int fee)
        {
            int tier = 0;
            foreach (float least in MysticTuning.kBlindDateTiers) if (fee >= least) tier++;
            return Math.Min(tier, Tiers - 1);
        }

        internal static List<MysticMatch> Candidates(Sim caller, int tier, CASAgeGenderFlags wanted)
        {
            List<MysticMatch> found = new List<MysticMatch>();
            float appeal = Appeal(caller);
            foreach (Sim sim in Sims3.Gameplay.Queries.GetObjects<Sim>())
            {
                if (!Available(caller, sim, wanted)) continue;
                float score = Score(caller, sim, appeal);
                found.Add(new MysticMatch(sim, score, tier == 0 ? Dread(caller, sim) - score : score));
            }
            found.Sort(delegate(MysticMatch a, MysticMatch b) { return b.Rank.CompareTo(a.Rank); });
            return found;
        }

        private static bool Available(Sim caller, Sim sim, CASAgeGenderFlags wanted)
        {
            return sim != null && sim != caller && !sim.HasBeenDestroyed && sim.InWorld && !sim.IsSelectable && sim.LotCurrent != caller.LotCurrent
                && Eligible(caller.SimDescription, sim.SimDescription, wanted)
                && !sim.IsSleeping && !sim.IsAtWork && !sim.SimInRabbitHolePosture && !sim.SimRoutingComponent.IsInCarSequence()
                && !sim.InteractionQueue.HasInteractionOfPriorityOrAbove(new InteractionPriority(InteractionPriorityLevel.UserDirected))
                && sim.GetSituationOfType<Party>() == null && sim.GetSituationOfType<WeddingCeremony>() == null
                && sim.GetSituationOfType<GroupingSituation>() == null && !Punishment.IsSimGrounded(sim)
                && GroupingSituation.CanStartGroupingSituation(caller, sim);
        }

        // Residents only: service and role Sims stay at their posts, and visitors without a home have nowhere to return to.
        private static bool Eligible(SimDescription caller, SimDescription other, CASAgeGenderFlags wanted)
        {
            if (other == null || !other.IsValidDescription || !other.IsHuman || other.IsDead || other.IsGhost || other.IsEP11Bot
                || other.IsServicePerson || other.AssignedRole != null || other.Household == null || other.Household == caller.Household
                || other.LotHome == null || other.IsMummy || other.IsFrankenstein || other.IsImaginaryFriend || other.IsBonehilda
                || (other.Gender & wanted) == 0) return false;
            return other.Partner == null && !caller.IsBloodRelated(other) && caller.CanHaveRomanceWith(other) && other.CanHaveRomanceWith(caller)
                && (wanted == CASAgeGenderFlags.GenderMask ? caller.CheckAutonomousGenderPreference(other)
                    : other.CanAutonomouslyBeRomanticWithGender(caller.Gender) || other.NotOpposedToRomanceWithGender(caller.Gender));
        }

        // Relationship.CalculateAttractionScore() announces a couple as it scores them, so this applies the same tuning without touching a relationship.
        private static float Score(Sim caller, Sim other, float appeal)
        {
            Relationship known = Relationship.Get(caller, other, false);
            if (known != null && !float.IsInfinity(known.AttractionScore)) return known.AttractionScore;
            SimDescription a = caller.SimDescription, b = other.SimDescription;
            float score = RandomUtil.GetFloat(BaseRandomAttraction[0], BaseRandomAttraction[1]) + appeal + Appeal(other);
            foreach (Trait mine in caller.TraitManager.List)
                foreach (Trait theirs in other.TraitManager.List)
                {
                    if (mine.TraitGuid == theirs.TraitGuid) score += TraitModifier;
                    else if (TraitManager.DoTraitsConflict(mine.Guid, theirs.Guid)) score -= TraitModifier;
                }
            if ((caller.IsGhostOrHasGhostBuff && other.IsGhostOrHasGhostBuff) || (a.IsMummy && b.IsMummy) || (a.IsVampire && b.IsVampire))
                score += BonusForMatchingOccult;
            if (a.Zodiac == b.Zodiac) score += MatchingSignsBonus;
            return score;
        }

        private static float Dread(Sim caller, Sim other)
        {
            float dread = 0f;
            foreach (TraitNames awful in Awful) if (other.HasTrait(awful)) dread += MysticTuning.kBlindDateAwfulTrait;
            foreach (Trait mine in caller.TraitManager.List)
                foreach (Trait theirs in other.TraitManager.List)
                    if (mine.TraitGuid != theirs.TraitGuid && TraitManager.DoTraitsConflict(mine.Guid, theirs.Guid)) dread += MysticTuning.kBlindDateOppositeTrait;
            return dread;
        }

        private static float Appeal(Sim sim)
        {
            float appeal = sim.Occupation == null ? 0f : sim.Occupation.CareerLevel * CareerBonusPerLevel;
            foreach (Skill skill in sim.SkillManager.List) appeal += skill.SkillLevel * SkillBonusPerLevel;
            if (sim.CelebrityManager != null) appeal += sim.CelebrityManager.Level * CelebrityBonusPerLevel;
            for (int i = 2; i >= 0; i--)
            {
                if (sim.FamilyFunds < Relationship.kAttractedMoneyAmounts[i]) continue;
                appeal += Relationship.kAttractedMoneyBonuses[i];
                break;
            }
            if (sim.HasTrait(TraitNames.Attractive)) appeal += Relationship.kAttractionLifetimeRewardBonus;
            foreach (BuffNames good in PositiveBuffList) if (sim.BuffManager.HasElement(good)) appeal += PerBuffModifier;
            foreach (BuffNames bad in NegativeBuffList) if (sim.BuffManager.HasElement(bad)) appeal -= PerBuffModifier;
            return appeal;
        }

        private static T Tuned<T>(string name) { return (T)typeof(Relationship).GetField(name, NativeReflection.Static).GetValue(null); }

        internal static MysticMatch Draw(List<MysticMatch> matches, int tier)
        {
            if (matches.Count == 0) return null;
            int index;
            if (tier <= 0 || tier >= Tiers - 1) index = RandomUtil.GetInt(0, Math.Min(Math.Max(1, MysticTuning.kBlindDateBestChoices), matches.Count) - 1);
            else
            {
                float[] weights = new float[matches.Count];
                float[] strengths = MysticTuning.kBlindDatePreference;
                float strength = strengths.Length == 0 ? 0f : Math.Max(0f, strengths[Math.Min(tier, strengths.Length) - 1]);
                for (int i = 0; i < weights.Length; i++) weights[i] = (float)Math.Pow(1.0 - (double)i / weights.Length, strength);
                index = RandomUtil.GetWeightedIndex(weights);
            }
            MysticMatch match = matches[index];
            matches.RemoveAt(index);
            return match;
        }

        // The couple meets with the score they were matched by. If no date comes of it, they stay the strangers they were.
        internal static bool Begin(Sim caller, Sim date, float score)
        {
            Relationship known = Relationship.Get(caller, date, false);
            Relationship couple = known ?? Relationship.Get(caller.SimDescription, date.SimDescription, true, false);
            if (couple == null) return false;
            float before = couple.AttractionScore;
            if (float.IsInfinity(before)) couple.AttractionScore = score;
            if (GroupingSituation.StartGroupingSituation(caller, date, true) == null)
            {
                if (known == null) Relationship.RemoveRelationship(couple);
                else couple.AttractionScore = before;
                return false;
            }
            if (couple.AreAttracted && couple.AttractionNPCController == null) couple.AttractionNPCController = new AttractionNPCBehaviorController(couple);
            couple.MakeAcquaintances();
            return true;
        }
    }

    #endregion

    #region Fee window

    // The game's text entry window with a slider in place of the text box, so interface mods keep styling it.
    internal sealed class MysticFeeDialog : ModalDialog
    {
        private const string Donor = "StringInputDialog";
        private const int DonorExport = 4096;
        private const uint DonorPrompt = 1, DonorEntry = 2, DonorOkay = 3, DonorCancel = 4, DonorTitle = 5, DonorEntryBack = 6;
        private const float ExtraHeight = 68f;
        private static readonly CASAgeGenderFlags[] Choices = { CASAgeGenderFlags.GenderMask, CASAgeGenderFlags.Male, CASAgeGenderFlags.Female };

        private Layout layout;
        private readonly Slider slider;
        private readonly Text amount;
        private readonly int most;
        private readonly TabFaces faces;
        private CASAgeGenderFlags wanted = CASAgeGenderFlags.GenderMask;
        private int fee;

        internal static int Ask(int funds, out CASAgeGenderFlags wanted)
        {
            wanted = CASAgeGenderFlags.GenderMask;
            int most = Math.Min(funds, Math.Max(Least, MysticTuning.kBlindDateMostFee));
            if (most < Least || !EnableModalDialogs) return 0;
            try
            {
                using (MysticFeeDialog dialog = new MysticFeeDialog(most))
                {
                    dialog.StartModal();
                    wanted = dialog.wanted;
                    return dialog.fee;
                }
            }
            catch (InvalidOperationException error)
            {
                JournalBootstrap.Report(error);
                return 0;
            }
        }

        internal static int Least { get { return Math.Max(1, MysticTuning.kBlindDateLeastFee); } }

        private static int Step { get { return Math.Max(1, MysticTuning.kBlindDateFeeStep); } }

        private int Offered { get { return Math.Max(Least, Math.Min(most, slider.Value >= slider.MaxValue ? most : slider.Value * Step)); } }

        private MysticFeeDialog(int most) : base(Donor, DonorExport, true, PauseMode.PauseSimulator, null)
        {
            this.most = most;
            if (mModalDialogWindow == null) throw new InvalidOperationException("The text entry window is unavailable.");
            try
            {
                NativeLayouts.Require<Text>(mModalDialogWindow, DonorTitle).Caption = JournalText.Get("Arcana.Mystic.Date.Title");
                Text prompt = NativeLayouts.Require<Text>(mModalDialogWindow, DonorPrompt);
                foreach (uint id in new uint[] { DonorPrompt, DonorEntry, DonorEntryBack })
                {
                    WindowBase entry = mModalDialogWindow.GetChildByID(id, true);
                    if (entry != null) entry.Visible = false;
                }

                layout = UIManager.LoadLayoutAndAddToWindow(NativeLayouts.Key(NativeLayouts.BlindDateFee), prompt.Parent);
                Window panel = NativeLayouts.Root<Window>(layout, NativeLayouts.BlindDateFee);
                slider = NativeLayouts.Require<Slider>(panel, NativeLayouts.BlindDateSlider);
                amount = NativeLayouts.Require<Text>(panel, NativeLayouts.BlindDateAmount);
                NativeLayouts.Require<Text>(panel, NativeLayouts.BlindDatePrompt).Caption = JournalText.Get("Arcana.Mystic.Date.Prompt");
                string[] captions = { "Arcana.Mystic.Date.Either", "Arcana.Mystic.Date.Male", "Arcana.Mystic.Date.Female" };
                Button[] choices = new Button[captions.Length];
                for (int i = 0; i < choices.Length; i++)
                {
                    choices[i] = NativeLayouts.Require<Button>(panel, NativeLayouts.BlindDateFirstChoice + (uint)i);
                    choices[i].Caption = JournalText.Get(captions[i]);
                    choices[i].Visible = true;
                    choices[i].Click += OnChoose;
                }
                faces = new TabFaces(choices);
                faces.Show(0);
                Rect window = mModalDialogWindow.Area;
                window.Height += ExtraHeight;
                mModalDialogWindow.Area = window;
                mModalDialogWindow.CenterInParent();

                int first = (Least + Step - 1) / Step;
                slider.MaxValue = Math.Max(first + 1, (most + Step - 1) / Step);
                slider.MinValue = first;
                slider.Value = Math.Max(first, Math.Min(slider.MaxValue, MysticTuning.kBlindDateFirstFee / Step));
                slider.SliderValueChange += OnSlide;
                Describe();

                foreach (uint id in new uint[] { DonorOkay, DonorCancel })
                    NativeLayouts.Require<Button>(mModalDialogWindow, id).Click += OnPick;
                OkayID = DonorOkay;
                CancelID = DonorCancel;
                SelectedID = DonorEntry;
                mModalDialogWindow.CloseButtonPressed += OnClose;
            }
            catch
            {
                NativeUi.DisableDialogPause(this);
                Dispose();
                throw;
            }
        }

        private void OnSlide(WindowBase sender, UIValueChangedEventArgs args) { Describe(); }

        private void Describe() { amount.Caption = UIUtils.FormatMoney(Offered); }

        private void OnChoose(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            int choice = (int)(sender.ID - NativeLayouts.BlindDateFirstChoice);
            wanted = Choices[choice];
            faces.Show(choice);
        }

        private void OnPick(WindowBase sender, UIButtonClickEventArgs args)
        {
            args.Handled = true;
            EndDialog(sender.ID);
        }

        private void OnClose(WindowBase sender, UIDialogFinishedEventArgs args)
        {
            args.Handled = true;
            EndDialog(DonorCancel);
        }

        public override void OnTriggerControl(uint id) { OnTriggerOk(); }

        protected override bool OnEnd(uint id)
        {
            fee = id == DonorOkay ? Offered : 0;
            return true;
        }

        public override void Dispose()
        {
            base.Dispose();
            NativeLayouts.Release(layout, true);
            layout = null;
        }
    }

    #endregion

    #region Date on the way

    // Saved with the Mystic's record from her phone call until the couple meets, so a date still comes after a reload.
    [Persistable]
    internal sealed class BlindDate
    {
        [Persistable(false)] private static AlarmHandle alarm = AlarmHandle.kInvalidHandle;

        private Sim caller, date;
        private Lot lot;
        private CASAgeGenderFlags wanted;
        private int fee, tries;
        private float score;

        private BlindDate() { }

        private BlindDate(Sim caller, int fee, CASAgeGenderFlags wanted)
        {
            this.caller = caller;
            this.fee = fee;
            this.wanted = wanted;
            lot = caller.LotCurrent;
        }

        private static BlindDate Current
        {
            get { return MysticRegistry.Record.Date; }
            set { MysticRegistry.Record.Date = value; }
        }

        internal static bool Underway(Sim mystic) { return Current != null || mystic.InteractionQueue.HasInteractionOfType(typeof(CallForDate)); }

        internal static bool Occupied(Sim caller)
        {
            return caller.GetSituationOfType<GroupingSituation>() != null || GroupingSituation.DoesGroupingSituationExistForFamily(caller);
        }

        internal static bool Expects(Sim sim) { return Current != null && Current.date == sim; }

        private bool Home { get { return caller != null && !caller.HasBeenDestroyed && caller.LotCurrent == lot && !Occupied(caller); } }

        internal static void Arrange(Sim caller, int fee, CASAgeGenderFlags wanted)
        {
            caller.ModifyFunds(-fee);
            Current = new BlindDate(caller, fee, wanted);
            Current.Wait(MysticTuning.kBlindDateDelayMinutes);
        }

        internal static void Resume() { if (Current != null) Current.Wait(MysticTuning.kBlindDateDelayMinutes); }

        internal static void Pause() { MagicLifecycle.RemoveAlarm(ref alarm); }

        private void Wait(float minutes)
        {
            Pause();
            alarm = AlarmManager.Global.AddAlarm(Math.Max(1f, minutes), TimeUnit.Minutes, SendSomeone, "Arcana blind date sets off", AlarmType.NeverPersisted, null);
        }

        private void SendSomeone()
        {
            Sim last = date;
            date = null;
            if (last != null && !last.HasBeenDestroyed) last.InteractionQueue.CancelAllInteractionsByType(ArriveForDate.Singleton);
            if (!Home) { CallOff("Arcana.Mystic.Date.Missed"); return; }
            int tier = MysticMatchmaker.Tier(fee);
            List<MysticMatch> matches = MysticMatchmaker.Candidates(caller, tier, wanted);
            matches.RemoveAll(delegate(MysticMatch other) { return other.Sim == last; });
            MysticMatch match = tries++ < MysticTuning.kBlindDateTries ? MysticMatchmaker.Draw(matches, tier) : null;
            if (match == null) { CallOff("Arcana.Mystic.Date.Nobody"); return; }
            date = match.Sim;
            score = match.Score;
            bool coming = date.InteractionQueue.AddNext(ArriveForDate.Singleton.CreateInstance(lot, date, new InteractionPriority(InteractionPriorityLevel.UserDirected), false, false));
            Wait(coming ? MysticTuning.kBlindDateWaitMinutes : 1f);
        }

        internal static void Arrived(Sim sim, bool rang)
        {
            if (!Expects(sim)) return;
            if (rang) Current.Meet();
            else Current.Wait(1f);
        }

        private void Meet()
        {
            if (!Home || !MysticMatchmaker.Begin(caller, date, score)) { CallOff("Arcana.Mystic.Date.Missed"); return; }
            Finish();
            VisitSituation.Create(date, lot);
            VisitSituation.SetVisitToSocializing(date);
            MysticSituation visit = MysticVisits.Current;
            MysticVisits.Say(JournalText.Format("Arcana.Mystic.Date.Arrived", date.SimDescription.FirstName), visit == null ? null : visit.Worker, lot);
            if (visit != null && visit.CanTrade && !MysticShop.IsServing(visit.Worker)) visit.LeaveQuietly();
        }

        private void CallOff(string reason)
        {
            Finish();
            if (caller != null && !caller.HasBeenDestroyed) caller.ModifyFunds(fee);
            MysticVisits.Tell(reason, null, lot);
        }

        private void Finish()
        {
            Pause();
            Current = null;
        }
    }

    #endregion

    #region Ask for a Blind Date

    [Persistable]
    public sealed class AskForBlindDate : SocialInteraction
    {
        public static readonly InteractionDefinition Singleton = new Definition();

        protected override bool Run()
        {
            if (!PurchaseMagicalGoods.Trading(Target) || !SafeToSync()) return false;
            if (!BeginSocialInteraction(new SocialInteractionB.Definition(null, JournalText.Get("Arcana.Mystic.Date.Arranging"), false), true, false)) return false;
            StandardEntry();
            BeginCommodityUpdates();
            EnterStateMachine("social_askFor", "Enter", "x", "y");
            AnimateJoinSims("AskFor");
            CASAgeGenderFlags wanted = CASAgeGenderFlags.GenderMask;
            int fee = PurchaseMagicalGoods.Trading(Target) && !Actor.HasExitReason(ExitReason.Default) ? MysticFeeDialog.Ask(Actor.FamilyFunds, out wanted) : 0;
            AnimateJoinSims("Neutral");
            FinishLinkedInteraction(true);
            WaitForSyncComplete();
            bool asked = fee > 0 && Call(fee, wanted);
            EndCommodityUpdates(asked);
            StandardExit();
            return asked;
        }

        private bool Call(int fee, CASAgeGenderFlags wanted)
        {
            CallForDate call = CallForDate.Singleton.CreateInstance(Actor, Target, new InteractionPriority(InteractionPriorityLevel.UserDirected), false, false) as CallForDate;
            call.Fee = fee;
            call.Wanted = wanted;
            return Target.InteractionQueue.AddNext(call);
        }

        [Persistable, DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, Sim, AskForBlindDate>
        {
            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair pair) { return JournalText.Get("Arcana.Mystic.Date.Interaction"); }

            public override string[] GetPath(bool female) { return MysticMenu.Path; }

            protected override bool Test(Sim actor, Sim target, bool autonomous, ref GreyedOutTooltipCallback tooltip)
            {
                if (autonomous || actor == target || !actor.IsSelectable || !actor.IsHuman || !actor.SimDescription.TeenOrAbove || actor.SimDescription.IsEP11Bot
                    || Punishment.IsSimGrounded(actor) || !PurchaseMagicalGoods.Trading(target)) return false;
                string reason = actor.SimDescription.Partner != null ? "Arcana.Mystic.Date.Taken"
                    : BlindDate.Occupied(actor) ? "Arcana.Mystic.Date.Busy"
                    : BlindDate.Underway(target) ? "Arcana.Mystic.Date.Pending"
                    : actor.FamilyFunds < MysticFeeDialog.Least ? "Arcana.Mystic.NoMoney" : null;
                if (reason == null) return true;
                tooltip = delegate { return JournalText.Get(reason); };
                return false;
            }
        }
    }

    // The Mystic phones the match, with the game's own cell phone call.
    [Persistable]
    public sealed class CallForDate : Interaction<Sim, Sim>
    {
        internal static readonly InteractionDefinition Singleton = new Definition();
        [Persistable(false)] internal int Fee;
        [Persistable(false)] internal CASAgeGenderFlags Wanted;
        [Persistable(false)] private IGameObject handset;

        private bool Ready
        {
            get
            {
                return !Actor.HasExitReason(ExitReason.Default) && !Target.HasBeenDestroyed && Target.LotCurrent == Actor.LotCurrent
                    && Target.FamilyFunds >= Fee && !BlindDate.Occupied(Target);
            }
        }

        protected override bool Run()
        {
            if (!Ready) return false;
            StandardEntry(false);
            BeginCommodityUpdates();
            bool found = MysticMatchmaker.Candidates(Target, MysticMatchmaker.Tier(Fee), Wanted).Count > 0;
            PhoneCell phone = Actor.Inventory.Find<PhoneCell>();
            if (phone != null)
            {
                Actor.LookAtManager.DisableLookAts();
                mCurrentStateMachine = phone.GetStateMachine(Actor, Phone.SmcEntryType.PlaceCall, out handset);
                SetParameter("isPrankCall", false);
                foreach (string state in new string[] { "Pickup", "BeginConversation", found ? "TalkBriefly" : "ExpressDisappointment", "Exit" }) AnimateSim(state);
            }
            bool ready = Ready;
            if (ready && found) BlindDate.Arrange(Target, Fee, Wanted);
            if (ready) MysticVisits.Tell(found ? "Arcana.Mystic.Date.OnTheWay" : "Arcana.Mystic.Date.Nobody", Actor, Actor.LotCurrent);
            EndCommodityUpdates(ready && found);
            StandardExit(false);
            return ready && found;
        }

        public override void Cleanup()
        {
            if (handset != null)
            {
                handset.Destroy();
                handset = null;
            }
            if (Actor.LookAtManager != null) Actor.LookAtManager.EnableLookAts();
            base.Cleanup();
        }

        [Persistable, DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, Sim, CallForDate>
        {
            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair pair) { return JournalText.Get("Arcana.Mystic.Date.Arranging"); }

            protected override bool Test(Sim actor, Sim target, bool autonomous, ref GreyedOutTooltipCallback tooltip) { return !autonomous && actor != target; }
        }
    }

    // Brings the match to the footpath off screen, then up to the front door like any visitor.
    [Persistable]
    public sealed class ArriveForDate : MysticWalkIn
    {
        public new static readonly InteractionDefinition Singleton = new Definition();

        protected override bool Run()
        {
            if (!BlindDate.Expects(Actor)) return false;
            Vector3 start;
            if (MysticSituation.FindFootpath(Target, out start)) Terrain.Teleport(Actor, start, null, false, false, false, false, true);
            bool rang = base.Run();
            BlindDate.Arrived(Actor, rang);
            if (!rang) Sim.MakeSimGoHome(Actor, false);
            return rang;
        }

        [Persistable, DoesntRequireTuning]
        public new sealed class Definition : VisitLot.Definition
        {
            protected override InteractionInstance CreateInstance(ref InteractionInstanceParameters parameters)
            {
                ArriveForDate visit = new ArriveForDate();
                visit.Init(ref parameters);
                return visit;
            }

            protected override string GetInteractionName(Sim actor, Lot target, InteractionObjectPair pair) { return JournalText.Get("Arcana.Mystic.WalkIn"); }
            protected override bool Test(Sim actor, Lot target, bool autonomous, ref GreyedOutTooltipCallback tooltip) { return !autonomous && target.Household != null; }
        }
    }

    #endregion
}
