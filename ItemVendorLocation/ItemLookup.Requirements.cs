using System;
using System.Collections.Generic;
using System.Linq;
using ItemVendorLocation.Models;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace ItemVendorLocation;

public partial class ItemLookup
{
    private const string SharedFateRewardInstruction = "FATESHOP_REWARD_";
    private const uint FirstQuestId = 65536;

    private readonly ExcelSheet<Quest> _quests = Service.DataManager.GetExcelSheet<Quest>();
    private readonly Dictionary<uint, SharedFateZone> _sharedFateZones = new();
    private readonly Dictionary<uint, int> _sharedFateRankByUnlockLink = new();

    private sealed class SharedFateZone(TerritoryType territory, int maxRank)
    {
        public TerritoryType Territory { get; } = territory;
        public int MaxRank { get; } = maxRank;
        public uint MaxRankUnlockLink { get; set; }
        public Achievement? MaxRankAchievement { get; set; }
    }

    private void BuildSharedFateZones()
    {
        foreach (var progress in Service.DataManager.GetExcelSheet<FateProgressUI>())
        {
            if (progress.Location.RowId != 0 && progress.Location.IsValid)
            {
                _sharedFateZones[progress.Location.RowId] = new(progress.Location.Value, progress.ReqFatesToRank4 > 0 ? 4 : 3);
            }
        }

        foreach (var npcId in Dictionaries.ShbFateShopNpc.Keys)
        {
            ReadSharedFateUnlockLinks(npcId);
        }

        // Shadowbringers zones track their max rank with an unlock link, later expansions with an achievement
        foreach (var (npcId, shopId) in Dictionaries.ShbFateShopNpc)
        {
            if (GetSharedFateZone(npcId) is not { } zone || _specialShops.GetRowOrDefault(shopId) is not { } shop)
            {
                continue;
            }

            foreach (var entry in shop.Item)
            {
                if (_sharedFateRankByUnlockLink.TryGetValue(entry.Quest.RowId, out var rank) && rank == zone.MaxRank)
                {
                    zone.MaxRankUnlockLink = entry.Quest.RowId;
                }
            }
        }

        foreach (var fateShop in _fateShops)
        {
            if (GetSharedFateZone(fateShop.RowId) is not { } zone)
            {
                continue;
            }

            foreach (var shop in fateShop.SpecialShop)
            {
                if (!shop.IsValid)
                {
                    continue;
                }

                foreach (var entry in shop.Value.Item)
                {
                    if (entry.AchievementUnlock.RowId != 0 && entry.AchievementUnlock.ValueNullable is { } achievement)
                    {
                        zone.MaxRankAchievement = achievement;
                    }
                }
            }
        }
    }

    private void ReadSharedFateUnlockLinks(uint npcId)
    {
        if (_eNpcBases.GetRowOrDefault(npcId) is not { } npcBase)
        {
            return;
        }

        foreach (var data in npcBase.ENpcData)
        {
            if (!MatchEventHandlerType(data.RowId, EventHandlerType.CustomTalk) || _customTalks.GetRowOrDefault(data.RowId) is not { } customTalk)
            {
                continue;
            }

            foreach (var script in customTalk.Script)
            {
                // FATESHOP_REWARD_<zone>1 is unlocked at rank 2, FATESHOP_REWARD_<zone>2 at rank 3
                var instruction = script.ScriptInstruction.ExtractText();
                if (instruction.StartsWith(SharedFateRewardInstruction, StringComparison.Ordinal) && char.IsAsciiDigit(instruction[^1]))
                {
                    _sharedFateRankByUnlockLink[script.ScriptArg] = instruction[^1] - '0' + 1;
                }
            }
        }
    }

    private SharedFateZone? GetSharedFateZone(uint npcId)
    {
        return _npcLocations.TryGetValue(npcId, out var location) && _sharedFateZones.TryGetValue(location.TerritoryType, out var zone) ? zone : null;
    }

