namespace Sims3.Gameplay.Objects.Arcana
{
    using global::System.Collections.Generic;
    using global::Arcana;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.Interactions;
    using global::Sims3.Gameplay.ObjectComponents;
    using global::Sims3.Gameplay.Objects.Decorations.Mimics;
    using global::Sims3.Gameplay.Socializing;
    using global::Sims3.Gameplay.Utilities;
    using global::Sims3.SimIFace;
    using global::Sims3.UI;

    [Persistable]
    public class TarotDeck : SculptureFloorModern
    {
        internal static readonly ResourceKey Key = new ResourceKey(0xC49B5C575065E063UL, 0x319E4F1D, 0x70000000);
        internal static readonly ResourceKey HeldKey = new ResourceKey(0x6FB4893365D3F29AUL, 0x319E4F1D, 0x70000000);
        private bool prop;

        internal static TarotDeck Make() { return GlobalFunctions.CreateObjectOutOfWorld(Key) as TarotDeck; }

        internal static ResourceKey CardKey(FortuneCard card) { return new ResourceKey(ResourceUtils.HashString64("Arcana.Object.TarotCard." + card), Key.TypeId, Key.GroupId); }

        // A copy, so an owned deck never leaves its inventory or table. A hand that is already in use still takes it, as the game does for a plumbob.
        internal static TarotDeck Hold(ResourceKey model, Sim reader, Slot hand)
        {
            TarotDeck held = GlobalFunctions.CreateObjectOutOfWorld(model) as TarotDeck;
            held.prop = true;
            held.RemoveAllInteractions();
            if (!held.ParentToSlot(reader, hand))
            {
                Slots.AttachToSlot(held.ObjectId, reader.ObjectId, (uint)hand, false);
                held.AddToWorld();
            }
            held.Show(false);
            return held;
        }

        internal void Show(bool visible) { SetHiddenFlags(visible ? HiddenFlags.Nothing : HiddenFlags.Everything); }

        internal void Discard()
        {
            UnParent();
            Destroy();
        }

        // For a game saved in the middle of a reading.
        internal static void RemoveProps()
        {
            bool interrupted = false;
            foreach (TarotDeck deck in Sims3.Gameplay.Queries.GetObjects<TarotDeck>())
            {
                if (deck.prop)
                {
                    interrupted = true;
                    deck.Discard();
                }
                else if (deck.InWorld && !deck.InUse) deck.SetHiddenFlags(HiddenFlags.Nothing);
            }
            if (!interrupted) return;
            foreach (Sim sim in Sims3.Gameplay.Queries.GetObjects<Sim>())
                if (sim.LookAtManager != null) sim.LookAtManager.EnableLookAts();
        }

        public override void OnStartup()
        {
            base.OnStartup();
            if (ItemComp == null) AddComponent<ItemComponent>(new object[] { ItemComponent.SimInventoryItem });
            RemoveAllInteractions();
            if (prop) return;
            Offer(ReadOwnFortune.Singleton);
            Offer(ReadFortuneFor.Singleton);
        }

        private void Offer(InteractionDefinition definition)
        {
            AddInteraction(definition);
            if (!EnchantObject.Has(ItemComp.InteractionsInventory, definition)) AddInventoryInteraction(definition);
        }

        public override bool IsLiveDraggingEnabled() { return !prop && !InUse; }

        public override bool CanBeSold() { return !prop && !InUse && base.CanBeSold(); }

        public override string GetLocalizedName() { return JournalText.Get("Arcana.Tarot.Name"); }

        public override string ToTooltipString() { return GetLocalizedName(); }

        public override Tooltip CreateTooltip(Vector2 mousePosition, WindowBase mousedOverWindow, ref Vector2 tooltipCoords)
        {
            base.CreateTooltip(mousePosition, mousedOverWindow, ref tooltipCoords);
            return new SimpleTextTooltip(GetLocalizedName());
        }

