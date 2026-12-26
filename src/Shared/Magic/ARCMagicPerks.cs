namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::Sims3.Gameplay;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.CAS;
    using global::Sims3.Gameplay.Skills;
    using global::Sims3.SimIFace;
    using global::Sims3.UI;
    using global::Sims3.UI.Hud;

    internal enum Rank
    {
        Novice,
        Apprentice,
        Adept,
        Master,
        HighWitch
    }

    internal class PerkSlot
    {
        internal readonly Rank Rank;
        internal readonly int Column;
        internal readonly float Shift;
        internal bool Ultimate;

        internal PerkSlot(Rank rank, int column, float shift)
        {
            Rank = rank;
            Column = column;
            Shift = shift;
        }

        internal float Lane { get { return Column + Shift; } }
    }

    internal sealed class Perk : PerkSlot
    {
        internal readonly string Key;
        internal readonly string Name;
        internal readonly int[] Costs;
        internal string Tagline;
        internal string[] Descriptions;
        internal Perk Conflict;
        internal Perk[] Excludes;
        internal Perk Requires;
        internal Perk[] RequiresAny;
        internal int Index;
        internal bool PreviewOnly;

        internal uint Face;

        internal Perk(string key, Rank rank, int column, float shift, string name, int[] costs) : base(rank, column, shift)
        {
            Key = key;
            Name = name;
            Costs = costs;
        }

        internal static Perk AtLane(string key, Rank rank, float lane, string name, int[] costs)
        {
            int column = (int)Math.Floor(lane);
            return new Perk(key, rank, column, lane - column, name, costs);
        }

        internal int Tiers { get { return Costs.Length; } }

        internal Perk[] Rivals
        {
            get
            {
                List<Perk> rivals = new List<Perk>();
                if (Conflict != null) rivals.Add(Conflict);
                if (Excludes != null) rivals.AddRange(Excludes);
                return rivals.ToArray();
            }
        }

        internal string Describe(int tier, string simName)
        {
            int shown = PreviewIndex(tier);
            return Descriptions[shown].Replace("{name}", simName);
        }

        internal int PreviewIndex(int tier)
        {
            return Math.Min(Math.Max(tier, 0), Descriptions.Length - 1);
        }
    }

    internal delegate TooltipModifier[] PerkBenefits(Perk perk, int descriptionIndex);
    internal delegate string RankUnlockReader(int rank);

    internal sealed class PerkConnection
    {
        internal readonly PerkSlot[] Lower;
        internal readonly PerkSlot[] Upper;
        internal readonly uint Color;

        internal PerkConnection(PerkSlot[] lower, PerkSlot[] upper, uint color)
        {
            Lower = lower;
            Upper = upper;
            Color = color;
        }
    }

    internal sealed class PerkFoundation
    {
        internal readonly PerkSlot[] Lower;
        internal readonly PerkSlot[] Upper;

        internal PerkFoundation(PerkSlot[] lower, PerkSlot[] upper)
        {
            Lower = lower;
            Upper = upper;
        }
    }

    internal sealed class PerkPath
    {
        internal readonly string Name;
        internal readonly PerkSlot Entry;

        internal PerkPath(string name, PerkSlot entry)
        {
            Name = name;
            Entry = entry;
        }
    }

    internal sealed class OccultTree
    {
        internal readonly string Name;
        internal readonly string PointsName;
        internal readonly string PointsHelp;
        internal readonly string[] RankNames;
        private readonly string[] rankTitles;
        internal readonly Perk[] Perks;
        internal readonly uint IdBase;
        internal readonly PerkLedger Ledger;
        internal string[] RankDescriptions;
        internal RankUnlockReader RankUnlocks;
        internal PerkBenefits Benefits;
        internal PerkConnection[] Connections;
        internal PerkFoundation Foundation;
        internal PerkPath[] Paths;
        internal uint FoundationColor;
        internal bool HasUltimateRow;
        internal JournalAction Purchased;

        internal OccultTree(uint idBase, string textPrefix, PerkLedger ledger, string name, string pointsName, string pointsHelp,
            string[] rankNames, string[] rankTitles, Perk[] perks)
        {
            IdBase = idBase;
            Ledger = ledger;
            Name = name;
            PointsName = pointsName;
            PointsHelp = pointsHelp;
            RankNames = rankNames;
            this.rankTitles = rankTitles;
            Perks = perks;
            for (int i = 0; i < perks.Length; i++)
            {
                perks[i].Index = i;
                string[] entry = PerkText.Entry(textPrefix, perks[i].Key, perks[i].Tiers);
                perks[i].Tagline = entry[0];
                perks[i].Descriptions = new string[entry.Length - 1];
                Array.Copy(entry, 1, perks[i].Descriptions, 0, entry.Length - 1);
            }
        }

        internal TooltipModifier[] BenefitsFor(Perk perk, int descriptionIndex)
        {
            return Benefits == null ? new TooltipModifier[0] : Benefits(perk, descriptionIndex);
        }

        internal string RankTitle(int rank)
        {
            int index = ClampRank(rank);
            return rankTitles == null
                ? JournalText.Format("Arcana.Common.RankTitle", RankNames[index], Name) : rankTitles[index];
        }

        private int ClampRank(int rank)
        {
            return rank < 0 ? 0 : (rank >= RankNames.Length ? RankNames.Length - 1 : rank);
        }

        internal string RankLabel(int rank)
        {
            rank = ClampRank(rank);
            return rank == RankNames.Length - 1 ? RankTitle(rank) : RankNames[rank];
        }

        internal Perk Find(string key)
        {
            foreach (Perk perk in Perks)
            {
                if (perk.Key == key)
                {
                    return perk;
                }
            }
            return null;
        }

        internal uint Id(PageControl kind, int index)
        {
            return IdBase + (uint)kind * 0x100 + (uint)index;
        }
    }

    internal enum PageControl
    {
        Tile = 0,
        Counter = 1,
        CounterPlate = 2,
        Cost = 3,
        CostPlate = 4,
        RankMarker = 5,
        Page = 6,
        CostIcon = 7,
        Icon = 8,
        Edge = 9,
        Connection = 10,
        PathCaption = 11
    }

    internal sealed class PowerSelection
    {
        private enum Block
        {
            None,
            Unavailable,
            PreviewOnly,
            Rank,
            Complete,
            Conflict,
            Requires,
            AnyRequires,
            Points
        }

        private readonly OccultTree tree;
        private readonly int[] acquired;
        private readonly int[] staged;
        private readonly ulong simId;
        private int powerPoints;
        private int earned;
        private int milestones;

        internal Rank Rank;
        internal float RankProgress;
        internal float Proficiency { get; private set; }
        internal bool Available;
        internal long Experience;

        internal string SimName = JournalText.Get("Arcana.Common.ThisSim");

        internal PowerSelection(ulong simId, PowerProgress progress, OccultTree tree)
        {
            this.tree = tree;
            this.simId = simId;
            acquired = new int[tree.Perks.Length];
            staged = new int[tree.Perks.Length];
            Apply(progress);
        }

        internal ulong SimDescriptionId { get { return simId; } }
        internal OccultTree Tree { get { return tree; } }
        internal int Milestones { get { return milestones; } }

        internal bool Update(PowerProgress progress)
        {
            if (progress.Available && progress.SimDescriptionId != simId)
            {
                return false;
            }

            bool changed = Available != progress.Available || Rank != progress.Rank || powerPoints != progress.PowerPoints
                || earned != progress.Earned || milestones != progress.Milestones || Proficiency != progress.Proficiency
                || (int)(RankProgress * 200f) != (int)(progress.RankProgress * 200f);
            Apply(progress);
            return changed;
        }

        private void Apply(PowerProgress progress)
        {
            Available = progress.Available;
            Experience = progress.Experience;
            Rank = progress.Rank;
            RankProgress = progress.RankProgress;
            Proficiency = progress.Proficiency;
            powerPoints = progress.PowerPoints;
            earned = progress.Earned;
            milestones = progress.Milestones;
            foreach (Perk perk in tree.Perks)
            {
                int tier;
                acquired[perk.Index] = progress.Acquired.TryGetValue(perk.Key, out tier) ? tier : 0;
            }
            if (!Available)
            {
                Array.Clear(staged, 0, staged.Length);
            }
        }

        internal int Acquired(Perk perk) { return acquired[perk.Index]; }
        internal int Staged(Perk perk) { return staged[perk.Index]; }
        internal int Tier(Perk perk) { return Acquired(perk) + Staged(perk); }

        internal int PowerPointsLeft { get { return powerPoints - PendingPowerCost; } }

        internal int PendingPowerCost
        {
            get
            {
                int total = 0;
                foreach (Perk perk in tree.Perks)
                {
                    for (int tier = Acquired(perk); tier < Tier(perk); tier++)
                    {
                        total += perk.Costs[tier];
                    }
                }
                return total;
            }
        }

        private Block Blocked(Perk perk)
        {
            if (perk.PreviewOnly) return Block.PreviewOnly;
            if (!Available)
            {
                return Block.Unavailable;
            }
            if (perk.Rank > Rank)
            {
                return Block.Rank;
            }
            int tier = Tier(perk);
            if (tier >= perk.Tiers)
            {
                return Block.Complete;
            }
            if (HeldRival(perk) != null)
            {
                return Block.Conflict;
            }
            if (perk.Requires != null && Tier(perk.Requires) == 0)
            {
                return Block.Requires;
            }
            if (!HasAnyRequirement(perk))
            {
                return Block.AnyRequires;
            }
            return PowerPointsLeft < perk.Costs[tier] ? Block.Points : Block.None;
        }

        private Perk HeldRival(Perk perk)
        {
            foreach (Perk rival in perk.Rivals)
                if (Tier(rival) > 0) return rival;
            return null;
        }

        private bool HasAnyRequirement(Perk perk)
        {
            if (perk.RequiresAny == null || perk.RequiresAny.Length == 0) return true;
            foreach (Perk option in perk.RequiresAny)
                if (Tier(option) > 0) return true;
            return false;
        }

        internal bool CanStage(Perk perk)
        {
            return Blocked(perk) == Block.None;
        }

        internal bool ShortOnPoints(Perk perk)
        {
            return Blocked(perk) == Block.Points;
        }

        internal int PendingCount
        {
            get
            {
                int total = 0;
                foreach (Perk perk in tree.Perks)
                {
                    total += Staged(perk);
                }
                return total;
            }
        }

        internal string Requirement(Perk perk)
        {
            switch (Blocked(perk))
            {
                case Block.PreviewOnly: return JournalText.Get("Arcana.Journal.Perks.Requirement.PreviewOnly");
                case Block.Rank: return JournalText.Format("Arcana.Journal.Perks.Requirement.Rank", tree.RankTitle((int)perk.Rank));
                case Block.Requires: return JournalText.Format("Arcana.Journal.Perks.Requirement.Perk", perk.Requires.Name);
                case Block.Complete: return null;
                case Block.Points: return null;
                default: return null;
            }
        }

        internal bool StageNext(Perk perk)
        {
            if (!CanStage(perk))
            {
                return false;
            }
            staged[perk.Index]++;
            return true;
        }

        internal void DiscardStaged()
        {
            Array.Clear(staged, 0, staged.Length);
        }

        internal bool Commit()
        {
            if (!Available)
            {
                return false;
            }

            Dictionary<string, int> purchased = new Dictionary<string, int>();
            foreach (Perk perk in tree.Perks)
            {
                if (staged[perk.Index] > 0)
                {
                    if (perk.Rank > Rank)
                    {
                        return false;
                    }
                    purchased[perk.Key] = Tier(perk);
                }
            }
            if (purchased.Count == 0)
            {
                return false;
            }

            PerkRecord record = tree.Ledger.Purchase(simId, tree, purchased);
            if (record == null)
            {
                return false;
            }

            Array.Clear(staged, 0, staged.Length);
            powerPoints = record.Available;
            foreach (Perk perk in tree.Perks)
            {
                acquired[perk.Index] = record.TierOf(perk.Key);
            }
            if (tree.Purchased != null) tree.Purchased();
            return true;
        }
    }

    internal sealed class PowerProgress
    {
        internal readonly ulong SimDescriptionId;
        internal readonly long Experience;
        internal readonly Rank Rank;
        internal readonly float RankProgress;
        internal readonly float Proficiency;
        internal readonly int PowerPoints;
        internal readonly int Earned;
        internal readonly int Milestones;
        internal readonly Dictionary<string, int> Acquired;
        internal readonly bool Available;

        internal static readonly PowerProgress Unavailable = new PowerProgress(0UL, PerkProgressSource.NoExperience,
            Rank.Novice, 0f, 0f, 0, 0, 0, new Dictionary<string, int>(), false);

        private PowerProgress(ulong simDescriptionId, long experience, Rank rank, float rankProgress, float proficiency, int powerPoints,
            int earned, int milestones, Dictionary<string, int> acquired, bool available)
        {
            SimDescriptionId = simDescriptionId;
            Experience = experience;
            Rank = rank;
            RankProgress = rankProgress;
            Proficiency = proficiency;
            PowerPoints = powerPoints;
            Earned = earned;
            Milestones = milestones;
            Acquired = acquired;
            Available = available;
        }

        internal static PowerProgress From(ulong simDescriptionId, long experience, RankState state, float proficiency, PerkRecord record,
            OccultTree tree)
        {
            Dictionary<string, int> acquired = new Dictionary<string, int>();
            foreach (Perk perk in tree.Perks)
            {
                int tier = record.TierOf(perk.Key);
                if (tier > 0)
                {
                    acquired[perk.Key] = Math.Min(tier, perk.Tiers);
                }
            }
            return new PowerProgress(simDescriptionId, experience, (Rank)state.Rank, state.Progress, proficiency, record.Available,
                record.Earned, state.Reached, acquired, true);
        }
    }

    internal static class PerkPoints
    {
        internal static bool Applies(OccultTypes occults)
        {
            foreach (SPJournalOccult occult in SPJournalOccult.All)
                if ((occults & occult.Type) != OccultTypes.None && occult.Progress != null) return true;
            return false;
        }

        internal static int Available(SimIdentity identity)
        {
            int total = 0;
            foreach (SPJournalOccult occult in SPJournalOccult.All)
                if ((identity.Occults & occult.Type) != OccultTypes.None && occult.Progress != null) total += occult.Progress.GetAvailablePoints(identity);
            return total;
        }
    }

    internal sealed class StatusField
    {
        internal string Label = "";
        internal string Caption = "";
        internal float Fraction;
        internal UIImage Icon;
        internal bool Available;
        internal OverviewTip Tip;

        internal void Clear()
        {
            Label = "";
            Caption = "";
            Fraction = 0f;
            Icon = null;
            Available = false;
            Tip = null;
        }

        internal void Set(string label, string caption, float fraction, UIImage icon)
        {
            Label = label;
            Caption = caption;
            Fraction = float.IsNaN(fraction) || float.IsInfinity(fraction) || fraction < 0f
                ? 0f : (fraction > 1f ? 1f : fraction);
            Icon = icon;
            Available = true;
            Tip = null;
        }
    }

    internal sealed class StatusSource
    {
        internal readonly ObjectGuid Id;
        internal SimInfo Info;
        private Sim sim;

        internal StatusSource(ObjectGuid id, SimInfo info)
        {
            Id = id;
            Info = info;
        }

        internal Sim LiveSim
        {
            get
            {
                if (sim == null && Id.IsValid)
                {
                    sim = GlobalFunctions.ConvertGuidToObject<Sim>(Id);
                }
                return sim;
            }
        }
    }

    internal static class StatusReaders
    {
        private const string MagicalPowerKey = "Arcana.Status.Label.MagicalPower";
        private const float HudMeterEmpty = -100f;
        private const float HudMeterScale = 0.005f;
        private static readonly Dictionary<ulong, UIImage> statusIcons = new Dictionary<ulong, UIImage>();

        internal static void ClearIcons()
        {
            statusIcons.Clear();
        }

        internal static UIImage StatusIcon(ulong instance)
        {
            if (instance == 0ul)
            {
                return null;
            }

            UIImage image;
            if (statusIcons.TryGetValue(instance, out image))
            {
                return image;
            }

            image = UIManager.LoadUIImage(new ResourceKey(instance, 0x2F7D0004, 0));
            if (!NativeUi.HasImage(image))
            {
                return null;
            }
            statusIcons[instance] = image;
            return image;
        }

        internal static bool ReadMotive(StatusSource source, OccultTypes type, CommodityKind kind, StatusField field)
        {
            float meter;
            Sim sim = source.LiveSim;
            Motives motives = sim == null ? null : sim.Motives;
            Motive motive = motives == null ? null : motives.GetMotive(kind);
            if (motive != null)
            {
                meter = kind == CommodityKind.MagicFatigue ? -motive.UIValue : motive.UIValue;
            }
            else if (source.Info != null && source.Info.OccultInfo != null)
            {
                meter = source.Info.OccultInfo.MagicMotiveValue;
            }
            else
            {
                return false;
            }

            float fraction = (meter - HudMeterEmpty) * HudMeterScale;
            fraction = fraction < 0f ? 0f : (fraction > 1f ? 1f : fraction);
            field.Set(JournalText.Get(MagicalPowerKey), JournalText.Format("Arcana.Common.Ratio", (int)Math.Round(fraction * 100f), 100), fraction,
                OccultMeter.MeterIcon(type));
            return true;
        }

        // The occult supplies the tooltip lines for its own capacity bonuses; rank and shared power are common to all casters.
        internal static void ReadCaster(Sim sim, OccultTypes type, CastingRules rules, float power, List<TooltipModifier> bonuses, StatusField field)
        {
            string label = JournalText.Get(MagicalPowerKey);
            float capacity = rules.Capacity;
            field.Set(label, JournalText.Format("Arcana.Common.Ratio", (int)Math.Round(power), (int)Math.Round(capacity)),
                capacity <= 0f ? 0f : power / capacity, OccultMeter.MeterIcon(type));
            Sim partner;
            bool carries;
            float pool, poolCapacity;
            if (SharedPower.ReadPool(sim, out partner, out pool, out poolCapacity, out carries))
            {
                field.Caption = JournalText.Format("Arcana.Common.Ratio", (int)Math.Round(pool), (int)Math.Round(poolCapacity));
                field.Fraction = Math.Max(0f, Math.Min(1f, pool / poolCapacity));
            }
            field.Tip = CasterAttributes.PowerTooltip(label, rules, sim, bonuses);
        }

        internal static void ReadEnergy(StatusSource source, OccultTypes type, StatusField field)
        {
            float fraction = OccultEnergy.Fraction(type, source.LiveSim);
            field.Set(JournalText.Get(MagicalPowerKey), JournalText.Format("Arcana.Common.Ratio", (int)Math.Round(fraction * 100f), 100), fraction,
                OccultMeter.MeterIcon(type));
        }
    }

    internal struct RankState
    {
        internal readonly int Rank;
        internal readonly float Progress;
        internal readonly int Reached;

        internal RankState(int rank, float progress, int reached)
        {
            Rank = rank;
            Progress = progress;
            Reached = reached;
        }
    }

    internal static class PerkProgression
    {
        internal const int RankCount = 5;
        internal const int MilestoneCount = 13;
        internal const int AllMask = (1 << MilestoneCount) - 1;
        private const int StepsPerRank = 3;
        private const long Milli = 1000L;

        private static readonly int[] points = { 1, 1, 2, 2, 3, 3, 3, 3, 3, 4, 4, 5, 6 };

        internal static readonly int[] WitchRankStarts = { 0, 3, 6, 8, 10 };
        internal static readonly int[] GenieRankStarts = { 0, 2, 4, 6, 8 };

        internal static int PointsFor(int milestone)
        {
            return points[milestone];
        }

        internal static int PointsIn(int mask)
        {
            int total = 0;
            for (int i = 0; i < MilestoneCount; i++)
            {
                if ((mask & (1 << i)) != 0)
                {
                    total += points[i];
                }
            }
            return total;
        }

        private static int HighestClaimed(int mask)
        {
            for (int i = MilestoneCount - 1; i >= 0; i--)
            {
                if ((mask & (1 << i)) != 0)
                {
                    return i;
                }
            }
            return -1;
        }

        internal static long ToThousandths(float skillPoints)
        {
            if (float.IsNaN(skillPoints) || skillPoints <= 0f)
            {
                return 0L;
            }
            double scaled = Math.Floor((double)skillPoints * 1000.0);
            return scaled > 1e15 ? 1000000000000000L : (long)scaled;
        }

        internal static long ExperienceForSkill(float skillPoints, int level, int[] pointsForNextLevel)
        {
            long experience = ToThousandths(skillPoints);
            if (pointsForNextLevel == null || level <= 0 || level > pointsForNextLevel.Length)
            {
                return experience;
            }
            return Math.Max(experience, (long)pointsForNextLevel[level - 1] * Milli);
        }

        internal static long[] RankThresholds(int[] pointsForNextLevel, int maxLevel, int[] rankStartLevels)
        {
            if (pointsForNextLevel == null || maxLevel <= 0)
            {
                return null;
            }

            long[] thresholds = new long[RankCount];
            long previous = 0L;
            for (int rank = 0; rank < RankCount; rank++)
            {
                int level = (rankStartLevels[rank] * maxLevel + 5) / 10;
                long xp = 0L;
                if (level > 0)
                {
                    if (level > pointsForNextLevel.Length)
                    {
                        return null;
                    }
                    xp = (long)pointsForNextLevel[level - 1] * Milli;
                }
                if (xp < previous)
                {
                    xp = previous;
                }
                thresholds[rank] = xp;
                previous = xp;
            }
            return thresholds;
        }

        private static bool IsReached(int milestone, long xpMilli, long[] thresholds)
        {
            if (milestone == 0)
            {
                return true;
            }
            if (thresholds == null)
            {
                return false;
            }

            int rank = milestone / StepsPerRank;
            int step = milestone % StepsPerRank;
            long low = thresholds[rank];
            if (step == 0)
            {
                return xpMilli >= low;
            }
            long span = thresholds[rank + 1] - low;
            return 3L * (xpMilli - low) >= step * span;
        }

        internal static int Reached(long xpMilli, long[] thresholds)
        {
            int count = 0;
            while (count < MilestoneCount && IsReached(count, xpMilli, thresholds))
            {
                count++;
            }
            return count;
        }

        internal static RankState GetRankState(long xpMilli, long[] thresholds, int claimedMask)
        {
            int reached = Reached(xpMilli, thresholds);
            int floor = HighestClaimed(claimedMask) + 1;
            int count = Math.Max(reached, floor);
            int index = count - 1;
            int rank = Math.Min(index / StepsPerRank, RankCount - 1);
            if (rank >= RankCount - 1)
            {
                return new RankState(rank, 1f, count);
            }

            int step = index % StepsPerRank;
            float lower = step / 3f;
            float progress = lower;
            if (thresholds != null && reached >= floor)
            {
                long low = thresholds[rank];
                long span = thresholds[rank + 1] - low;
                if (span > 0L)
                {
                    progress = (float)(xpMilli - low) / span;
                }
            }
            return new RankState(rank, Math.Max(lower, Math.Min((step + 1) / 3f, progress)), count);
        }
    }

    internal abstract class PerkProgressSource
    {
        internal const long NoExperience = -1L;

        internal static readonly PerkProgressSource Witch = new WitchPerkProgress();
        internal static readonly PerkProgressSource Genie = new GeniePerkProgress();
        internal static readonly PerkProgressSource Fairy = new FairyPerkProgress();
        internal static readonly PerkProgressSource[] All = { Witch, Genie, Fairy };

        private readonly SkillNames skillName;
        private readonly int[] rankStarts;
        private readonly PerkLedger ledger;
        private long[] thresholds;
        internal void ResetThresholds() { thresholds = null; }

        protected PerkProgressSource(SkillNames skillName, int[] rankStarts, PerkLedger ledger)
        {
            this.skillName = skillName;
            this.rankStarts = rankStarts;
            this.ledger = ledger;
        }

        internal abstract OccultTree Tree { get; }

        internal static PerkProgressSource For(OccultTypes primary)
        {
            foreach (PerkProgressSource source in All)
                if (source.ledger.Occult == primary) return source;
            return null;
        }

        private int displayedRevision=-1;
        internal PowerProgress Read(SimIdentity identity)
        {
            return Read(identity, null);
        }

        internal PowerProgress Read(SimIdentity identity, PowerSelection previous)
        {
            if (identity == null || identity.Description == null || identity.SimDescriptionId == 0UL)
            {
                return PowerProgress.Unavailable;
            }

            Skill skill = GetSkill(identity.Description);
            long experience = ReadExperience(skill);
            float proficiency = ReadProficiency(skill);
            long[] ladder = GetRankThresholds(skill);
            RankState rank = PerkProgression.GetRankState(experience, ladder, 0);
            if (previous != null && displayedRevision==ledger.Revision && previous.Available && experience == previous.Experience && proficiency == previous.Proficiency
                && rank.Rank <= (int)previous.Rank && rank.Reached <= previous.Milestones)
            {
                return null;
            }

            PerkRecord record = ledger.ClaimMilestones(identity.Description, experience, ladder);
            if (record == null)
            {
                return PowerProgress.Unavailable;
            }
            displayedRevision=ledger.Revision;
            return PowerProgress.From(identity.SimDescriptionId, experience,
                PerkProgression.GetRankState(experience, ladder, record.Claimed), proficiency, record, Tree);
        }

        private static long ReadExperience(Skill skill)
        {
            return skill == null ? 0L : PerkProgression.ExperienceForSkill(
                skill.SkillPoints, skill.SkillLevel, skill.PointsForNextLevel);
        }

        private static float ReadProficiency(Skill skill)
        {
            if (skill == null || skill.MaxSkillLevel <= 0 || skill.SkillLevel < 0)
            {
                return 0f;
            }

            int maximum = skill.MaxSkillLevel;
            int level = skill.SkillLevel;
            if (level >= maximum)
            {
                return 1f;
            }

            int[] levels = skill.PointsForNextLevel;
            float within = levels != null && level < levels.Length ? skill.Progress : 0f;
            if (float.IsNaN(within) || float.IsInfinity(within))
            {
                within = 0f;
            }
            return (level + Math.Max(0f, Math.Min(1f, within))) / maximum;
        }

        internal int GetAvailablePoints(SimIdentity identity)
        {
            PowerProgress progress = Read(identity);
            return progress.Available ? progress.PowerPoints : 0;
        }

        internal PerkRecord ReadGameplay(SimDescription description, out Rank rank)
        {
            Skill skill = GetSkill(description);
            long xp = ReadExperience(skill);
            long[] ladder = GetRankThresholds(skill);
            PerkRecord record = ledger.ClaimMilestones(description, xp, ladder);
            rank = (Rank)PerkProgression.GetRankState(xp, ladder, record == null ? 0 : record.Claimed).Rank;
            return record;
        }

        internal Rank CommittedRank(SimDescription description, PerkRecord record)
        {
            Skill skill = GetSkill(description);
            return (Rank)PerkProgression.GetRankState(ReadExperience(skill), GetRankThresholds(skill), record.Claimed).Rank;
        }

        private Skill GetSkill(SimDescription description)
        {
            SkillManager skills = description.SkillManager;
            return skills == null ? null : skills.GetElement(skillName);
        }

        private long[] GetRankThresholds(Skill skill)
        {
            if (thresholds == null)
            {
                if (skill != null)
                {
                    thresholds = PerkProgression.RankThresholds(skill.PointsForNextLevel, skill.MaxSkillLevel, rankStarts);
                }
                if (thresholds == null)
                {
                    Skill template = SkillManager.GetStaticSkill(skillName);
                    if (template != null && template != skill)
                    {
                        thresholds = PerkProgression.RankThresholds(template.PointsForNextLevel, template.MaxSkillLevel, rankStarts);
                    }
                }
            }
            return thresholds;
        }
    }

    internal sealed class WitchPerkProgress : PerkProgressSource
    {
        internal WitchPerkProgress() : base(SkillNames.Spellcasting, PerkProgression.WitchRankStarts, WitchProgressStore.Ledger) { }
        internal override OccultTree Tree { get { return WitchTree.Tree; } }
    }

    internal sealed class GeniePerkProgress : PerkProgressSource
    {
        internal GeniePerkProgress() : base(GenieMagicSkill.GenieGuid, PerkProgression.GenieRankStarts, GenieProgressStore.Ledger) { }
        internal override OccultTree Tree { get { return GenieTree.Tree; } }
    }

    internal sealed class FairyPerkProgress : PerkProgressSource
    {
        internal FairyPerkProgress() : base(SkillNames.FairyMagic, PerkProgression.GenieRankStarts, FairyProgressStore.Ledger) { }
        internal override OccultTree Tree { get { return FairyTree.Tree; } }
    }

    internal sealed class PerkRecord
    {
        private const int Version = 1;
        private const int HeaderSize = 5;

        internal int Claimed;
        internal int Earned;
        internal int Available;
        private readonly Dictionary<uint, int> tiers = new Dictionary<uint, int>();

        // UnlockAllPerks saves this bypass so all specializations and mutually exclusive perks remain
        // active.
        internal const string UnrestrictedKey = "ArcanaCheat.AllPerks";

        internal const string LegacyAbroadKey = "ArcanaMigration.LegacyAbroad";

        internal bool Unrestricted { get { return TierOf(UnrestrictedKey) > 0; } }

        private static uint Hash(string key)
        {
            uint hash = 2166136261;
            for (int i = 0; i < key.Length; i++)
            {
                hash ^= key[i];
                hash *= 16777619;
            }
            return hash;
        }

        internal int TierOf(string perkKey)
        {
            int tier;
            return tiers.TryGetValue(Hash(perkKey), out tier) ? tier : 0;
        }

        internal void SetTier(string perkKey, int tier)
        {
            tiers[Hash(perkKey)] = tier;
        }

        internal int RemoveTier(string perkKey)
        {
            int tier = TierOf(perkKey);
            tiers.Remove(Hash(perkKey));
            return tier;
        }

        internal List<int> Encode()
        {
            List<int> data = new List<int>(HeaderSize + 2 * tiers.Count);
            data.Add(Version);
            data.Add(Claimed);
            data.Add(Earned);
            data.Add(Available);
            data.Add(tiers.Count);
            foreach (KeyValuePair<uint, int> pair in tiers)
            {
                data.Add((int)pair.Key);
                data.Add(pair.Value);
            }
            return data;
        }

        internal static PerkRecord Decode(List<int> data, out bool newer)
        {
            newer = false;
            if (data == null || data.Count < HeaderSize || data[0] < 1)
            {
                return null;
            }
            if (data[0] > Version)
            {
                newer = true;
                return null;
            }

            if (data[4] < 0 || data[4] > (data.Count - HeaderSize) / 2) return null;
            PerkRecord record = new PerkRecord();
            record.Claimed = data[1] & PerkProgression.AllMask;
            record.Earned = PerkProgression.PointsIn(record.Claimed);
            record.Available = Math.Max(0, Math.Min(data[3], record.Earned));
            int count = data[4];
            for (int i = 0; i < count && HeaderSize + 2 * i + 1 < data.Count; i++)
            {
                record.tiers[(uint)data[HeaderSize + 2 * i]] = Math.Max(0, data[HeaderSize + 2 * i + 1]);
            }
            return record;
        }
    }

    internal delegate Dictionary<ulong, List<int>> RecordTable();

    internal delegate bool RecordMigration(PerkRecord record);

    // The entire encoded record is one snapshot: never merge tiers/points independently.
    // A null field means no snapshot (old save); an empty/unknown snapshot is not a new ledger.
    internal static class PerkSnapshots
    {
        internal static List<int> Copy(List<int> data)
        {
            return data == null ? null : new List<int>(data);
        }

        internal static bool Write(IPropertyStreamWriter writer, uint key, List<int> data)
        {
            return data == null || writer.WriteInt32(key, data.ToArray());
        }

        internal static List<int> Read(IPropertyStreamReader reader, uint key)
        {
            int[] data;
            if (!reader.ReadInt32(key, out data)) return null;
            return data == null ? new List<int>() : new List<int>(data);
        }

        private static bool Same(List<int> first, List<int> second)
        {
            if (first == second) return true;
            if (first == null || second == null || first.Count != second.Count) return false;
            for (int i = 0; i < first.Count; i++) if (first[i] != second[i]) return false;
            return true;
        }

        // Archive conflicting saved records for recovery without granting their points or perks.
        internal static void Archive(ref List<int> history, List<int> data)
        {
            if (data == null) return;
            if (history == null) history = new List<int>();
            int offset = 0;
            while (offset < history.Count)
            {
                int length = history[offset++];
                if (length < 0 || length > history.Count - offset) return;
                if (length == data.Count)
                {
                    bool equal = true;
                    for (int i = 0; i < length; i++) if (history[offset + i] != data[i]) { equal = false; break; }
                    if (equal) return;
                }
                offset += length;
            }
            history.Add(data.Count);
            history.AddRange(data);
        }

        private static void MergeArchive(ref List<int> local, List<int> incoming)
        {
            if (incoming == null || local == incoming) return;
            if (local == null) { local = Copy(incoming); return; }
            int offset = 0;
            while (offset < incoming.Count)
            {
                int length = incoming[offset++];
                if (length < 0 || length > incoming.Count - offset) return;
                Archive(ref local, incoming.GetRange(offset, length));
                offset += length;
            }
        }

        internal static List<int> Arriving(List<int> local, List<int> incoming, PerkLedger ledger,
            ref List<int> history, List<int> incomingHistory)
        {
            MergeArchive(ref history, incomingHistory);
            if (incoming == null || Same(local, incoming)) return local;
            if (local != null)
            {
                bool newer;
                PerkRecord oldRecord = PerkRecord.Decode(local, out newer);
                PerkRecord newRecord = PerkRecord.Decode(incoming, out newer);
                if (oldRecord == null || newRecord == null || newRecord.TierOf(PerkRecord.LegacyAbroadKey) > 0) Archive(ref history, local);
            }
            ledger.Invalidate();
            return Copy(incoming);
        }
    }

    internal sealed class PerkLedger
    {
        internal int Revision {get;private set;}
        private readonly RecordTable table;
        private readonly RecordMigration migrate;
        private readonly OccultTypes occult;
        internal static bool WorldReady;
        internal OccultTypes Occult { get { return occult; } }

        internal PerkLedger(RecordTable table, OccultTypes occult) : this(table, occult, null) { }

        internal PerkLedger(RecordTable table, OccultTypes occult, RecordMigration migrate)
        {
            this.table = table;
            this.occult = occult;
            this.migrate = migrate;
        }

        internal void Invalidate() { Revision++; }

        private List<int> Carried(SimDescription sim)
        {
            if (occult == OccultTypes.Genie)
            {
                GenieMagicSkill genie = GeniePower.Read(sim, false);
                return genie == null ? null : genie.PerkData;
            }
            SpellKnowledgeSkill knowledge = SpellKnowledge.Read(sim, false);
            return knowledge == null ? null : knowledge.GetPerkData(occult);
        }

        private bool Store(SimDescription sim, List<int> data)
        {
            if (!WorldReady || sim == null || sim.SimDescriptionId == 0UL) return false;
            if (occult == OccultTypes.Genie)
            {
                GenieMagicSkill genie = GeniePower.Read(sim, true);
                if (genie == null) return false;
                genie.PerkData = data;
            }
            else
            {
                SpellKnowledgeSkill knowledge = SpellKnowledge.Read(sim, true);
                if (knowledge == null) return false;
                knowledge.SetPerkData(occult, data);
            }
            Invalidate();
            return true;
        }

        private static bool IsTraveller(ulong simId)
        {
            return GameStates.TravelerIds != null && GameStates.TravelerIds.Contains(simId);
        }

        private PerkRecord Load(SimDescription sim, out bool blocked)
        {
            blocked = !WorldReady || sim == null || sim.SimDescriptionId == 0UL || sim.SkillManager == null;
            if (blocked) return null;
            List<int> data = Carried(sim);
            bool legacy = data == null && table().TryGetValue(sim.SimDescriptionId, out data);
            if (data == null && !legacy)
            {
                blocked = IsTraveller(sim.SimDescriptionId);
                return null;
            }

            bool newer;
            PerkRecord record = PerkRecord.Decode(data, out newer);
            if (record == null)
            {
                if (legacy) Store(sim, PerkSnapshots.Copy(data));
                blocked = true;
                return null;
            }
            bool migrated = migrate != null && migrate(record);
            if (legacy && IsTraveller(sim.SimDescriptionId))
            {
                record.SetTier(PerkRecord.LegacyAbroadKey, 1);
                migrated = true;
                JournalBootstrap.Report("Migrating old travelling " + occult + " perks",
                    new InvalidOperationException("This world has a pre-migration perk ledger. Other worlds may contain different purchases; original legacy records are retained."));
            }
            if (legacy || migrated)
            {
                if (!Store(sim, migrated ? record.Encode() : PerkSnapshots.Copy(data)))
                {
                    blocked = true;
                    return null;
                }
            }
            return record;
        }

        private bool Save(SimDescription sim, PerkRecord record)
        {
            return Store(sim, record.Encode());
        }

        internal PerkRecord ReadCommitted(SimDescription sim)
        {
            bool blocked;
            return Load(sim, out blocked);
        }

        internal PerkRecord ReadCommitted(ulong simId)
        {
            if (!WorldReady || simId == 0UL) return null;
            SimDescription sim = SimDescription.Find(simId);
            if (sim != null) return ReadCommitted(sim);

            List<int> data;
            bool newer;
            return table().TryGetValue(simId, out data) ? PerkRecord.Decode(data, out newer) : null;
        }

        internal void MigrateLocalRecords()
        {
            Invalidate();
            foreach (ulong id in new List<ulong>(table().Keys))
            {
                try
                {
                    SimDescription sim = SimDescription.Find(id);
                    if (sim != null) ReadCommitted(sim);
                }
                catch (ResetException) { throw; }
                catch (Exception error) { JournalBootstrap.ReportOnce("Migrating " + occult + " perks for " + id, error); }
            }
        }

        internal void SeedLocal(SimDescription sim)
        {
            if (sim == null || sim.OccultManager == null || !sim.OccultManager.HasOccultType(occult)) return;
            bool blocked;
            PerkRecord record = Load(sim, out blocked);

            if (record == null && !blocked)
            {
                record = new PerkRecord();
                if (migrate != null) migrate(record);
                Save(sim, record);
            }
        }

        internal static void StartWorld()
        {
            WorldReady = true;
            PerkLedger[] ledgers = { WitchProgressStore.Ledger, FairyProgressStore.Ledger, GenieProgressStore.Ledger };
            foreach (PerkLedger ledger in ledgers) ledger.MigrateLocalRecords();
            Household household = Household.ActiveHousehold;
            if (household == null) return;
            foreach (SimDescription sim in household.AllSimDescriptions)
                foreach (PerkLedger ledger in ledgers)
                {
                    try { ledger.SeedLocal(sim); }
                    catch (ResetException) { throw; }
                    catch (Exception error) { JournalBootstrap.ReportOnce("Seeding " + ledger.occult + " perk snapshot", error); }
                }
        }

        internal PerkRecord ClaimMilestones(SimDescription sim, long xpMilli, long[] thresholds)
        {
            bool blocked;
            PerkRecord record = Load(sim, out blocked);
            if (blocked) return null;

            bool changed = false;
            if (record == null)
            {
                record = new PerkRecord();
                if (migrate != null) migrate(record);
            }
            int reached = PerkProgression.Reached(xpMilli, thresholds);
            for (int i = 0; i < reached; i++)
            {
                int bit = 1 << i;
                if ((record.Claimed & bit) == 0)
                {
                    int award = PerkProgression.PointsFor(i);
                    record.Claimed |= bit;
                    record.Earned += award;
                    record.Available += award;
                    changed = true;
                }
            }
            if (changed && !Save(sim, record)) return null;
            return record;
        }

        internal PerkRecord Purchase(ulong simId, OccultTree tree, Dictionary<string, int> newTiers)
        {
            SimDescription sim = SimDescription.Find(simId);
            bool blocked;
            PerkRecord record = Load(sim, out blocked);
            if (blocked || record == null || tree == null || tree.Ledger != this || newTiers == null)
            {
                return null;
            }
            PerkProgressSource progress = PerkProgressSource.For(occult);
            if (progress == null) return null;
            Rank rank = progress.CommittedRank(sim, record);

            int cost = 0;
            foreach (KeyValuePair<string, int> pair in newTiers)
            {
                Perk perk = tree.Find(pair.Key);
                int owned = perk == null ? 0 : record.TierOf(perk.Key);
                if (perk == null || perk.PreviewOnly || (!record.Unrestricted && perk.Rank > rank) || pair.Value <= owned || pair.Value > perk.Tiers)
                {
                    return null;
                }
                foreach (Perk rival in perk.Rivals)
                {
                    if (Holds(record, newTiers, rival)) return null;
                }
                if (perk.Requires != null && !Holds(record, newTiers, perk.Requires))
                {
                    return null;
                }
                if (!HoldsAny(record, newTiers, perk.RequiresAny)) return null;
                for (int tier = owned; tier < pair.Value; tier++)
                {
                    cost += perk.Costs[tier];
                }
            }
            if (cost > record.Available)
            {
                return null;
            }

            foreach (KeyValuePair<string, int> pair in newTiers)
            {
                record.SetTier(pair.Key, pair.Value);
            }
            record.Available -= cost;
            return Save(sim, record) ? record : null;
        }

        // Grant every perk at its top tier without spending points; repeated grants add no further
        // bonuses.
        internal int GrantAll(ulong simId, OccultTree tree)
        {
            if (simId == 0UL || tree == null || tree.Ledger != this) return -1;
            SimDescription sim = SimDescription.Find(simId);
            bool blocked;
            PerkRecord record = Load(sim, out blocked);
            if (blocked) return -1;
            if (record == null)
            {
                record = new PerkRecord();

                if (migrate != null) migrate(record);
            }
            int granted = 0;
            foreach (Perk perk in tree.Perks)
            {
                if (record.TierOf(perk.Key) == 0) granted++;
                if (record.TierOf(perk.Key) < perk.Tiers) record.SetTier(perk.Key, perk.Tiers);
            }
            record.SetTier(PerkRecord.UnrestrictedKey, 1);
            return Save(sim, record) ? granted : -1;
        }

        internal int RemoveAll(ulong simId, OccultTree tree)
        {
            if (simId == 0UL || tree == null || tree.Ledger != this) return -1;
            SimDescription sim = SimDescription.Find(simId);
            bool blocked;
            PerkRecord record = Load(sim, out blocked);
            if (blocked) return -1;
            if (record == null) return 0;
            int removed = 0;
            foreach (Perk perk in tree.Perks)
                if (record.RemoveTier(perk.Key) > 0) removed++;
            record.RemoveTier(PerkRecord.UnrestrictedKey);
            record.Available = record.Earned;
            return Save(sim, record) ? removed : -1;
        }

        private static bool Holds(PerkRecord record, Dictionary<string, int> newTiers, Perk perk)
        {
            int together;
            return perk != null && (record.TierOf(perk.Key) > 0 || (newTiers.TryGetValue(perk.Key, out together) && together > 0));
        }

        private static bool HoldsAny(PerkRecord record, Dictionary<string, int> newTiers, Perk[] options)
        {
            if (options == null || options.Length == 0) return true;
            foreach (Perk option in options)
                if (Holds(record, newTiers, option)) return true;
            return false;
        }
    }

    internal static class WitchProgressStore
    {
        [PersistableStatic]
        internal static Dictionary<ulong, List<int>> sRecords = new Dictionary<ulong, List<int>>();

        internal static readonly PerkLedger Ledger = new PerkLedger(Records, OccultTypes.Witch);

        private static Dictionary<ulong, List<int>> Records()
        {
            if (sRecords == null)
            {
                sRecords = WorldStateOwnership.Own("witchPerks", new Dictionary<ulong, List<int>>());
            }
            return sRecords;
        }
    }

    internal static class FairyProgressStore
    {
        [PersistableStatic]
        internal static Dictionary<ulong, List<int>> sRecords = new Dictionary<ulong, List<int>>();

        internal static readonly PerkLedger Ledger = new PerkLedger(Records, OccultTypes.Fairy);

        private static Dictionary<ulong, List<int>> Records()
        {
            if (sRecords == null)
            {
                sRecords = WorldStateOwnership.Own("fairyPerks", new Dictionary<ulong, List<int>>());
            }
            return sRecords;
        }
    }

    internal static class GenieProgressStore
    {
        [PersistableStatic]
        internal static Dictionary<ulong, List<int>> sRecords = new Dictionary<ulong, List<int>>();

        internal static readonly PerkLedger Ledger = new PerkLedger(Records, OccultTypes.Genie, Migrate);

        private const string Marker = "GenieTree15";

        private static bool Migrate(PerkRecord record)
        {
            if (record.TierOf(Marker) > 0) return false;
            int refund = Refund(record, "StolenSecrets", 3)
                + Refund(record, "RawPower", 4)
                + Refund(record, "HomeSweetLamp", 3)
                + Refund(record, "BottledUp", 3)
                + Refund(record, "CushionedFall", 2, 3, 4)
                + Refund(record, "EvenKeel", 4)
                + Refund(record, "Wellspring", 3, 4, 5)
                + Refund(record, "HardLessons", 2, 3, 3)
                + Refund(record, "SilverLining", 3, 3, 4)
                + Refund(record, "FairExchange", 3, 3, 4)
                + Refund(record, "Overdraw", 3, 3, 4)
                + Refund(record, "TemperedMagic", 3, 3, 4)
                + Refund(record, "Unshaken", 3)
                + Refund(record, "ForbiddenLessons", 4)
                + Refund(record, "BindingOath", 4)
                + Refund(record, "Unleashed", 6)
                + Refund(record, "GenieLaw", 6);
            if (record.TierOf("Lampbound") == 0) refund += Refund(record, "SilkenCommand", 4);
            if (record.TierOf("PocketPalace") == 0 && record.TierOf("SilkenCommand") == 0) refund += Refund(record, "HeartsDesire", 4);
            record.SetTier(Marker, 1);
            record.Available = Math.Min(record.Earned, record.Available + refund);
            return true;
        }

        private static int Refund(PerkRecord record, string key, params int[] costs)
        {
            int bought = Math.Min(record.RemoveTier(key), costs.Length);
            int refund = 0;
            for (int tier = 0; tier < bought; tier++) refund += costs[tier];
            return refund;
        }

        private static Dictionary<ulong, List<int>> Records()
        {
            if (sRecords == null)
            {
                sRecords = WorldStateOwnership.Own("geniePerks", new Dictionary<ulong, List<int>>());
            }
            return sRecords;
        }
    }
}
