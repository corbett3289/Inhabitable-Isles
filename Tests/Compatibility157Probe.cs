using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;

internal static class Compatibility157Probe
{
    private const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    private const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static string[] _directories;
    private static int _assertions;
    private static MethodBase _faultTarget;
    private static bool _faultSeen;
    private static object[] _capturedPatrolRoute;
    private static ConvoyFixture _convoyFixture;

    private static int Main(string[] args)
    {
        if (args.Length != 5) throw new ArgumentException("mode, Isles DLL, resolver paths, PS DLL, PS Fixes DLL required");
        _directories = args[2].Split('|').Where(Directory.Exists).ToArray();
        AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        try { return Run(args); }
        catch (Exception ex) { Console.Error.WriteLine(Unwrap(ex)); return 1; }
        finally { AppDomain.CurrentDomain.AssemblyResolve -= Resolve; }
    }

    private static int Run(string[] args)
    {
        Assembly.LoadFrom(args[3]);
        Assembly fixes = Assembly.LoadFrom(args[4]);
        Assembly module = Assembly.LoadFrom(args[1]);
        Type crafting = module.GetType("BLWarsailsInhabitableIslands.PlayerSettlementCraftingCompatibility", true);
        Type ai = module.GetType("BLWarsailsInhabitableIslands.PlayerSettlementAiCompatibilityPatch", true);
        Type compatibility = module.GetType("BLWarsailsInhabitableIslands.IslandCompatibility", true);
        SetVersions(compatibility, 7, 7);
        string owner = "codex.isles157.probe." + Guid.NewGuid().ToString("N");
        Harmony core = new Harmony(owner);
        try
        {
            if (args[0] == "wrong-player")
            {
                Check(!(bool)Call(crafting, "Install", core), "modified PS file rejected");
                Check(!Ready(crafting), "modified PS cannot qualify for release");
                Check(!Owned(owner + ".crafting").Any(), "modified PS installs no crafting patch");
            }
            else if (args[0] == "wrong-fixes")
            {
                object[] gate = { null };
                Check(!(bool)ai.GetMethod("ShouldApply", Static).Invoke(null, gate), "modified Fixes rejected");
                Check(!Ready(ai), "modified Fixes cannot qualify for release");
            }
            else
            {
                Check(args[0] == "valid", "recognized probe mode");
                TestRegistration(module);
                SetVersions(compatibility, 6, 7);
                Check(!(bool)Call(crafting, "Install", core), "old game version rejected");
                Check(!Ready(crafting), "wrong game is not release ready");
                SetVersions(compatibility, 7, 6);
                Check(!(bool)Call(crafting, "Install", core), "old DLC version rejected");
                Check(!Ready(crafting), "wrong DLC is not release ready");
                object[] wrongAi = { null };
                Check(!(bool)ai.GetMethod("ShouldApply", Static).Invoke(null, wrongAi), "AI rejects wrong DLC");
                Check(!Ready(ai), "wrong AI runtime is not release ready");
                SetVersions(compatibility, 7, 7);
                Check(!(bool)Call(crafting, "Install", new object[] { null }), "null core owner rejected");
                Check(!Ready(crafting), "missing owner is not release ready");
                TestCraftingPatches(crafting, core, owner);
                TestAiPatch(ai, fixes, core, owner);
                TestNavalPatrols(module, core, owner);
                TestNavalConvoys(module, core, owner);
            }
            Console.WriteLine("1.5.7 " + args[0] + " verification passed: " + _assertions + " assertions.");
            Console.WriteLine("Native managed movement setters were exercised with map/time fixtures; no campaign or engine scene was started.");
            return 0;
        }
        finally
        {
            _faultTarget = null;
            Call(crafting, "Shutdown");
            core.UnpatchAll(owner);
            core.UnpatchAll(owner + ".fault");
            core.UnpatchAll(owner + ".crafting");
        }
    }

    private static void TestCraftingPatches(Type crafting, Harmony core, string owner)
    {
        string craftingOwner = owner + ".crafting";
        Check((bool)Call(crafting, "Install", core), "both crafting patches install");
        Check(Ready(crafting) && (bool)Call(crafting, "VerifyApplied"), "both crafting patches verified");
        MethodBase[] targets = Owned(craftingOwner);
        Check(targets.Length == 2, "exactly two crafting callers owned");
        foreach (MethodBase target in targets)
            Check(Harmony.GetPatchInfo(target).Transpilers.Count(p => p.owner == craftingOwner) == 1,
                "one redirect on " + target.Name);
        Check((bool)Call(crafting, "Install", core), "repeat install succeeds");
        Check(Owned(craftingOwner).Length == 2, "repeat install creates no duplicate target");
        foreach (MethodBase target in targets)
        {
            core.Unpatch(target, HarmonyPatchType.Transpiler, craftingOwner);
            Check(!Ready(crafting) && !(bool)Call(crafting, "VerifyApplied"), "one missing caller blocks release: " + target.Name);
            Check((bool)Call(crafting, "Install", core) && Ready(crafting), "incomplete set is reinstalled atomically");
        }
        Call(crafting, "Shutdown");
        Call(crafting, "Shutdown");
        Check(!Owned(craftingOwner).Any() && !Ready(crafting), "double shutdown removes both callers and readiness");

        // Inject a failure in the second actual Harmony installation. This is
        // confined to this fixture process and verifies first-call rollback.
        MethodInfo harmonyPatch = typeof(Harmony).GetMethods().Single(m => m.Name == "Patch" &&
            m.GetParameters().Length == 5 && m.GetParameters()[0].ParameterType == typeof(MethodBase));
        Harmony fault = new Harmony(owner + ".fault");
        fault.Patch(harmonyPatch, prefix: new HarmonyMethod(typeof(Compatibility157Probe), nameof(FailSecondPatch)));
        try
        {
            _faultSeen = false;
            _faultTarget = targets.Single(t => t.Name != "OnLoad");
            Check(!(bool)Call(crafting, "Install", core), "second install failure is contained");
            Check(_faultSeen, "fault reached second crafting caller");
            Check(!Owned(craftingOwner).Any() && !Ready(crafting), "partial first-caller install rolled back");
        }
        finally { _faultTarget = null; fault.UnpatchAll(fault.Id); }
        Check((bool)Call(crafting, "Install", core) && Ready(crafting), "reinstall after rollback succeeds");
        Call(crafting, "Shutdown");
        Check(!Owned(craftingOwner).Any(), "final crafting teardown clean");
    }