        internal bool Available(Sim reader)
        {
            if (!TarotReading.Suits(reader) || InUse && !IsActorUsingMe(reader)) return false;
            return InInventory ? reader.Inventory != null && reader.Inventory.Contains(this) : InWorld;
        }

        internal bool Reach(Sim reader) { return InInventory || reader.RouteToObjectRadius(this, 1f); }
    }

    [Persistable]
    public sealed class ReadOwnFortune : Interaction<Sim, TarotDeck>
    {
        public static readonly InteractionDefinition Singleton = new Definition();
        [Persistable(false)] private TarotReading reading;

        protected override bool Run()
        {
            if (!Target.Reach(Actor)) return false;
            reading = new TarotReading(Actor, Actor, Target, 0);
            if (!reading.Prepare()) return false;
            StandardEntry(false);
            BeginCommodityUpdates();
            bool told = reading.Perform(this);
            EndCommodityUpdates(told);
            StandardExit(false);
            return told;
        }

        public override void Cleanup()
        {
            if (reading != null) reading.Dispose();
            base.Cleanup();
        }

        [Persistable, DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, TarotDeck, ReadOwnFortune>
        {
            protected override string GetInteractionName(Sim actor, TarotDeck target, InteractionObjectPair pair) { return JournalText.Get("Arcana.Tarot.ReadOwn"); }

            protected override bool Test(Sim actor, TarotDeck target, bool autonomous, ref GreyedOutTooltipCallback tooltip)
            {
                return !autonomous && target.Available(actor) && TarotReading.Ready(actor, ref tooltip);
            }
        }
    }

    public sealed class ReadFortuneFor : Interaction<Sim, TarotDeck>
    {
        public static readonly InteractionDefinition Singleton = new Definition();

        protected override bool Run()
        {
            Sim seeker = GetSelectedObject() as Sim;
            return seeker != null && Target.Reach(Actor)
                && Actor.InteractionQueue.PushAsContinuation(new TellFortune.Definition(Target), seeker, false) != null;
        }

        [Persistable, DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, TarotDeck, ReadFortuneFor>
        {
            protected override string GetInteractionName(Sim actor, TarotDeck target, InteractionObjectPair pair) { return JournalText.Get("Arcana.Tarot.ReadFor"); }

            private static List<Sim> Seekers(Sim reader)
            {
                GreyedOutTooltipCallback unused = null;
                return reader.LotCurrent.GetSims(delegate(Sim sim) { return TellFortune.MayAsk(reader, sim, ref unused) && TarotReading.Ready(sim, ref unused); });
            }

            protected override bool Test(Sim actor, TarotDeck target, bool autonomous, ref GreyedOutTooltipCallback tooltip)
            {
                if (autonomous || !target.Available(actor)) return false;
                if (Seekers(actor).Count > 0) return true;
                tooltip = delegate { return JournalText.Get("Arcana.Tarot.Nobody"); };
                return false;
            }

            public override void PopulatePieMenuPicker(ref InteractionInstanceParameters parameters, out List<ObjectPicker.TabInfo> listObjs,
                out List<ObjectPicker.HeaderInfo> headers, out int NumSelectableRows)
            {
                NumSelectableRows = 1;
                PopulateSimPicker(ref parameters, out listObjs, out headers, Seekers(parameters.Actor as Sim), false);
            }
        }
    }

    // A free reading for another Sim, from the deck itself or from that Sim's Friendly and Special menus.
    [Persistable]
    public sealed class TellFortune : SocialInteraction
    {
        public static readonly InteractionDefinition Singleton = new Definition();
        [Persistable(false)] private TarotReading reading;

        internal static bool MayAsk(Sim reader, Sim seeker, ref GreyedOutTooltipCallback tooltip)
        {
            return reader != seeker && TarotReading.Suits(seeker) && !MysticRegistry.IsMystic(seeker.SimDescription)
                && InteractionDefinitionUtilities.IsPass(SocialInteractionA.Definition.CanSocializeWith(null, reader, seeker, false, ref tooltip));
        }

