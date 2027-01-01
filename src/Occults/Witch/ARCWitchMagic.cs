namespace Arcana
{
    using global::System.Collections.Generic;
    using global::Sims3.Gameplay.ActorSystems;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.Core;
    using global::Sims3.Gameplay.Objects;
    using global::Sims3.Gameplay.Utilities;
    using global::Sims3.UI.Hud;

    internal static class HauntingEligibility
    {
        // Native CastSpell.Run searches the world, not only the caster's lot.
        internal static bool HasAvailableGhost()
        {
            foreach (Urnstone grave in Sims3.Gameplay.Queries.GetObjects<Urnstone>())
                if (grave.DeadSimsDescription != null && grave.MyGhost == null) return true;
            return false;
        }

        internal static string NoUrns(Sim actor)
        {
            return Localization.LocalizeString(actor.IsFemale, "Gameplay/Excel/Notifications/Notifications:NoUrns");
        }
    }

    internal static class WitchBackfires
    {
        internal static bool TryIntercept(Sim caster, TargetSpell spell, CastingRules rules)
        {
            BuffInstance template;
            if (spell.Backfire == BuffNames.Undefined || !BuffManager.BuffDictionary.TryGetValue((ulong)spell.Backfire, out template) ||
                !Accepts(caster, template))
            {
                return false;
            }

            if (rules.Familiar && RandomUtil.RandomChance(CastingRules.FamiliarProtection))
            {
                return true;
            }
            if (rules.ScapegoatChance == 0f || caster.LotCurrent == null)
            {
                return false;
            }

            List<Sim> eligible = new List<Sim>();
            foreach (Sim sim in caster.LotCurrent.GetSims())
            {
                if (CastingContext.Nearby(caster, sim) && Accepts(sim, template) &&
                    !sim.BuffManager.HasElement(spell.Backfire))
                {
                    eligible.Add(sim);
                }
            }
            if (eligible.Count == 0 || !RandomUtil.RandomChance(rules.ScapegoatChance))
            {
                return false;
            }

            eligible.Sort(delegate(Sim first, Sim second)
            {
                return caster.GetDistanceToObjectSquared(first).CompareTo(caster.GetDistanceToObjectSquared(second));
            });
            foreach (Sim sim in eligible)
            {
                if (sim.BuffManager.AddElement(spell.Backfire, Origin.FromSpell))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool Accepts(Sim sim, BuffInstance template)
        {
            return sim.SimDescription.IsHuman && sim.SimDescription.TeenOrAbove &&
                !sim.SimDescription.IsDead && !sim.SimDescription.IsGhost &&
                sim.BuffManager != null && (sim.SimDescription.GetCASAGSAvailabilityFlags() & template.mBuff.AvailabilityFlags) != 0 &&
                template.mBuff.ShouldAdd(sim.BuffManager, MoodAxis.None, template.EffectValue);
        }
    }

    internal sealed class WitchProfile : CasterProfile
    {
        internal const float NoviceCapacity = 50f;
        internal const float MasterFizzleDuration = 0.80f;
        internal const float ApprenticeDiscount = 0.05f;
        internal const float HighWitchDiscount = 0.05f;

        internal override bool Innate { get { return false; } }
        internal override float BaseAccuracy { get { return 50f; } }
        internal override int HighestLearnableTier { get { return CastingRules.Legendary - 1; } }
        internal override float Capacity(Rank rank) { return NoviceCapacity + 25f * (int)rank; }
        internal override float RankRegeneration(Rank rank) { return rank >= Rank.HighWitch ? 1.15f : rank >= Rank.Adept ? 1.10f : 1f; }
        internal override float FizzleDuration(Rank rank) { return rank >= Rank.Master ? MasterFizzleDuration : 1f; }
        internal override float EarlyTierDiscount(Rank rank) { return rank >= Rank.Apprentice ? ApprenticeDiscount : 0f; }
        internal override float RankDiscount(Rank rank) { return rank == Rank.HighWitch ? HighWitchDiscount : 0f; }
    }

    internal sealed class WitchJournal : SPJournalOccult
    {
        internal WitchJournal() : base(OccultTypes.Witch)
        {
            Attributes = new[]
            {
                new JournalAttribute(CasterAttributes.RegenerationKey, ReadRegeneration, true),
                new JournalAttribute(CasterAttributes.AccuracyKey, CasterAttributes.ReadAccuracy, true),
                new JournalAttribute(CasterAttributes.SpellCostKey, CasterAttributes.ReadSpellCost, false)
            };
        }

        internal override PerkProgressSource Progress { get { return PerkProgressSource.Witch; } }
        internal override Sims3.UI.UIImage LifeStateIcon { get { return SkillIcon ?? base.LifeStateIcon; } }
        protected override string UnrankedKey { get { return "Uninitiated"; } }
        protected override string RankTitle(Rank rank) { return Tree.RankLabel((int)rank); }

        internal override void AddEntries(SimIdentity identity, List<GrimoireEntry> entries)
        {
            SpellKnowledge.AddEntries(identity, entries);
            WitchAbilities.AddEntries(identity.Actor, entries);
        }

        internal override void ReadPower(StatusSource source, StatusField field)
        {
            if (!StatusReaders.ReadMotive(source, Type, CommodityKind.MagicFatigue, field)) return;
            Sim sim = source.LiveSim;
            if (sim == null || !MagicLifecycle.CastingInstalled) return;
            CastingRules rules = CastingContext.ReadCapacityRules(sim);
            const CommodityKind kind = CommodityKind.MagicFatigue;
            float fraction = sim.Motives == null || sim.Motives.GetMotive(kind) == null ? field.Fraction
                : CastingRules.PowerFraction(sim.Motives.GetValue(kind), sim.Motives.GetMin(kind), sim.Motives.GetMax(kind));
            List<TooltipModifier> bonuses = new List<TooltipModifier>();
            if (rules.Ascendancy)
                CasterAttributes.AddPowerLine(bonuses, JournalText.Get("Arcana.Witch.Perk.ArcaneAscendancy.Name"), rules.Capacity - rules.RankCapacity);
            StatusReaders.ReadCaster(sim, Type, rules, fraction * rules.Capacity, bonuses, field);
        }

        private static OverviewRow ReadRegeneration(OverviewContext context)
        {
            Sim sim = context.Identity.Actor;
            if (!MagicLifecycle.CastingInstalled || !CastingContext.IsWitch(sim) || sim.BuffManager == null || sim.Motives == null) return null;

            BuffInstance depleted = sim.BuffManager.GetElement(BuffNames.DepletedMagic);
            if (depleted != null)
            {
                string body = JournalText.Get("Arcana.Journal.Overview.Regeneration.Depleted.Body");
                float remaining = depleted.TimeoutCount;
                if (!depleted.mTimeoutPaused && remaining > 0f && !float.IsNaN(remaining) && !float.IsInfinity(remaining))
                    body += "\n\n" + JournalText.Format("Arcana.Journal.Overview.Regeneration.Depleted.Remaining",
                        FairyAbilityRules.TimeLeft(SimClock.ConvertToTicks(remaining, TimeUnit.Minutes)));
                return CasterAttributes.Row(context, CasterAttributes.RegenerationKey, JournalText.Get("Arcana.Journal.Overview.Regeneration.Depleted.Value"),
                    new OverviewTip(JournalText.Get(CasterAttributes.RegenerationKey), JournalText.Get("Arcana.Journal.Overview.Regeneration.Depleted.Tagline"), body));
            }

            PowerRecovery regeneration = MagicRecovery.AppliedRegeneration(sim.Motives.GetMotive(CommodityKind.MagicFatigue));
            CastingRules rules = MagicCasters.ReadRules(sim);
            List<TooltipModifier> lines = new List<TooltipModifier>();
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Journal.Overview.Accuracy.Rank"), (regeneration.Rank - 1f) * 100f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Journal.Overview.Regeneration.Enchantments"), rules.EnchantRegeneration * 100f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Mystic.Fortune.Magician.Name"), (regeneration.Fortune - 1f) * 100f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Witch.Perk.RestForTheWicked.Name"), (regeneration.Rest - 1f) * 100f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Witch.Perk.TheWitchingHour.Name"), (regeneration.Hour - 1f) * 100f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Witch.Perk.ThePowerOfThree.Name"), (regeneration.Coven - 1f) * 100f);
            CasterAttributes.AddPercentModifier(lines, JournalText.Get("Arcana.Witch.Fizzle.Name"), (regeneration.Fizzle - 1f) * 100f);
            return CasterAttributes.RegenerationRow(context, (regeneration.Rate - 1f) * 100f, lines, null);
        }
    }
}
