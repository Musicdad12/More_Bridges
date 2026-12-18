using System;
using HarmonyLib;
using TrestleWorkshop;
using UnityEngine;
using Movement = FootstepsAudioScriptableObject.MovementType;
using Surface = FootstepsAudioScriptableObject.SurfaceType;

namespace More_Bridges
{
    internal static class BridgeFootsteps
    {
        private static MapTest bridges;

        public static void Install()
        {
            try
            {
                var original = AccessTools.Method(typeof(FootstepsAudioPlayer), "RequestPlayFootstepSound",
                    new[] { typeof(Movement), typeof(Vector3), typeof(float), typeof(float), typeof(Transform) });
                if (original == null)
                    throw new MissingMethodException(typeof(FootstepsAudioPlayer).FullName, "RequestPlayFootstepSound");
                var prefix = new HarmonyMethod(typeof(BridgeFootsteps), "PlayBridgeStep");
                new Harmony("More_Bridges.Footsteps").Patch(original, prefix: prefix);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[More Bridges] Could not enable bridge footsteps. " + error.Message);
            }
        }

        public static void Use(MapTest active) { bridges = active; }

        public static void Release(MapTest active)
        {
            if (bridges == active)
                bridges = null;
        }

        private static bool PlayBridgeStep(FootstepsAudioPlayer __instance, Movement movType, Vector3 footstepPosition,
            float sphereCastRadius, Transform audioParent, AFootstepsAudioProvider ___provider)
        {
            if (bridges == null || movType == Movement.Landing)
                return true;
            bool onTrack, steel;
            Transform model;
            if (!bridges.TryGetFootstepDeck(footstepPosition, out onTrack, out steel, out model))
                return true;

            var data = ___provider == null ? null : ___provider.Data;
            if (data == null || data.allData == null || ___provider.IsPlayerAtWaterSurface(footstepPosition))
                return true;
            RaycastHit ground;
            var ray = new Ray(footstepPosition + Vector3.up, Vector3.down);
            if (Physics.SphereCast(ray, sphereCastRadius, out ground, 2f, data.traversableLayers))
            {
                if (!ground.collider.transform.IsChildOf(model) &&
                    (!onTrack || !IsTrackSurface(ground.collider) || Mathf.Abs(ground.point.y - footstepPosition.y) > .55f))
                    return true;
            }
            else if (!onTrack)
                return true;

            Surface surface = steel ? Surface.Metal : Surface.Wood;
            if (!HasClips(data, surface))
                return true;
            float volume;
            switch (movType)
            {
                case Movement.Walking: volume = data.walkFootstepVolume; break;
                case Movement.Running: volume = data.runFootstepVolume; break;
                case Movement.Crouching: volume = data.crouchFootstepVolume; break;
                default: return true;
            }
            // Keep the metal resonance quieter than the standard hard-surface step.
            __instance.PlayFootstepSound(surface, footstepPosition, volume * (steel ? .72f : 1f), audioParent);
            return false;
        }

        private static bool IsTrackSurface(Collider collider)
        {
            return collider.GetComponentInParent<RailTrack>() != null ||
                collider.name == "Near_Colliders_Gravel" ||
                (collider.sharedMaterial != null && collider.sharedMaterial.name == "defaultMaterial_BALLAST");
        }

        private static bool HasClips(FootstepsAudioScriptableObject data, Surface surface)
        {
            foreach (var entry in data.allData)
                if (entry.surface == surface)
                    return entry.footstepSoundClips != null && entry.footstepSoundClips.Count > 0;
            return false;
        }
    }
}
