using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CardLife.Revival
{
    internal static class CharacterOwnership
    {
        private struct Owner
        {
            public bool IsLocal;
            public int PhotonId;
        }

        private static readonly Dictionary<int, Owner> Owners = new Dictionary<int, Owner>();
        private static System.Type _type;

        public static void Apply(Harmony h)
        {
            var type = _type = AccessTools.TypeByName("Game.Character.ComponentImplementors.OwnerLocalComponentImplementor");
            if (type == null) { Plugin.Log.LogError("OwnerLocalComponentImplementor not found"); return; }
            h.Patch(AccessTools.PropertyGetter(type, "isLocalPlayer"), postfix: new HarmonyMethod(typeof(CharacterOwnership), nameof(IsLocalPostfix)));
            h.Patch(AccessTools.PropertyGetter(type, "photonId"), postfix: new HarmonyMethod(typeof(CharacterOwnership), nameof(PhotonIdPostfix)));
        }

        public static void Set(GameObject go, bool isLocal, int photonId)
        {
            if (_type == null) return;
            if (Owners.Count > 256) Cleanup();
            int n = 0;
            foreach (var c in go.GetComponentsInChildren(_type, true))
            {
                Owners[c.GetInstanceID()] = new Owner { IsLocal = isLocal, PhotonId = photonId };
                n++;
            }
            if (n == 0) Plugin.Log.LogWarning($"Ownership: no OwnerLocalComponentImplementor on {go.name}");
        }

        private static void Cleanup()
        {
            var alive = new HashSet<int>();
            foreach (var c in Object.FindObjectsOfType(_type)) alive.Add(c.GetInstanceID());
            var dead = new List<int>();
            foreach (var k in Owners.Keys) if (!alive.Contains(k)) dead.Add(k);
            foreach (var k in dead) Owners.Remove(k);
        }

        private static void IsLocalPostfix(Object __instance, ref bool __result)
        {
            if (Owners.TryGetValue(__instance.GetInstanceID(), out var o)) __result = o.IsLocal;
        }

        private static void PhotonIdPostfix(Object __instance, ref int __result)
        {
            if (Owners.TryGetValue(__instance.GetInstanceID(), out var o)) __result = o.PhotonId;
        }
    }
}
