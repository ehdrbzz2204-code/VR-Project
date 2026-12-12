using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Unity.XR.CoreUtils;

namespace CinemaSeatFeature
{
    // Copy these scripts into Assets. No editor installation or scene changes.
    internal static class CinemaSeatBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            // Also works with Enter Play Mode domain reload disabled.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CheckLoadedScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Attach(SceneManager.GetSceneAt(i));
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Attach(scene);
        }

        private static void Attach(Scene scene)
        {
            if (!scene.isLoaded || scene.name != "CinemaScene") return;

            var roots = scene.GetRootGameObjects();
            var managers = roots.SelectMany(o => o.GetComponentsInChildren<CinemaSeatManager>(true)).ToArray();
            if (managers.Length > 1)
            {
                Debug.LogError("Cinema Seat: multiple managers in CinemaScene. Remove duplicate managers.");
                return;
            }

            var basic = roots.FirstOrDefault(o => o.name == "Basic Cinema")?.transform;
            var imax = roots.FirstOrDefault(o => o.name == "IMAX Cinema")?.transform;
            var basicScreen = basic != null ? basic.Find("Standard Auditorium/Standard Screen") : null;
            var imaxScreen = imax != null ? imax.Find("CinemaScreen16:9") : null;
            var rigs = roots.SelectMany(o => o.GetComponentsInChildren<XROrigin>(true)).ToArray();
            var rig = rigs.FirstOrDefault(r => r.name == "XR Origin (XR Rig)" && r.isActiveAndEnabled && r.Camera != null)
                ?? rigs.FirstOrDefault(r => r.isActiveAndEnabled && r.Camera != null);
            if (basic == null || imax == null || basicScreen == null || imaxScreen == null || rig == null)
            {
                Debug.LogError("Cinema Seat: expected Basic Cinema, IMAX Cinema, both screens and an active XR Origin in CinemaScene. Check object names and missing assets.");
                return;
            }

            // Respect an existing manager (for users of the older package).
            var manager = managers.FirstOrDefault();
            bool created = manager == null;
            if (created)
            {
                var obj = new GameObject("CinemaSeatFeature (Runtime)");
                SceneManager.MoveGameObjectToScene(obj, scene);
                manager = obj.AddComponent<CinemaSeatManager>();
            }
            manager.basicCinema = basic;
            manager.imaxCinema = imax;
            manager.basicScreen = basicScreen;
            manager.imaxScreen = imaxScreen;
            manager.xrOrigin = rig;
            if (manager.GetComponent<CinemaUI>() == null) manager.gameObject.AddComponent<CinemaUI>();

            // Reuse the project's EventSystem; never add a duplicate input module.
            bool eventReady = roots.SelectMany(o => o.GetComponentsInChildren<XRUIInputModule>(true))
                .Any(m => m.isActiveAndEnabled && m.GetComponent<EventSystem>() != null);
            if (!eventReady)
                Debug.LogWarning("Cinema Seat: active XR UI Input Module not found. Check the existing EventSystem for Quest UI input.");
            if (created) Debug.Log("Cinema Seat: runtime feature attached to CinemaScene. No scene file was changed.");
        }
    }
}
