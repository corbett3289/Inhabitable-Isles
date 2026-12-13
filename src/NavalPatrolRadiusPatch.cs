using System;
using HarmonyLib;
using NavalDLC.GameComponents;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace BLWarsailsInhabitableIslands
{
    [HarmonyPatch(
        typeof(NavalDLCMobilePartyAIModel),
        nameof(NavalDLCMobilePartyAIModel.GetPatrolRadius),
        new[] { typeof(MobileParty), typeof(CampaignVec2) })]
    internal static class NavalPatrolRadiusPatch
    {
        private static readonly Func<MBGameModel<MobilePartyAIModel>, MobilePartyAIModel> GetBaseModel =
            (Func<MBGameModel<MobilePartyAIModel>, MobilePartyAIModel>)AccessTools.PropertyGetter(
                typeof(MBGameModel<MobilePartyAIModel>),
                "BaseModel").CreateDelegate(
                    typeof(Func<MBGameModel<MobilePartyAIModel>, MobilePartyAIModel>));

        [HarmonyPrefix]
        private static bool Prefix(
            NavalDLCMobilePartyAIModel __instance,
            MobileParty mobileParty,
            CampaignVec2 patrolPoint,
            ref float __result)
        {
            if (patrolPoint.IsOnLand ||
                mobileParty == null ||
                !mobileParty.IsLordParty ||
                !mobileParty.IsCurrentlyAtSea ||
                mobileParty.IsBandit ||
                mobileParty.TargetSettlement != null ||
                !patrolPoint.IsValid())
            {
                return true;
            }

            // Point patrols can legitimately lack a settlement. Without one,
            // there is no town threat modifier to apply to the base radius.
            __result = GetBaseModel(__instance).GetPatrolRadius(mobileParty, patrolPoint);
            return false;
        }
    }
}