        protected override bool Run()
        {
            reading = new TarotReading(Actor, Target, ((Definition)InteractionDefinition).Deck, 0);
            if (!SafeToSync() || !reading.Prepare()
                || !BeginSocialInteraction(new SocialInteractionB.Definition(null, JournalText.Get("Arcana.Mystic.Fortune.Reading"), false), true, false)) return false;
            StandardEntry();
            BeginCommodityUpdates();
            Relationship relation = Relationship.Get(Actor, Target, true);
            bool told = relation.LTR.Liking > MysticTuning.kReadingLeastLiking ? reading.Perform(this) : Refuse();
            if (told) relation.LTR.UpdateLikingAndShowLikingVFX(MysticTuning.kReadingLiking, Actor, Target);
            FinishLinkedInteraction(true);
            WaitForSyncComplete();
            EndCommodityUpdates(told);
            StandardExit();
            return told;
        }

        private bool Refuse()
        {
            EnterStateMachine("privatereading", "Enter", "x", "y");
            AnimateJoinSims("reject");
            return false;
        }

        public override void Cleanup()
        {
            if (reading != null) reading.Dispose();
            base.Cleanup();
        }

        [Persistable, DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, Sim, TellFortune>
        {
            internal readonly TarotDeck Deck;
            private readonly string[] path;

            public Definition() { }

            internal Definition(TarotDeck deck, params string[] path)
            {
                Deck = deck;
                this.path = path;
            }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair pair) { return JournalText.Get("Arcana.Mystic.Fortune.Reading"); }

            public override string[] GetPath(bool female) { return path ?? base.GetPath(female); }

            protected override void AddInteractions(InteractionObjectPair pair, Sim actor, Sim target, List<InteractionObjectPair> results)
            {
                TarotDeck deck = actor.IsSelectable && actor.Inventory != null ? actor.Inventory.Find<TarotDeck>() : null;
                if (deck == null) return;
                results.Add(new InteractionObjectPair(new Definition(deck, CommodityData.Get(CommodityTypes.Friendly).GetChangeToneText()), target));
                results.Add(new InteractionObjectPair(new Definition(deck, Localization.LocalizeString("Gameplay/Socializing:Special"),
                    deck.GetLocalizedName() + Localization.Ellipsis), target));
            }

            protected override bool Test(Sim actor, Sim target, bool autonomous, ref GreyedOutTooltipCallback tooltip)
            {
                return !autonomous && Deck != null && Deck.Available(actor) && MayAsk(actor, target, ref tooltip) && TarotReading.Ready(target, ref tooltip);
            }
        }
    }
}

namespace Arcana
{
    using global::System;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Interactions;
    using global::Sims3.Gameplay.Objects.Arcana;
    using global::Sims3.SimIFace;
    using global::Sims3.UI;

    // Shared by the Mystic's paid reading, a reading for another Sim and a reading alone.
    internal sealed class TarotReading : IDisposable
    {
        private const string Graph = "arcana_tarot_reading";
        private const uint ShowsDeck = 0x7301, HidesDeck = 0x7302, ShowsCard = 0x7303, HidesCard = 0x7304;

        private readonly Sim reader, seeker;
        private readonly TarotDeck owned;
        private readonly int price;
        private InteractionInstance scene;
        private TarotDeck deck, drawn;
        private FortuneCard card;
        private bool used;

        internal TarotReading(Sim reader, Sim seeker, TarotDeck owned, int price)
        {
            this.reader = reader;
            this.seeker = seeker;
            this.owned = owned;
            this.price = price;
        }

        private bool Alone { get { return reader == seeker; } }

        private bool Interrupted { get { return scene.InstanceActor.HasExitReason(ExitReason.Default); } }

        internal static bool Suits(Sim sim) { return sim.IsHuman && sim.SimDescription.TeenOrAbove && !sim.IsEP11Bot; }