    private static void FailSecondPatch(MethodBase original)
    {
        if (_faultTarget != null && Same(original, _faultTarget))
        {
            _faultSeen = true;
            _faultTarget = null;
            throw new InvalidOperationException("fixture second caller failure");
        }
    }

    private static void TestAiPatch(Type ai, Assembly fixes, Harmony core, string owner)
    {
        object[] gate = { null };
        Check((bool)ai.GetMethod("ShouldApply", Static).Invoke(null, gate), "recognized AI redirect required");
        Check(!Ready(ai), "AI cannot qualify before install");
        core.CreateClassProcessor(ai).Patch();
        Check((bool)Call(ai, "VerifyApplied", core) && Ready(ai), "actual AI caller ownership verified");
        MethodBase target = fixes.GetType("PlayerSettlementFixes.PlayerBuiltFortificationAiFix", true)
            .GetMethod("TryAddPlayerBuiltSiegeScores", Static);
        Check(Harmony.GetPatchInfo(target).Transpilers.Count(p => p.owner == owner) == 1, "one AI caller redirect");
        core.Unpatch(target, HarmonyPatchType.Transpiler, owner);
        Check(!(bool)Call(ai, "VerifyApplied", core) && !Ready(ai), "removed AI patch blocks readiness");
        Check((bool)ai.GetMethod("ShouldApply", Static).Invoke(null, gate), "AI revalidation succeeds");
        core.CreateClassProcessor(ai).Patch();
        Check((bool)Call(ai, "VerifyApplied", core), "AI reinstall verifies");
        core.UnpatchAll(owner);
        Check(!(bool)Call(ai, "VerifyApplied", core), "AI final teardown clean");
    }

    private static void TestNavalPatrols(Assembly module, Harmony core, string owner)
    {
        Assembly campaign = Assembly.Load("TaleWorlds.CampaignSystem");
        Type partyType = campaign.GetType("TaleWorlds.CampaignSystem.Party.MobileParty", true);
        Type settlementType = campaign.GetType("TaleWorlds.CampaignSystem.Settlements.Settlement", true);
        Type positionType = campaign.GetType("TaleWorlds.CampaignSystem.CampaignVec2", true);
        Type baseType = campaign.GetType("TaleWorlds.CampaignSystem.GameComponents.DefaultMobilePartyAIModel", true);
        Type navalType = Assembly.Load("NavalDLC").GetType("NavalDLC.GameComponents.NavalDLCMobilePartyAIModel", true);
        object model = Activator.CreateInstance(navalType);
        navalType.GetMethod("Initialize").Invoke(model, new[] { Activator.CreateInstance(baseType) });
        object party = FormatterServices.GetUninitializedObject(partyType);
        object sea = Activator.CreateInstance(positionType);
        object land = Activator.CreateInstance(positionType);
        SetField(land, "IsOnLand", true);
        SetField(party, "<IsLordParty>k__BackingField", true);
        SetField(party, "_isCurrentlyAtSea", true);
        MethodInfo radius = navalType.GetMethod("GetPatrolRadius", new[] { partyType, positionType });
        Harmony fixtures = new Harmony(owner + ".patrol-fixtures");
        try
        {
            // Simulate an already validated coordinate without an engine map.
            fixtures.Patch(positionType.GetMethod("IsValid"),
                prefix: new HarmonyMethod(typeof(Compatibility157Probe), nameof(ValidFixturePosition)));
            bool crashed = false;
            try { radius.Invoke(model, new[] { party, sea }); }
            catch (TargetInvocationException ex) when (ex.InnerException is NullReferenceException) { crashed = true; }
            Check(crashed, "stock sea lord point patrol dereferences a missing settlement");

            Type patch = module.GetType("BLWarsailsInhabitableIslands.NavalPatrolRadiusPatch", true);
            core.CreateClassProcessor(patch).Patch();
            Check((float)radius.Invoke(model, new[] { party, sea }) == 0f, "patched sea point patrol uses default base radius");

            fixtures.Patch(baseType.GetMethod("GetPatrolRadius"),
                prefix: new HarmonyMethod(typeof(Compatibility157Probe), nameof(FixtureBaseRadius)));
            Check((float)radius.Invoke(model, new[] { party, sea }) == 20f, "patched sea point patrol preserves a custom base radius");
            Check((float)radius.Invoke(model, new[] { party, land }) == 20f, "land point still uses native base path");
            SetField(party, "_isCurrentlyAtSea", false);
            Check((float)radius.Invoke(model, new[] { party, sea }) == 0f, "lord on land keeps the native water radius rule");
            SetField(party, "_isCurrentlyAtSea", true);

            // Both factions are null in this fixture, so native scaling uses
            // the settlement threat and applies a 0.75 multiplier at threat 1.
            fixtures.Patch(partyType.GetProperty("MapFaction").GetGetMethod(),
                prefix: new HarmonyMethod(typeof(Compatibility157Probe), nameof(SkipFixtureMethod)));
            object settlement = FormatterServices.GetUninitializedObject(settlementType);
            SetField(settlement, "<NearbyNavalThreatIntensity>k__BackingField", 1f);
            SetField(party, "_targetSettlement", settlement);
            Check((float)radius.Invoke(model, new[] { party, sea }) == 15f, "targeted naval patrol retains native threat scaling");

            core.CreateClassProcessor(module.GetType("BLWarsailsInhabitableIslands.IslandPatrolSettlementCommandPatch", true)).Patch();
            core.CreateClassProcessor(module.GetType("BLWarsailsInhabitableIslands.IslandPatrolPointCommandPatch", true)).Patch();
            Type controller = module.GetType("BLWarsailsInhabitableIslands.IslandTravelController", true);
            object patrol = Enum.Parse(partyType.GetProperty("DefaultBehavior", Instance).PropertyType, "PatrolAroundPoint");
            object naval = Enum.Parse(partyType.GetProperty("DesiredAiNavigationType", Instance).PropertyType, "Naval");
            SetField(settlement, "<PortPosition>k__BackingField", sea);
            SetField(settlement, "<GatePosition>k__BackingField", land);
            SetField(party, "_targetSettlement", null);
            MethodInfo handleMove = controller.GetMethod("TryHandleMove", Static);
            fixtures.Patch(handleMove,
                prefix: new HarmonyMethod(typeof(Compatibility157Probe), nameof(CapturePatrolRoute)));
            partyType.GetMethod("SetMovePatrolAroundSettlement").Invoke(party, new[] { settlement, naval, true });
            fixtures.Unpatch(handleMove, HarmonyPatchType.Prefix, fixtures.Id);
            object[] route = _capturedPatrolRoute;
            Check(route != null && ReferenceEquals(route[0], party) && Equals(route[1], sea) &&
                Equals(route[2], naval) && Equals(route[3], patrol) &&
                ReferenceEquals(route[4], settlement) && (bool)route[6],
                "settlement patrol forwards its port and town before the native point command");

            fixtures.Patch(partyType.GetProperty("IsMainParty", Instance).GetGetMethod(true),
                prefix: new HarmonyMethod(typeof(Compatibility157Probe), nameof(SkipFixtureMethod)));
            Type aiType = campaign.GetType("TaleWorlds.CampaignSystem.Party.MobilePartyAi", true);
            SetField(party, "<Ai>k__BackingField", FormatterServices.GetUninitializedObject(aiType));
            object context = Activator.CreateInstance(controller.GetNestedType("TravelContext", BindingFlags.NonPublic), true);
            SetField(context, "Party", route[0]);
            SetField(context, "FinalTarget", route[1]);
            SetField(context, "FinalNavigationType", route[2]);
            SetField(context, "FinalBehavior", route[3]);
            SetField(context, "FinalSettlement", route[4]);
            SetField(context, "IsTargetingPort", route[6]);
            Call(controller, "ResumeOriginalBehavior", context);
            Check(ReferenceEquals(partyType.GetProperty("TargetSettlement").GetValue(party), settlement) &&
                (bool)partyType.GetProperty("IsTargetingPort").GetValue(party) &&
                Equals(partyType.GetProperty("DefaultBehavior", Instance).GetValue(party), patrol),
                "resumed island patrol restores its settlement and port through the native command");
        }
        finally
        {
            _capturedPatrolRoute = null;
            core.UnpatchAll(owner);
            fixtures.UnpatchAll(fixtures.Id);
        }
    }

