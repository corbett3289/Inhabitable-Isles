using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using BannerlordPlayerSettlement.Behaviours;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace BLWarsailsInhabitableIslands
{
    // Do not patch AddTown itself: Harmony cannot import its removed native
    // CreateTownOrder(Hero,int) token. Redirect its two known callers instead.
    internal static class PlayerSettlementCraftingCompatibility
    {
        private const string ExpectedPlayerSettlementHash =
            "74F9AB2EBC82BDC755886C6AD0802500C2DF89015D7C65CD5018C543DBF18119";
        private const string ExpectedHelperIlHash =
            "956AE7E2AF073E040FCAFD1542B4CFDB5D9D6EA1A5B65324E84B415AA15E8ACF";
        private const string ExpectedLoadIlHash =
            "33B1D0C12F2BA9D0350FB155AB4C606028403F082D69F31DF146E753E5F1F150";
        private const string ExpectedBuildIlHash =
            "E3022B661EA54D292C88C78FBAB4D7B1A3C8FF76A0B8073C9D4D3828386BBDA9";
        private static readonly HashSet<MethodBase> RedirectedMethods = new HashSet<MethodBase>();
        private static readonly Type OrdersType =
            typeof(Dictionary<Town, CraftingCampaignBehavior.CraftingOrderSlots>);

        private static MethodInfo _brokenHelper;
        private static MethodInfo _loadCaller;
        private static MethodInfo _buildCaller;
        private static FieldInfo _craftingOrders;
        private static Harmony _harmony;
        private static bool _checked;
        private static bool _applied;
        private static string _status = "not checked";

        internal static bool IsReleaseReady => _checked && VerifyApplied();
        internal static string Status
        {
            get
            {
                if (_checked && _harmony != null)
                    VerifyApplied();
                return _status;
            }
        }

        internal static bool Install(Harmony coreHarmony)
        {
            if (_harmony != null && VerifyApplied())
                return true;

            Shutdown();
            _checked = true;
            try
            {
                if (coreHarmony == null)
                    return Block("core Harmony owner is unavailable");
                Validate();
                _harmony = new Harmony(coreHarmony.Id + ".crafting");
                HarmonyMethod redirect = new HarmonyMethod(
                    typeof(PlayerSettlementCraftingCompatibility), nameof(Transpiler));
                _harmony.Patch(_loadCaller, transpiler: redirect);
                _harmony.Patch(_buildCaller, transpiler: redirect);
                if (!VerifyApplied())
                    throw new InvalidOperationException("Both crafting caller redirects must be installed.");
                return true;
            }
            catch (Exception ex)
            {
                try { _harmony?.UnpatchAll(_harmony.Id); }
                catch (Exception cleanup)
                {
                    TaleWorlds.Library.Debug.Print(
                        "[BLWarsailsInhabitableIslands] Crafting patch rollback failed: " + cleanup);
                }
                _harmony = null;
                RedirectedMethods.Clear();
                return Block(ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void Validate()
        {
            if (IslandCompatibility.RuntimeBannerlordVersion != "1.5.7" ||
                IslandCompatibility.RuntimeWarSailsVersion != "1.3.7")
                throw new InvalidOperationException("requires Bannerlord 1.5.7 / War Sails 1.3.7");

            Assembly player = typeof(PlayerSettlementBehaviour).Assembly;
            if (AppDomain.CurrentDomain.GetAssemblies().Count(
                    assembly => assembly.GetName().Name == "PlayerSettlement") != 1 ||
                player.GetName().Version != new Version(7, 5, 0, 0) ||
                !Version.TryParse(FileVersionInfo.GetVersionInfo(player.Location).FileVersion,
                    out Version fileVersion) || fileVersion != new Version(7, 5, 0, 0) ||
                HashFile(player.Location) != ExpectedPlayerSettlementHash)
                throw new InvalidOperationException("unrecognized Player Settlement 7.5.0 binary fingerprint");

            Type extension = player.GetType(
                "BannerlordPlayerSettlement.Extensions.CraftingCampaignBehaviorExtensions", true);
            _brokenHelper = extension.GetMethod("AddTown", BindingFlags.Public | BindingFlags.Static,
                null, new[] { typeof(CraftingCampaignBehavior), typeof(Town), OrdersType.MakeByRefType() }, null);
            _loadCaller = player.GetType("BannerlordPlayerSettlement.Saves.PlayerSettlementInfo", true)
                .GetMethod("OnLoad", BindingFlags.Public | BindingFlags.Instance,
                    null, Type.EmptyTypes, null);
            _buildCaller = typeof(PlayerSettlementBehaviour).GetMethod(
                "<BuildTown>g__ApplyPlaced|136_2", BindingFlags.NonPublic | BindingFlags.Instance,
                null, new[] { typeof(string), typeof(CultureObject) }, null);
            if (_brokenHelper == null || _brokenHelper.ReturnType != typeof(bool) ||
                _loadCaller == null || _loadCaller.ReturnType != typeof(void) ||
                _buildCaller == null || _buildCaller.ReturnType != typeof(void) ||
                HashIl(_brokenHelper) != ExpectedHelperIlHash ||
                HashIl(_loadCaller) != ExpectedLoadIlHash ||
                HashIl(_buildCaller) != ExpectedBuildIlHash)
                throw new InvalidOperationException("unrecognized crafting helper/caller signatures or IL");

            _craftingOrders = typeof(CraftingCampaignBehavior).GetField(
                "_craftingOrders", BindingFlags.NonPublic | BindingFlags.Instance);
            MethodInfo newApi = typeof(CraftingCampaignBehavior).GetMethod(
                "CreateTownOrder", BindingFlags.Public | BindingFlags.Instance, null,
                new[] { typeof(Town), typeof(Hero), typeof(int) }, null);
            MethodInfo oldApi = typeof(CraftingCampaignBehavior).GetMethod(
                "CreateTownOrder", BindingFlags.Public | BindingFlags.Instance, null,
                new[] { typeof(Hero), typeof(int) }, null);
            if (_craftingOrders == null || _craftingOrders.FieldType != OrdersType ||
                newApi == null || newApi.ReturnType != typeof(void) || oldApi != null ||
                typeof(CraftingCampaignBehavior.CraftingOrderSlots).GetConstructor(Type.EmptyTypes) == null ||
                typeof(CraftingCampaignBehavior.CraftingOrderSlots).GetMethod("GetAvailableSlot",
                    Type.EmptyTypes)?.ReturnType != typeof(int))
                throw new InvalidOperationException("unrecognized native crafting registration API");
        }

        internal static bool VerifyApplied()
        {
            _applied = _checked && _harmony != null &&
                HasOwnedRedirect(_loadCaller) && HasOwnedRedirect(_buildCaller);
            if (_harmony != null)
                _status = _applied
                    ? "active (verified 1.5.7 existing-town and new-town crafting redirects)"
                    : "blocked: both required crafting caller redirects are not installed";
            return _applied;
        }

        private static bool HasOwnedRedirect(MethodInfo caller)
        {
            if (caller == null || !RedirectedMethods.Contains(caller))
                return false;
            Patches patches = Harmony.GetPatchInfo(caller);
            return patches != null && patches.Transpilers.Count(patch =>
                patch.owner == _harmony.Id &&
                patch.PatchMethod.DeclaringType == typeof(PlayerSettlementCraftingCompatibility) &&
                patch.PatchMethod.Name == nameof(Transpiler)) == 1;
        }

        [HarmonyPriority(Priority.First)]
        private static IEnumerable<CodeInstruction> Transpiler(
            IEnumerable<CodeInstruction> source, MethodBase __originalMethod)
        {
            List<CodeInstruction> instructions = source.ToList();
            List<CodeInstruction> calls = instructions.Where(instruction => instruction.Calls(_brokenHelper)).ToList();
            if ((__originalMethod != _loadCaller && __originalMethod != _buildCaller) || calls.Count != 1)
                throw new InvalidOperationException("Expected exactly one known crafting helper call per caller.");
            calls[0].opcode = OpCodes.Call;
            calls[0].operand = AccessTools.Method(typeof(PlayerSettlementCraftingCompatibility), nameof(AddTown));
            RedirectedMethods.Add(__originalMethod);
            return instructions;
        }

        private static bool AddTown(CraftingCampaignBehavior behavior, Town town,
            ref Dictionary<Town, CraftingCampaignBehavior.CraftingOrderSlots> orders)
        {
            orders = null;
            try
            {
                var registered = _craftingOrders.GetValue(behavior) as
                    Dictionary<Town, CraftingCampaignBehavior.CraftingOrderSlots>;
                // Keep the original ref assignment timing before invoking order events.
                orders = registered;
                return PlayerSettlementCraftingRegistration.TryRegister(
                    town,
                    () => registered,
                    () => new CraftingCampaignBehavior.CraftingOrderSlots(),
                    () => CollectHeroes(town),
                    registeredTown => behavior.CraftingOrders[registeredTown].GetAvailableSlot(),
                    heroes => ((MBList<Hero>)heroes).GetRandomElement(),
                    (registeredTown, hero, slot) => behavior.CreateTownOrder(registeredTown, hero, slot),
                    out IDictionary<Town, CraftingCampaignBehavior.CraftingOrderSlots> _);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static List<Hero> CollectHeroes(Town town)
        {
            MBList<Hero> heroes = new MBList<Hero>();
            Settlement settlement = town.Settlement;
            heroes.AddRange(settlement.HeroesWithoutParty);
            foreach (var party in settlement.Parties)
            {
                if (party.LeaderHero != null && !party.IsMainParty)
                    heroes.Add(party.LeaderHero);
            }
            return heroes;
        }

        internal static void Shutdown()
        {
            try { _harmony?.UnpatchAll(_harmony.Id); }
            finally
            {
                _harmony = null;
                _checked = false;
                _applied = false;
                _brokenHelper = null;
                _loadCaller = null;
                _buildCaller = null;
                _craftingOrders = null;
                RedirectedMethods.Clear();
                _status = "not installed";
            }
        }

        private static bool Block(string reason)
        {
            _applied = false;
            _status = "blocked: " + reason;
            return false;
        }

        private static string HashFile(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }

        private static string HashIl(MethodInfo method)
        {
            byte[] bytes = method.GetMethodBody()?.GetILAsByteArray();
            if (bytes == null)
                return null;
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }
    }

    // The actual registration loop is shared with headless fixtures. All native
    // interaction is supplied by the bridge above; fixtures run this same code.
    internal static class PlayerSettlementCraftingRegistration
    {
        internal static bool TryRegister<TTown, THero, TSlots>(
            TTown town,
            Func<IDictionary<TTown, TSlots>> getOrders,
            Func<TSlots> createSlots,
            Func<List<THero>> getHeroes,
            Func<TTown, int> availableSlot,
            Func<List<THero>, THero> chooseHero,
            Action<TTown, THero, int> createOrder,
            out IDictionary<TTown, TSlots> orders)
        {
            orders = null;
            try
            {
                orders = getOrders();
                if (orders == null)
                    return false;
                if (orders.ContainsKey(town))
                    return true;
                orders[town] = createSlots();
                List<THero> heroes = getHeroes();
                if (heroes.Count > 0)
                {
                    for (int index = 0; index < 6; index++)
                    {
                        if (availableSlot(town) > -1)
                            createOrder(town, chooseHero(heroes), index);
                    }
                }
                heroes.Clear();
                return true;
            }
            catch (Exception)
            {
                // Match the upstream helper, including its partial dictionary
                // state on failure; do not add unrelated order regeneration.
                return false;
            }
        }
    }
}