    private List<Requirement>? GetRequirements(uint unlockLinkOrQuest, RowRef<Achievement> achievement, uint npcId, int gemstoneTraderRank)
    {
        var requirements = new List<Requirement>();

        if (gemstoneTraderRank > 0 && GetSharedFateRequirement(unlockLinkOrQuest, achievement.RowId != 0, npcId, gemstoneTraderRank) is { } sharedFateRequirement)
        {
            requirements.Add(sharedFateRequirement);
        }
        else if (achievement.RowId != 0 && achievement.ValueNullable is { } unlock)
        {
            requirements.Add(new(unlock.Description.ExtractText(), () => GetAchievementStatus(unlock)));
        }

        if (unlockLinkOrQuest >= FirstQuestId && _quests.GetRowOrDefault(unlockLinkOrQuest) is { } quest)
        {
            requirements.Add(new($"Complete the quest \"{quest.Name.ExtractText()}\".", () => GetUnlockStatus(unlockLinkOrQuest)));
        }

        return requirements.Count > 0 ? requirements : null;
    }

    private Requirement? GetSharedFateRequirement(uint unlockLink, bool requiresMaxRank, uint npcId, int shopRank)
    {
        if (GetSharedFateZone(npcId) is not { } zone)
        {
            return GetAllSharedFateZonesRequirement(npcId);
        }

        var hasUnlockLink = _sharedFateRankByUnlockLink.TryGetValue(unlockLink, out var rank);
        if (!hasUnlockLink)
        {
            rank = requiresMaxRank ? zone.MaxRank : shopRank;
        }

        if (rank <= 1)
        {
            return null;
        }

        Func<RequirementStatus> getStatus = hasUnlockLink
            ? () => GetUnlockStatus(unlockLink)
            : () => GetSharedFateRankStatus(zone, rank);

        return new($"Achieve shared FATE rank {rank} in {zone.Territory.PlaceName.Value.Name.ExtractText()}.", getStatus);
    }

    // Gemstone traders in cities only open up once every zone of their expansion is at max rank
    private Requirement? GetAllSharedFateZonesRequirement(uint npcId)
    {
        if (!_npcLocations.TryGetValue(npcId, out var location))
        {
            return null;
        }

        var expansion = location.TerritoryExcel.ExVersion;
        var zones = _sharedFateZones.Values.Where(zone => zone.Territory.ExVersion.RowId == expansion.RowId).ToList();
        if (zones.Count == 0)
        {
            return null;
        }

        return new($"Achieve shared FATE rank {zones[0].MaxRank} in all {expansion.Value.Name.ExtractText()} areas.",
                   () => Requirement.Combine(zones.Select(GetMaxSharedFateRankStatus)));
    }

    private static RequirementStatus GetSharedFateRankStatus(SharedFateZone zone, int rank)
    {
        var maxRankStatus = GetMaxSharedFateRankStatus(zone);
        return rank == zone.MaxRank || maxRankStatus == RequirementStatus.Met ? maxRankStatus : RequirementStatus.Unknown;
    }

    private static RequirementStatus GetMaxSharedFateRankStatus(SharedFateZone zone)
    {
        if (zone.MaxRankUnlockLink != 0)
        {
            return GetUnlockStatus(zone.MaxRankUnlockLink);
        }

        return zone.MaxRankAchievement is { } achievement ? GetAchievementStatus(achievement) : RequirementStatus.Unknown;
    }

    private static RequirementStatus GetAchievementStatus(Achievement achievement)
    {
        if (Service.UnlockState.IsAchievementComplete(achievement))
        {
            return RequirementStatus.Met;
        }

        return Service.UnlockState.IsAchievementListLoaded ? RequirementStatus.NotMet : RequirementStatus.Unknown;
    }

    private static RequirementStatus GetUnlockStatus(uint unlockLinkOrQuest)
    {
        return Service.UnlockState.IsUnlockLinkUnlocked(unlockLinkOrQuest) ? RequirementStatus.Met : RequirementStatus.NotMet;
    }
}