    private static void SetField(object instance, string name, object value) =>
        instance.GetType().GetField(name, Instance).SetValue(instance, value);

    private static void TestNavalConvoys(Assembly module, Harmony core, string owner)
    {
        using (var fixture = new ConvoyFixture(module, core, owner))
        {
            _convoyFixture = fixture;
            try
            {
                Check((bool)Call(fixture.Routing, "IsNavalConvoy", fixture.Party), "naval-only native caravan is identified as a convoy");
                SetField(fixture.Party, "<HasLandNavigationCapability>k__BackingField", true);
                Check(!(bool)Call(fixture.Routing, "IsNavalConvoy", fixture.Party), "land-capable caravan is not a naval-only convoy");
                SetField(fixture.Party, "<HasLandNavigationCapability>k__BackingField", false);
                SetField(fixture.Party, "<IsCaravan>k__BackingField", false);
                Check(!(bool)Call(fixture.Routing, "IsNavalConvoy", fixture.Party), "non-caravan is not classified as a convoy");
                SetField(fixture.Party, "<IsCaravan>k__BackingField", true);

                Check((bool)Call(fixture.Integration, "IsManagedIslandTown", fixture.IslandTown), "fixture is a real managed island town");
                Check(!(bool)Call(fixture.Integration, "IsManagedIslandTown", fixture.MainlandTown), "fixture mainland town is outside managed islands");
                fixture.GoTo(fixture.IslandTown, fixture.All, false);
                fixture.CheckNativeDestination(fixture.IslandTown, "inbound island convoy");
                SetField(fixture.Party, "_currentSettlement", fixture.IslandTown);
                // A native convoy can remain afloat while visiting a port.
                fixture.GoTo(fixture.MainlandTown, fixture.All, false);
                fixture.CheckNativeDestination(fixture.MainlandTown, "outbound island convoy");
                SetField(fixture.Party, "_currentSettlement", null);

                int normalized = fixture.Normalizations;
                fixture.PartyType.GetMethod("SetMoveGoToPoint").Invoke(fixture.Party, new[] { fixture.Sea, fixture.Naval });
                Check(fixture.Normalizations == normalized &&
                    Equals(fixture.PartyType.GetField("MoveTargetPoint", Instance).GetValue(fixture.Party), fixture.Sea) &&
                    Equals(fixture.PartyType.GetProperty("DesiredAiNavigationType", Instance).GetValue(fixture.Party), fixture.Naval),
                    "point interception leaves a naval-only convoy's native water target and navigation unchanged");
                object goToPoint = Enum.Parse(fixture.BehaviorType, "GoToPoint");
                Check(!(bool)Call(fixture.Controller, "TryHandleMove", fixture.Party, fixture.Sea, fixture.Naval,
                    goToPoint, null, null, false) && fixture.Normalizations == normalized,
                    "controller interception rejects naval-only convoys before imported-land normalization");

                fixture.RouteAvailable = true;
                fixture.PathCalls = 0;
                object[] score = fixture.Score(fixture.IslandTown);
                Check(Equals(score[3], fixture.Naval) && (float)score[4] == fixture.PathDistance && fixture.PathCalls == 1,
                    "inbound convoy score uses the actual sea path and Naval navigation");
                SetField(fixture.Party, "_currentSettlement", fixture.IslandTown);
                fixture.PathCalls = 0;
                score = fixture.Score(fixture.MainlandTown);
                Check(Equals(score[3], fixture.Naval) && (float)score[4] == fixture.PathDistance && fixture.PathCalls == 1,
                    "outbound convoy score from a managed island uses the actual sea path");
                fixture.NativeScoreAvailable = true;
                fixture.PathCalls = 0;
                score = fixture.Score(fixture.MainlandTown);
                Check(Equals(score[3], fixture.Naval) && (float)score[4] == 12f && !(bool)score[5] && fixture.PathCalls == 0,
                    "valid native sea score survives and an afloat convoy does not depart from land again");
                fixture.NativeScoreAvailable = false;
                fixture.RouteAvailable = false;
                fixture.PathCalls = 0;
                score = fixture.Score(fixture.MainlandTown);
                Check(Equals(score[3], fixture.None) && (float)score[4] == float.MaxValue && fixture.PathCalls == 1 &&
                    fixture.EstimatedDistances == 0,
                    "unreachable outbound convoy gets no estimated All navigation fallback");
                SetField(fixture.Party, "_currentSettlement", null);
                fixture.PathCalls = 0;
                score = fixture.Score(fixture.IslandTown);
                Check(Equals(score[3], fixture.None) && (float)score[4] == float.MaxValue && fixture.PathCalls == 1 &&
                    fixture.EstimatedDistances == 0,
                    "unreachable inbound convoy stays unreachable through the score postfix");

                TestStalledConvoy(fixture);
                fixture.CheckPreservedPort();
            }
            finally { _convoyFixture = null; }
        }
    }