        internal static bool Ready(Sim seeker, ref GreyedOutTooltipCallback tooltip)
        {
            long wait = MysticFortunes.Wait(seeker);
            if (wait <= 0) return true;
            tooltip = delegate { return JournalText.Format("Arcana.Mystic.Fortune.Cooldown", MysticFortunes.WaitText(wait)); };
            return false;
        }

        internal bool Prepare()
        {
            if (MysticFortunes.Wait(seeker) > 0 || seeker.FamilyFunds < price || owned != null && !owned.Available(reader)) return false;
            if (owned != null)
            {
                owned.AddToUseList(reader);
                used = true;
            }
            return true;
        }

        // The hands must be empty before the other Sim's side of a social ends, or the game resets the reader.
        internal bool Perform(InteractionInstance interaction)
        {
            bool told = Read(interaction);
            Dispose();
            return told;
        }

        // Shuffles, turns the card and gives the fortune once it has been seen. Leaving earlier costs nothing.
        private bool Read(InteractionInstance interaction)
        {
            scene = interaction;
            card = MysticFortunes.Draw(seeker);
            deck = TarotDeck.Hold(TarotDeck.HeldKey, reader, Sim.ContainmentSlots.LeftHand);
            drawn = TarotDeck.Hold(TarotDeck.CardKey(card), reader, Sim.ContainmentSlots.RightHand);
            scene.AcquireStateMachine(Graph);
            scene.SetActor("x", reader);
            if (!Alone) scene.SetActor("y", seeker);
            scene.SetActor("arcanaTarotCard", drawn);
            foreach (uint cue in new uint[] { ShowsDeck, HidesDeck, ShowsCard, HidesCard }) scene.AddPersistentScriptEventHandler(cue, OnCue);
            LookAround(false);
            scene.EnterState("x", "Enter");
            if (!Alone) scene.EnterState("y", "Enter");
            string omen = MysticFortunes.IsIll(card) ? "Bad" : "";
            Animate("Shuffle", "ShuffleSelf");
            if (Interrupted) return false;
            Animate("Reveal" + omen, "Study" + omen);
            bool told = !Interrupted && Tell();
            Animate("PutAway" + omen, "PutAwaySelf" + omen);
            return told;
        }

        private void Animate(string together, string alone)
        {
            if (Alone) scene.AnimateSim(alone);
            else scene.AnimateJoinSims(together);
        }

        private bool Tell()
        {
            if (!MysticFortunes.Give(seeker, card)) return false;
            seeker.ModifyFunds(-price);
            string text = JournalText.Format("Arcana.Mystic.Fortune.Told", MysticFortunes.Name(card), MysticFortunes.Prediction(card));
            StyledNotification.Show(new StyledNotification.Format(text, reader.ObjectId, StyledNotification.NotificationStyle.kSimTalking));
            return true;
        }

        private void OnCue(StateMachineClient sender, IEvent cue)
        {
            if (deck == null) return;
            bool visible = cue.EventId == ShowsDeck || cue.EventId == ShowsCard;
            if (cue.EventId == ShowsCard || cue.EventId == HidesCard) drawn.Show(visible);
            else
            {
                deck.Show(visible);
                if (used && !owned.InInventory) owned.SetHiddenFlags(HiddenFlags.Model);
            }
        }

        private void LookAround(bool free)
        {
            foreach (Sim sim in new Sim[] { reader, seeker })
            {
                if (sim.LookAtManager == null) continue;
                if (free) sim.LookAtManager.EnableLookAts();
                else sim.LookAtManager.DisableLookAts();
            }
        }

        // The game cleans up an interaction however it ends, sometimes more than once.
        public void Dispose()
        {
            if (deck != null)
            {
                LookAround(true);
                deck.Discard();
                drawn.Discard();
                deck = drawn = null;
            }
            if (!used) return;
            used = false;
            if (!owned.InInventory) owned.SetHiddenFlags(HiddenFlags.Nothing);
            owned.RemoveFromUseList(reader);
        }
    }
}
