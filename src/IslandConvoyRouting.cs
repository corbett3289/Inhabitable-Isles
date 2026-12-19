using System.Runtime.CompilerServices;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace BLWarsailsInhabitableIslands
{
    internal static class IslandConvoyRouting
    {
        private const float StalledHours = 2f;
        private const float RetryIntervalHours = 6f;
        private const float StationaryDistanceSquared = 0.0025f;
        private const float DepartureRadiusSquared = 64f;

        private static ConditionalWeakTable<MobileParty, RouteObservation> _observations =
            new ConditionalWeakTable<MobileParty, RouteObservation>();

        internal static bool IsNavalConvoy(MobileParty party)
        {
            // War Sails uses CaravanPartyComponent for both land caravans and convoys.
            return party != null && party.IsCaravan && !party.HasLandNavigationCapability;
        }

        internal static void Reset()
        {
            _observations = new ConditionalWeakTable<MobileParty, RouteObservation>();
        }

        internal static bool IsRejectedRoute(MobileParty party, Settlement destination)
        {
            // Score only this convoy's failed route as unreachable. A moved port or
            // a changed start position can make the same destination reachable again.
            return _observations.TryGetValue(party, out RouteObservation observation) &&
                   observation.RejectedDestination == destination &&
                   CampaignTime.Now < observation.RetryAfter &&
                   (party.Position.ToVec2() - observation.Position).LengthSquared <=
                       StationaryDistanceSquared &&
                   destination.PortPosition.ToVec2() == observation.Port;
        }

        internal static void RecoverStalledRoute(MobileParty party)
        {
            Settlement destination = party.TargetSettlement;
            if (!party.IsCurrentlyAtSea ||
                !party.HasNavalNavigationCapability ||
                party.DefaultBehavior != AiBehavior.GoToSettlement ||
                party.MapEvent != null ||
                party.IsInRaftState ||
                !party.IsPartyTradeActive ||
                party.IsCurrentlyUsedByAQuest ||
                party.Ai == null ||
                party.Ai.IsDisabled ||
                party.Ai.DoNotMakeNewDecisions ||
                party.Ai.IsAlerted ||
                destination == null ||
                destination == party.CurrentSettlement ||
                !destination.IsActive ||
                destination.SiegeEvent?.IsBlockadeActive == true ||
                party.CurrentSettlement?.SiegeEvent?.IsBlockadeActive == true ||
                FactionManager.IsAtWarAgainstFaction(party.MapFaction, destination.MapFaction) ||
                !IsIslandRoute(party, destination))
            {
                return;
            }

            // A short-term flee or other initiative order can pause a valid trade run.
            if (party.ShortTermBehavior != AiBehavior.GoToSettlement &&
                party.ShortTermBehavior != AiBehavior.None)
            {
                return;
            }

            Vec2 position = party.Position.ToVec2();
            Vec2 port = destination.PortPosition.ToVec2();
            CampaignTime now = CampaignTime.Now;
            RouteObservation observation = _observations.GetOrCreateValue(party);
            if (observation.Destination != destination ||
                observation.Port != port ||
                (position - observation.Position).LengthSquared > StationaryDistanceSquared)
            {
                observation.Destination = destination;
                observation.Port = port;
                observation.Position = position;
                observation.StationarySince = now;
                observation.RetryAfter = now;
                observation.HasRetried = false;
                observation.RejectedDestination = null;
                return;
            }

            if (observation.StationarySince.ElapsedHoursUntilNow < StalledHours ||
                now < observation.RetryAfter)
            {
                return;
            }

            observation.RetryAfter = CampaignTime.HoursFromNow(RetryIntervalHours);
            if (!observation.HasRetried &&
                destination.HasPort &&
                IslandSettlementIntegration.TryGetNavalPathDistance(
                    party.Position,
                    destination.PortPosition,
                    out _))
            {
                observation.HasRetried = true;
                observation.RejectedDestination = null;
                // This convoy is already afloat, including while visiting a port.
                party.StartTransitionNextFrameToExitFromPort = false;
                party.SetMoveGoToSettlement(destination, MobileParty.NavigationType.Naval, true);
                return;
            }

            // The route has no sea path or a fresh order did not get it moving.
            // Let the game's caravan behavior select another trade destination.
            observation.RejectedDestination = destination;
            party.SetMoveModeHold();
        }

        internal static bool IsIslandRoute(MobileParty party, Settlement destination)
        {
            if (IslandSettlementIntegration.IsManagedIslandTown(destination) ||
                IslandSettlementIntegration.IsManagedIslandTown(party.CurrentSettlement))
            {
                return true;
            }

            Settlement lastPort = party.LastVisitedSettlement;
            return lastPort?.HasPort == true &&
                   IslandSettlementIntegration.IsManagedIslandTown(lastPort) &&
                   (party.Position.ToVec2() - lastPort.PortPosition.ToVec2()).LengthSquared <=
                       DepartureRadiusSquared;
        }

        private sealed class RouteObservation
        {
            public Settlement Destination;
            public Settlement RejectedDestination;
            public Vec2 Position;
            public Vec2 Port;
            public CampaignTime StationarySince;
            public CampaignTime RetryAfter;
            public bool HasRetried;
        }
    }
}