    private static void TestStalledConvoy(ConvoyFixture fixture)
    {
        fixture.ResetRecovery(100f);
        object stationaryStart = fixture.Now;
        Call(fixture.Routing, "RecoverStalledRoute", fixture.Party);
        fixture.SetHours(101.99f);
        fixture.CheckElapsed(stationaryStart, 1.98f, 2f);
        Call(fixture.Routing, "RecoverStalledRoute", fixture.Party);
        Check(fixture.PathCalls == 0 && fixture.NativeOrders == 0,
            "stationary convoy is not retried before two campaign hours (paths=" + fixture.PathCalls + ", orders=" + fixture.NativeOrders + ")");
        fixture.SetHours(102f);
        Call(fixture.Routing, "RecoverStalledRoute", fixture.Party);
        Check(fixture.PathCalls == 1 && fixture.NativeOrders == 1,
            "two-hour stall retries a reachable route exactly once");
        fixture.CheckNativeDestination(fixture.IslandTown, "stalled convoy retry");
        fixture.SetHours(103f);
        Call(fixture.Routing, "RecoverStalledRoute", fixture.Party);
        Check(fixture.PathCalls == 1 && fixture.NativeOrders == 1,
            "convoy recovery honors the six-hour retry cooldown");
        fixture.SetHours(108f);
        Call(fixture.Routing, "RecoverStalledRoute", fixture.Party);
        Check(fixture.PathCalls == 1 && fixture.NativeOrders == 1 &&
            Equals(fixture.PartyType.GetProperty("DefaultBehavior", Instance).GetValue(fixture.Party), Enum.Parse(fixture.BehaviorType, "Hold")) &&
            (bool)Call(fixture.Routing, "IsRejectedRoute", fixture.Party, fixture.IslandTown),
            "persistent stall after a reachable retry holds and temporarily rejects the route without retrying forever");

        fixture.ResetRecovery(200f);
        Call(fixture.Routing, "RecoverStalledRoute", fixture.Party);
        fixture.SetHours(201.5f);
        SetField(fixture.Party, "_position", fixture.Position(104.1f, 100f, false));
        Call(fixture.Routing, "RecoverStalledRoute", fixture.Party);
        fixture.SetHours(202f);
        Call(fixture.Routing, "RecoverStalledRoute", fixture.Party);
        Check(fixture.PathCalls == 0 && fixture.NativeOrders == 0,
            "measurable convoy movement restarts the stationary timer");

        fixture.ResetRecovery(300f);
        fixture.RouteAvailable = false;
        Call(fixture.Routing, "RecoverStalledRoute", fixture.Party);
        fixture.SetHours(302f);
        Call(fixture.Routing, "RecoverStalledRoute", fixture.Party);
        Check(fixture.PathCalls == 1 && fixture.NativeOrders == 0 &&
            Equals(fixture.PartyType.GetProperty("DefaultBehavior", Instance).GetValue(fixture.Party), Enum.Parse(fixture.BehaviorType, "Hold")),
            "unreachable stalled convoy holds instead of retrying a fabricated land route");
        Check((bool)Call(fixture.Routing, "IsRejectedRoute", fixture.Party, fixture.IslandTown),
            "failed convoy destination is temporarily rejected");
        Check(!(bool)Call(fixture.Routing, "IsRejectedRoute", fixture.Party, fixture.MainlandTown),
            "rejection applies only to the failed destination");
        SetField(fixture.IslandTown, "<PortPosition>k__BackingField", fixture.Position(104.1f, 100f, false));
        Check(!(bool)Call(fixture.Routing, "IsRejectedRoute", fixture.Party, fixture.IslandTown),
            "moving the rejected destination port makes the route eligible immediately");
        SetField(fixture.IslandTown, "<PortPosition>k__BackingField", fixture.Sea);
        fixture.SetHours(308f);
        Check(!(bool)Call(fixture.Routing, "IsRejectedRoute", fixture.Party, fixture.IslandTown),
            "failed convoy destination becomes eligible after the retry interval");
    }

