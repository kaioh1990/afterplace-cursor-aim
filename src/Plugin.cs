// Afterplace Cursor Aim: aim the sword slash (and the projectiles it deflects) at the mouse cursor.
// Made for gyro-to-mouse aiming through Steam Input; works with a plain mouse too.
//
// How it works: PlayerControl.attack() calls UpdateDirection() and then TargetAssist() (the game's
// aim assist) before creating the slash along `direction`. While the cursor is in use, TargetAssist
// is replaced by FacePosition(cursor in the world), the same call the game's mobile touch aiming uses.
// When the cursor has been still for a while, the game's own aiming is left alone.
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterplaceCursorAim
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "io.github.kaioh1990.afterplace.cursoraim";
        public const string Name = "Afterplace Cursor Aim";
        public const string Version = "1.0.0";

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> IdleSeconds;
        internal static ConfigEntry<bool> SnapToEnemies;
        internal static ConfigEntry<float> SnapRadius;
        internal static ConfigEntry<bool> ShowCrosshair;
        internal static ConfigEntry<float> CrosshairSize;
        internal static ConfigEntry<Color> CrosshairColor;

        internal static BepInEx.Logging.ManualLogSource Log;
        internal static PlayerControl Player;  // latest active player, seen in its FixedUpdate

        static float lastMouseMove = -999f;
        static Vector2 lastMousePos;
        static Texture2D crosshair;
        static Color crosshairBuiltFor;

        internal static ConfigEntry<bool> DebugLog;
        static int updates, guis;

        void Awake()
        {
            Log = Logger;
            DebugLog = Config.Bind("Debug", "Log", false, "Write cursor/player state to the BepInEx log every 2 seconds.");
            Enabled = Config.Bind("Aim", "Enabled", true, "Aim attacks at the cursor.");
            IdleSeconds = Config.Bind("Aim", "IdleSeconds", 5f,
                "Cursor aiming stays on this many seconds after the mouse/gyro last moved; then the game's own aiming is used. 0 = always aim at the cursor.");
            SnapToEnemies = Config.Bind("Aim", "SnapToEnemies", false,
                "Light aim assist: if an enemy is close to the crosshair, aim at its centre.");
            SnapRadius = Config.Bind("Aim", "SnapRadius", 0.6f, "World units around the crosshair searched by SnapToEnemies.");
            ShowCrosshair = Config.Bind("Crosshair", "Show", true, "Draw a crosshair at the cursor while cursor aiming is active.");
            CrosshairSize = Config.Bind("Crosshair", "Size", 0.025f, "Crosshair size as a fraction of the screen height.");
            CrosshairColor = Config.Bind("Crosshair", "Color", new Color(1f, 1f, 1f, 0.9f), "Crosshair colour (RGBA). It always gets a dark outline.");

            new Harmony(Guid).PatchAll(typeof(Patches));
            var host = new GameObject("AfterplaceCursorAim") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            host.AddComponent<Runner>();
            Log.LogInfo($"{Name} {Version} loaded");
        }

        static float nextLog;
        internal static void Tick()
        {
            updates++;
            if (DebugLog.Value && Time.unscaledTime >= nextLog)
            {
                nextLog = Time.unscaledTime + 2f;
                var m = Mouse.current;
                string legacy;
                try { legacy = UnityEngine.Input.mousePosition.ToString(); } catch (System.Exception e) { legacy = e.GetType().Name; }
                Log.LogInfo($"[diag] mouse={(m == null ? "none" : m.position.ReadValue().ToString() + " delta " + m.delta.ReadValue())} legacy={legacy} " +
                            $"devices={InputSystem.devices.Count} lock={Cursor.lockState} visible={Cursor.visible} aim={AimActive} " +
                            $"player={(Player != null)} cam={(Camera.main != null)} timeScale={Time.timeScale} updates={updates} guis={guis} screen={Screen.width}x{Screen.height}");
            }
            UpdateMouse();
        }

        static void UpdateMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var p = mouse.position.ReadValue();
            if ((p - lastMousePos).sqrMagnitude > 1f)
            {
                lastMouseMove = Time.unscaledTime;
                lastMousePos = p;
            }
        }

        internal static bool AimActive =>
            Enabled.Value && Mouse.current != null &&
            (IdleSeconds.Value <= 0f || Time.unscaledTime - lastMouseMove < IdleSeconds.Value);

        /// <summary>The cursor on the player's plane in world space (works for orthographic and perspective cameras).</summary>
        internal static bool TryGetCursorWorld(Vector3 playerPos, out Vector3 world)
        {
            world = default;
            var cam = Camera.main;
            var mouse = Mouse.current;
            if (cam == null || mouse == null) return false;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var plane = new Plane(Vector3.forward, new Vector3(0f, 0f, playerPos.z));
            if (!plane.Raycast(ray, out float t)) return false;
            world = ray.GetPoint(t);
            world.z = playerPos.z;
            return true;
        }

        internal static Vector3 MaybeSnap(Vector3 target)
        {
            if (!SnapToEnemies.Value) return target;
            float best = float.MaxValue;
            Vector3 result = target;
            foreach (var c in Physics2D.OverlapCircleAll(target, SnapRadius.Value))
            {
                if (c == null || (c.GetComponent<Enemy>() == null && c.GetComponent<SubHittable>() == null)) continue;
                float d = ((Vector2)(c.transform.position - target)).sqrMagnitude;
                if (d < best) { best = d; result = c.transform.position; }
            }
            return result;
        }

        internal static void Gui()
        {
            guis++;
            if (!ShowCrosshair.Value || !AimActive || Event.current.type != EventType.Repaint) return;
            if (Player == null || !Player.isActiveAndEnabled || Time.timeScale == 0f) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (crosshair == null || crosshairBuiltFor != CrosshairColor.Value) BuildCrosshair();
            float size = Mathf.Max(8f, Screen.height * CrosshairSize.Value);
            var p = mouse.position.ReadValue();
            GUI.DrawTexture(new Rect(p.x - size / 2f, Screen.height - p.y - size / 2f, size, size), crosshair);
        }

        /// <summary>A small pixel-art crosshair: four ticks and a dot, with a dark outline.</summary>
        static void BuildCrosshair()
        {
            const int n = 15, c = 7;
            var fill = CrosshairColor.Value;
            var edge = new Color(0f, 0f, 0f, Mathf.Min(1f, fill.a + 0.1f));
            var px = new Color[n * n];
            bool On(int x, int y) =>
                (x == c && y == c) ||
                (x == c && ((y >= 1 && y <= 4) || (y >= 10 && y <= 13))) ||
                (y == c && ((x >= 1 && x <= 4) || (x >= 10 && x <= 13)));
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    if (On(x, y)) { px[y * n + x] = fill; continue; }
                    bool near = false;
                    for (int dy = -1; dy <= 1 && !near; dy++)
                        for (int dx = -1; dx <= 1 && !near; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            near = xx >= 0 && yy >= 0 && xx < n && yy < n && On(xx, yy);
                        }
                    px[y * n + x] = near ? edge : Color.clear;
                }
            if (crosshair == null)
                crosshair = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            crosshair.SetPixels(px);
            crosshair.Apply();
            crosshairBuiltFor = fill;
        }
    }

    /// <summary>Lives on our own hidden, persistent GameObject and forwards Update/OnGUI to the plugin.</summary>
    public class Runner : MonoBehaviour
    {
        void Update() => Plugin.Tick();
        void OnGUI() => Plugin.Gui();
    }

    static class Patches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), "FixedUpdate")]
        static void TrackPlayer(PlayerControl __instance) => Plugin.Player = __instance;

        // Replaces the game's aim assist with "face the cursor" while the cursor is in use.
        [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), "TargetAssist")]
        static bool AimAtCursor(PlayerControl __instance)
        {
            try
            {
                if (!Plugin.AimActive) return true;
                var pos = __instance.transform.position;
                if (!Plugin.TryGetCursorWorld(pos, out var target)) return true;
                target = Plugin.MaybeSnap(target);
                if (((Vector2)(target - pos)).sqrMagnitude < 0.0001f) return true;
                __instance.FacePosition(target);
                return false;
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogError($"cursor aim failed, using the game's aim: {e}");
                return true;
            }
        }
    }
}
