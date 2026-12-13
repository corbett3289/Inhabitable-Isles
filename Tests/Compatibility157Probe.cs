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
            }
            Console.WriteLine("1.5.7 " + args[0] + " verification passed: " + _assertions + " assertions.");
            Console.WriteLine("No crafting caller, campaign callback or game-engine entry point was invoked.");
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