    private sealed class ConvoyFixture : IDisposable
    {
        internal readonly Type PartyType, BehaviorType, Controller, Integration, Routing;
        internal readonly object Party, IslandTown, MainlandTown, Sea, Land, Naval, All, None;
        internal int Normalizations, PathCalls, EstimatedDistances, NativeOrders, ShoreRoutes;
        internal bool RouteAvailable = true, NativeScoreAvailable;
        internal readonly float PathDistance = 37f;
        internal object Now;
        internal object CampaignFixture, MapSceneFixture;
        internal long Ticks;
        private readonly Type _positionType, _timeType, _vecType;
        private readonly MethodInfo _score;
        private readonly Harmony _fixtures, _core;
        private readonly string _owner;
        private readonly System.Collections.IList _islands;
        private readonly object[] _previousIslands;
        private readonly long _previousTicksPerHour;

        internal ConvoyFixture(Assembly module, Harmony core, string owner)
        {
            _core = core;
            _owner = owner;
            _fixtures = new Harmony(owner + ".convoy-fixtures");
            Assembly campaign = Assembly.Load("TaleWorlds.CampaignSystem");
            PartyType = campaign.GetType("TaleWorlds.CampaignSystem.Party.MobileParty", true);
            BehaviorType = campaign.GetType("TaleWorlds.CampaignSystem.Party.AiBehavior", true);
            Type settlementType = campaign.GetType("TaleWorlds.CampaignSystem.Settlements.Settlement", true);
            _positionType = campaign.GetType("TaleWorlds.CampaignSystem.CampaignVec2", true);
            _timeType = campaign.GetType("TaleWorlds.CampaignSystem.CampaignTime", true);
            // CampaignTime.Initialize normally supplies this from the campaign
            // model. A headless fixture needs a nonzero hour conversion too.
            FieldInfo ticksPerHour = _timeType.GetField("TimeTicksPerHour", Static);
            _previousTicksPerHour = (long)ticksPerHour.GetValue(null);
            ticksPerHour.SetValue(null, 60000L);
            _vecType = Assembly.Load("TaleWorlds.Library").GetType("TaleWorlds.Library.Vec2", true);
            Type navigation = PartyType.GetProperty("DesiredAiNavigationType", Instance).PropertyType;
            Naval = Enum.Parse(navigation, "Naval"); All = Enum.Parse(navigation, "All"); None = Enum.Parse(navigation, "None");
            Controller = module.GetType("BLWarsailsInhabitableIslands.IslandTravelController", true);
            Integration = module.GetType("BLWarsailsInhabitableIslands.IslandSettlementIntegration", true);
            Routing = module.GetType("BLWarsailsInhabitableIslands.IslandConvoyRouting", true);
            Sea = Position(104f, 100f, false); Land = Position(100f, 100f, true);
            Party = FormatterServices.GetUninitializedObject(PartyType);
            Type aiType = campaign.GetType("TaleWorlds.CampaignSystem.Party.MobilePartyAi", true);
            object ai = FormatterServices.GetUninitializedObject(aiType);
            SetField(ai, "_mobileParty", Party);
            SetField(Party, "<Ai>k__BackingField", ai);
            SetField(Party, "<IsCaravan>k__BackingField", true);
            SetField(Party, "<HasLandNavigationCapability>k__BackingField", false);
            SetField(Party, "<IsPartyTradeActive>k__BackingField", true);
            SetField(Party, "_isCurrentlyAtSea", true);
            SetField(Party, "_position", Sea);
            IslandTown = Town(settlementType, campaign, "player_settlement_convoy_fixture", Land, Sea);
            MainlandTown = Town(settlementType, campaign, "town_convoy_fixture", Position(200f, 200f, true), Position(204f, 200f, false));
            Type overlay = module.GetType("BLWarsailsInhabitableIslands.IslandNavMeshOverlay", true);
            _islands = (System.Collections.IList)overlay.GetField("_activeIslands", Static).GetValue(null);
            _previousIslands = _islands.Cast<object>().ToArray();
            _islands.Clear();
            Type island = module.GetType("BLWarsailsInhabitableIslands.IslandRecord", true);
            _islands.Add(Activator.CreateInstance(island, new object[] { "convoy_fixture", "Fixture", Vector(100f, 100f),
                Vector(1f, 0f), Vector(0f, 1f), 10f, 10f, 1f, 1 }));

            _convoyFixture = this;
            Patch(_positionType.GetMethod("IsValid"), nameof(ValidFixturePosition));
            Patch(PartyType.GetProperty("HasNavalNavigationCapability", Instance).GetGetMethod(true), nameof(ValidFixturePosition));
            Patch(PartyType.GetProperty("IsMainParty", Instance).GetGetMethod(true), nameof(SkipFixtureMethod));
            Patch(PartyType.GetProperty("MapEvent", Instance).GetGetMethod(true), nameof(SkipFixtureMethod));
            Patch(PartyType.GetProperty("MapFaction", Instance).GetGetMethod(true), nameof(SkipFixtureMethod));
            Patch(settlementType.GetProperty("MapFaction", Instance).GetGetMethod(true), nameof(SkipFixtureMethod));
            foreach (string name in new[] { "IsDisabled", "DoNotMakeNewDecisions", "IsAlerted" })
                Patch(aiType.GetProperty(name, Instance).GetGetMethod(true), nameof(SkipFixtureMethod));
            Patch(campaign.GetType("TaleWorlds.CampaignSystem.FactionManager", true).GetMethod("IsAtWarAgainstFaction", Static), nameof(SkipFixtureMethod));
            Patch(PartyType.GetMethod("RecalculateShortTermBehavior", Instance), nameof(SkipFixtureMethod));
            Patch(PartyType.GetMethod("SetShortTermBehavior", Instance), nameof(SkipFixtureMethod));
            Patch(Controller.GetMethod("IsCampaignMapReady", Static), nameof(ValidFixturePosition));
            Patch(Controller.GetMethod("TryNormalizeImportedLandTarget", Static), nameof(NormalizeConvoyFixture));
            Patch(Controller.GetMethod("TryGetIslandDistance", Static), nameof(EstimateConvoyFixture));
            Patch(Integration.GetMethod("TryResolveNavalPosition", Static), nameof(ResolveConvoyFixture));
            Patch(Integration.GetMethod("TryGetNavalPathDistance", Static), nameof(PathConvoyFixture));
            Patch(_timeType.GetProperty("CurrentTicks", Static).GetGetMethod(true), nameof(ConvoyTicks));
            MethodInfo clock = typeof(Compatibility157Probe).GetMethod(nameof(ConvoyNow), Static).MakeGenericMethod(_timeType);
            _fixtures.Patch(_timeType.GetProperty("Now", Static).GetGetMethod(true), prefix: new HarmonyMethod(clock));
            _fixtures.Patch(PartyType.GetMethod("SetMoveGoToSettlement"), postfix: new HarmonyMethod(typeof(Compatibility157Probe), nameof(CountNativeConvoyOrder)));
            foreach (string patch in new[] { "IslandMoveCommandPatch", "IslandGoToSettlementCommandPatch", "IslandSettlementNavigationScorePatch" })
                core.CreateClassProcessor(module.GetType("BLWarsailsInhabitableIslands." + patch, true)).Patch();
            _score = campaign.GetType("Helpers.AiHelper", true).GetMethod("GetBestNavigationTypeAndAdjustedDistanceOfSettlementForMobileParty", Static);
            // The real Isles prefix and postfix run around this native-map
            // boundary. Its deterministic result avoids starting a map scene.
            _fixtures.Patch(_score, prefix: new HarmonyMethod(typeof(Compatibility157Probe), nameof(NativeConvoyScore)) { priority = Priority.Last });
            Patch(campaign.GetType("TaleWorlds.CampaignSystem.Campaign", true).GetProperty("MapDiagonal", Static).GetGetMethod(true), nameof(ConvoyMapDiagonal));
            SetHours(0f);
        }

        internal object Position(float x, float y, bool land)
        {
            object value = Activator.CreateInstance(_positionType);
            SetField(value, "_position", Vector(x, y));
            SetField(value, "IsOnLand", land);
            SetField(value, "_isPositionCacheValid", true);
            return value;
        }
        private object Vector(float x, float y) => Activator.CreateInstance(_vecType, new object[] { x, y });
        private object Town(Type settlementType, Assembly campaign, string id, object land, object sea)
        {
            object value = FormatterServices.GetUninitializedObject(settlementType);
            settlementType.GetProperty("StringId", Instance).GetSetMethod(true).Invoke(value, new object[] { id });
            SetField(value, "Town", FormatterServices.GetUninitializedObject(campaign.GetType("TaleWorlds.CampaignSystem.Settlements.Town", true)));
            SetField(value, "_position", land);
            SetField(value, "<GatePosition>k__BackingField", land);
            SetField(value, "<PortPosition>k__BackingField", sea);
            SetField(value, "<HasPort>k__BackingField", true);
            SetField(value, "<IsActive>k__BackingField", true);
            return value;
        }
        private void Patch(MethodBase method, string prefix) =>
            _fixtures.Patch(method, prefix: new HarmonyMethod(typeof(Compatibility157Probe), prefix));
        internal void GoTo(object town, object navigation, bool port) =>
            PartyType.GetMethod("SetMoveGoToSettlement").Invoke(Party, new[] { town, navigation, port });
        internal void CheckNativeDestination(object town, string label)
        {
            object port = town.GetType().GetProperty("PortPosition", Instance).GetValue(town);
            Check(ReferenceEquals(PartyType.GetProperty("TargetSettlement", Instance).GetValue(Party), town) &&
                (bool)PartyType.GetProperty("IsTargetingPort", Instance).GetValue(Party) &&
                Equals(PartyType.GetField("MoveTargetPoint", Instance).GetValue(Party), port) &&
                Equals(PartyType.GetProperty("TargetPosition", Instance).GetValue(Party), port) &&
                Equals(PartyType.GetProperty("DesiredAiNavigationType", Instance).GetValue(Party), Naval),
                label + " retains the native settlement setter's target, port point and Naval navigation");
        }
        internal object[] Score(object town)
        {
            object[] args = { Party, town, true, None, float.MaxValue, false };
            _score.Invoke(null, args);
            return args;
        }
        internal void SetHours(float hours)
        {
            Now = _timeType.GetMethod("Hours", Static).Invoke(null, new object[] { hours });
            Ticks = (long)_timeType.GetField("_numTicks", Instance).GetValue(Now);
        }
        internal void CheckElapsed(object start, float lower, float upper)
        {
            float elapsed = (float)_timeType.GetProperty("ElapsedHoursUntilNow", Instance).GetValue(start);
            Check(elapsed > lower && elapsed < upper, "native fixture clock elapsed=" + elapsed + ", ticks=" + Ticks);
        }
        internal void ResetRecovery(float hours)
        {
            Call(Routing, "Reset");
            SetHours(hours);
            SetField(Party, "_position", Sea);
            SetField(Party, "_currentSettlement", null);
            SetField(Party, "_targetSettlement", IslandTown);
            SetField(Party, "_defaultBehavior", Enum.Parse(BehaviorType, "GoToSettlement"));
            SetField(Party, "<ShortTermBehavior>k__BackingField", Enum.Parse(BehaviorType, "None"));
            RouteAvailable = true;
            PathCalls = NativeOrders = 0;
        }
        internal void CheckPreservedPort()
        {
            Assembly campaign = PartyType.Assembly;
            Type campaignType = campaign.GetType("TaleWorlds.CampaignSystem.Campaign", true);
            CampaignFixture = FormatterServices.GetUninitializedObject(campaignType);
            MapSceneFixture = FormatterServices.GetUninitializedObject(Assembly.Load("SandBox").GetType("SandBox.MapScene", true));
            MethodInfo current = typeof(Compatibility157Probe).GetMethod(nameof(ConvoyCampaign), Static).MakeGenericMethod(campaignType);
            _fixtures.Patch(campaignType.GetProperty("Current", Static).GetGetMethod(true), prefix: new HarmonyMethod(current));
            PropertyInfo scene = campaignType.GetProperty("MapSceneWrapper", Instance);
            MethodInfo map = typeof(Compatibility157Probe).GetMethod(nameof(ConvoyMapScene), Static).MakeGenericMethod(scene.PropertyType);
            _fixtures.Patch(scene.GetGetMethod(true), prefix: new HarmonyMethod(map));
            Type overlay = Integration.Assembly.GetType("BLWarsailsInhabitableIslands.IslandNavMeshOverlay", true);
            Patch(overlay.GetMethod("TryGetShoreRoute", Static), nameof(ConvoyShoreFallback));
            object original = IslandTown.GetType().GetProperty("PortPosition", Instance).GetValue(IslandTown);
            Call(Integration, "RepairPort", IslandTown, _islands[0]);
            Check(ShoreRoutes == 0 && Equals(IslandTown.GetType().GetProperty("PortPosition", Instance).GetValue(IslandTown), original),
                "port repair preserves a valid selected water port without asking for a different shore fallback");
        }
        public void Dispose()
        {
            Call(Routing, "Reset");
            _core.UnpatchAll(_owner);
            _fixtures.UnpatchAll(_fixtures.Id);
            _islands.Clear();
            foreach (object island in _previousIslands) _islands.Add(island);
            _timeType.GetField("TimeTicksPerHour", Static).SetValue(null, _previousTicksPerHour);
        }
    }

    private static bool NormalizeConvoyFixture(object[] __args, ref bool __result)
    {
        _convoyFixture.Normalizations++;
        __args[1] = _convoyFixture.Land;
        __result = true;
        return false;
    }
    private static bool EstimateConvoyFixture(object[] __args, ref bool __result)
    {
        _convoyFixture.EstimatedDistances++;
        __args[2] = 1f;
        __result = true;
        return false;
    }
    private static bool ResolveConvoyFixture(object[] __args, ref bool __result)
    {
        __args[1] = __args[0];
        __result = true;
        return false;
    }
    private static bool PathConvoyFixture(object[] __args, ref bool __result)
    {
        _convoyFixture.PathCalls++;
        __args[2] = _convoyFixture.PathDistance;
        __result = _convoyFixture.RouteAvailable;
        return false;
    }
    private static void CountNativeConvoyOrder() => _convoyFixture.NativeOrders++;
    private static bool NativeConvoyScore(object[] __args)
    {
        __args[3] = _convoyFixture.NativeScoreAvailable ? _convoyFixture.Naval : _convoyFixture.None;
        __args[4] = _convoyFixture.NativeScoreAvailable ? 12f : float.MaxValue;
        __args[5] = true;
        return false;
    }
    private static bool ConvoyMapDiagonal(ref float __result) { __result = 1000f; return false; }
    private static bool ConvoyTicks(ref long __result) { __result = _convoyFixture.Ticks; return false; }
    private static bool ConvoyNow<T>(ref T __result) { __result = (T)_convoyFixture.Now; return false; }
    private static bool ConvoyCampaign<T>(ref T __result) { __result = (T)_convoyFixture.CampaignFixture; return false; }
    private static bool ConvoyMapScene<T>(ref T __result) { __result = (T)_convoyFixture.MapSceneFixture; return false; }
    private static bool ConvoyShoreFallback(object[] __args, ref bool __result)
    {
        _convoyFixture.ShoreRoutes++;
        __args[2] = _convoyFixture.Position(104.5f, 100f, false);
        __args[3] = _convoyFixture.Land;
        __result = true;
        return false;
    }

    private static bool ValidFixturePosition(ref bool __result) { __result = true; return false; }
    private static bool FixtureBaseRadius(ref float __result) { __result = 20f; return false; }
    private static bool SkipFixtureMethod() => false;

    private static bool CapturePatrolRoute(object[] __args, ref bool __result)
    {
        _capturedPatrolRoute = __args;
        __result = true;
        return false;
    }

    private static void TestRegistration(Assembly module)
    {
        MethodInfo registration = module.GetType("BLWarsailsInhabitableIslands.PlayerSettlementCraftingRegistration", true)
            .GetMethod("TryRegister", Static).MakeGenericMethod(typeof(string), typeof(string), typeof(int[]));
        var orders = new Dictionary<string, int[]>();
        var heroes = new List<string> { "hero_a", "hero_b" };
        var indices = new List<int>();
        var selected = new List<string>();
        int availableCalls = 0, choiceCalls = 0, factoryCalls = 0;
        Func<IDictionary<string, int[]>> read = () => orders;
        Func<int[]> slots = () => { factoryCalls++; return new int[6]; };
        Func<List<string>> people = () => heroes;
        Func<string, int> available = town =>
        {
            Check(town == "new_town", "town forwarded to slot predicate");
            return availableCalls++ % 2 == 0 ? 3 : -1;
        };
        Func<List<string>, string> choose = list =>
        {
            Check(ReferenceEquals(list, heroes), "actual candidate list forwarded to random selector");
            return list[choiceCalls++ % list.Count];
        };
        Action<string, string, int> create = (town, hero, index) =>
        {
            Check(town == "new_town", "target town forwarded to native-order boundary");
            Check(orders.ContainsKey(town), "slots registered before callbacks");
            indices.Add(index); selected.Add(hero);
        };
        object[] args = { "new_town", read, slots, people, available, choose, create, null };
        Check((bool)registration.Invoke(null, args), "new town registration succeeds");
        Check(ReferenceEquals(args[7], orders), "same dictionary returned");
        Check(factoryCalls == 1 && availableCalls == 6 && choiceCalls == 3, "six probes and eligible-only selections");
        Check(indices.SequenceEqual(new[] { 0, 2, 4 }), "loop indices retained rather than available-slot value");
        Check(selected.SequenceEqual(new[] { "hero_a", "hero_b", "hero_a" }), "selected heroes retained");
        Check(heroes.Count == 0, "candidate list cleared on success");
        Func<int[]> unexpectedSlots = () => { throw new Exception("existing town must not rebuild"); };
        args = new object[] { "new_town", read, unexpectedSlots, people, available, choose, create, null };
        Check((bool)registration.Invoke(null, args) && ReferenceEquals(args[7], orders), "existing town idempotent");
        Check(indices.Count == 3 && factoryCalls == 1, "existing slots and orders preserved");

        var emptyOrders = new Dictionary<string, int[]>();
        Func<IDictionary<string, int[]>> emptyRead = () => emptyOrders;
        Func<List<string>> emptyHeroes = () => new List<string>();
        Func<string, int> unexpectedAvailable = town => { throw new Exception("empty heroes must not probe slots"); };
        args = new object[] { "empty_town", emptyRead, slots, emptyHeroes, unexpectedAvailable, choose, create, null };
        Check((bool)registration.Invoke(null, args) && emptyOrders.ContainsKey("empty_town"), "empty hero set creates slots without orders");
        Func<IDictionary<string, int[]>> nullRead = () => null;
        args = new object[] { "null_town", nullRead, slots, people, available, choose, create, null };
        Check(!(bool)registration.Invoke(null, args) && args[7] == null, "null dictionary fails closed");
        Func<IDictionary<string, int[]>> throwingRead = () => { throw new Exception("fixture read"); };
        args[1] = throwingRead;
        Check(!(bool)registration.Invoke(null, args) && args[7] == null, "read exception contained");

        var partialOrders = new Dictionary<string, int[]>();
        var partialHeroes = new List<string> { "hero" };
        Func<IDictionary<string, int[]>> partialRead = () => partialOrders;
        Func<List<string>> partialPeople = () => partialHeroes;
        Func<string, int> firstSlot = town => 0;
        Func<List<string>, string> firstHero = list => list[0];
        Action<string, string, int> throwingOrder = (town, hero, index) => { throw new Exception("fixture order"); };
        args = new object[] { "partial_town", partialRead, slots, partialPeople, firstSlot, firstHero, throwingOrder, null };
        Check(!(bool)registration.Invoke(null, args), "order exception contained");
        Check(ReferenceEquals(args[7], partialOrders) && partialOrders.ContainsKey("partial_town"), "partial dictionary preserved like upstream");
        Check(partialHeroes.Count == 1, "failure preserves upstream candidate cleanup timing");
    }

    private static void SetVersions(Type type, int gamePatch, int dlcPatch)
    {
        SetVersion(type.GetField("_runtimeBannerlordVersion", Static), 1, 5, gamePatch);
        SetVersion(type.GetField("_runtimeWarSailsVersion", Static), 1, 3, dlcPatch);
    }
    private static void SetVersion(FieldInfo field, int major, int minor, int revision)
    {
        Type type = Nullable.GetUnderlyingType(field.FieldType) ?? field.FieldType;
        ConstructorInfo ctor = type.GetConstructors().Single(c => c.GetParameters().Length == 5 && c.GetParameters()[0].ParameterType.IsEnum);
        field.SetValue(null, ctor.Invoke(new[] { Enum.Parse(ctor.GetParameters()[0].ParameterType, "Release"), (object)major, minor, revision, 0 }));
    }
    private static bool Ready(Type type) => (bool)type.GetProperty("IsReleaseReady", Static).GetValue(null, null);
    private static object Call(Type type, string name, params object[] args) => type.GetMethod(name, Static).Invoke(null, args);
    private static MethodBase[] Owned(string owner) => Harmony.GetAllPatchedMethods()
        .Where(m => Harmony.GetPatchInfo(m)?.Owners.Contains(owner) == true).ToArray();
    private static bool Same(MethodBase a, MethodBase b) => a != null && b != null && a.Module.ModuleVersionId == b.Module.ModuleVersionId && a.MetadataToken == b.MetadataToken;
    private static void Check(bool condition, string message) { _assertions++; if (!condition) throw new InvalidOperationException(message); }
    private static Exception Unwrap(Exception ex) => ex is TargetInvocationException && ex.InnerException != null ? Unwrap(ex.InnerException) : ex;
    private static Assembly Resolve(object sender, ResolveEventArgs args)
    {
        string file = new AssemblyName(args.Name).Name + ".dll";
        foreach (string directory in _directories)
        {
            string candidate = Path.Combine(directory, file);
            if (File.Exists(candidate)) return Assembly.LoadFrom(candidate);
        }
        return null;
    }
}
