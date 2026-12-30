using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.UI;

[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyFileVersion("1.5.0.0")]
[assembly: AssemblyInformationalVersion("1.5.0")]

namespace DarkFogTuner
{
    [BepInPlugin("bug.dsp.darkfogtuner", "DarkFogTuner", "1.5.0")]
    public class Plugin : BaseUnityPlugin
    {
        const int Aggression = 0, Frequency = 1, FleetSize = 2, FleetGrowth = 3, Spread = 4, Landing = 5, PerPlanet = 6, Growth = 7, PowerThreat = 8, BattleThreat = 9, BattleExp = 10, Capacity = 11, Production = 12, EnemyDamage = 13, EnemyHealth = 14, NewLevel = 15, NewGrowth = 16, Threat = 17;
        const long NoGalaxy = -2;

        // Must be the game's exact values: any other aggressiveness maps to no EAggressiveLevel.
        static readonly float[] AggressionValues = { -1f, 0f, 0.5f, 1f, 2f, 3f };

        static readonly string[] AggressionNames = { "Dummy", "Passive", "Torpid", "Normal", "Sharp", "Rampage" };

        class Row { public string Name; public float Min, Max; public bool Log, ZeroAtLeft, Whole; }

        static readonly Row[] Rows =
        {
            new Row { Name = "Aggressiveness", Min = 0, Max = 5, Whole = true },
            new Row { Name = "Attack frequency", Min = 0.1f, Max = 100, Log = true },
            new Row { Name = "Fleet size", Min = 0.1f, Max = 20, Log = true },
            new Row { Name = "Fleet growth per wave", Min = 0.1f, Max = 10, Log = true, ZeroAtLeft = true },
            new Row { Name = "Spread to other stars", Min = 0.01f, Max = 20, Log = true, ZeroAtLeft = true },
            new Row { Name = "Ground bases landing", Min = 0.1f, Max = 20, Log = true, ZeroAtLeft = true },
            new Row { Name = "Ground bases per planet", Min = 1, Max = 5, Log = true },
            new Row { Name = "Build and replication speed", Min = 0.1f, Max = 10, Log = true },
            new Row { Name = "Power threat (ground bases)", Min = 0.01f, Max = 100, Log = true },
            new Row { Name = "Threat from combat", Min = 0.01f, Max = 100, Log = true },
            new Row { Name = "Experience from combat", Min = 0.01f, Max = 20, Log = true },
            new Row { Name = "Unit capacity", Min = 1, Max = 20, Log = true },
            new Row { Name = "Free unit production", Min = 1, Max = 50, Log = true },
            new Row { Name = "Enemy damage", Min = 0.1f, Max = 100, Log = true },
            new Row { Name = "Enemy durability", Min = 0.1f, Max = 100, Log = true },
            new Row { Name = "New hive level", Min = 0, Max = 30, Whole = true },
            new Row { Name = "New hive head start", Min = 0, Max = 4 },
            new Row { Name = "Threat level (all hives, bases)", Min = 0, Max = 100, Whole = true },
        };

        // NaN keeps the current value. Order follows Rows.
        static readonly KeyValuePair<string, float[]>[] Presets =
        {
            Preset("Easy", 2, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 1, 0.5f, 0.2f, 0.2f, 0.2f, 1, 1, 0.5f, 0.5f),
            Preset("Normal", 3, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1),
            Preset("Hard", 4, 1.5f, 1.5f, 1.5f, 1.5f, 2, 1.5f, 2, 2, 2, 2, 2, 2, 2, 2),
            Preset("Extreme", 5, 10, 5, 5, 5, 5, 3, 10, 20, 20, 5, 10, 10, 5, 5),
        };

        const int NormalPreset = 1;

        // First row of each group after the first; rows keep their order.
        static readonly int[] GroupStarts = { 1, 7, 11, 15, 17 };

        static KeyValuePair<string, float[]> Preset(string name, params float[] v) =>
            new KeyValuePair<string, float[]>(name, v.Concat(new[] { float.NaN, float.NaN, float.NaN }).ToArray());

        // Read by the patches from the game's worker threads.
        public static volatile float AttackFrequency = 1f, FleetSizeFactor = 1f, FleetGrowthFactor = 1f, SpreadFactor = 1f, LandingFactor = 1f, PerPlanetFactor = 1f, UnitCapacity = 1f, ProductionFactor = 1f, EnemyDamageFactor = 1f, EnemyHealthFactor = 1f;

        static Harmony harmony;
        static ConfigEntry<KeyboardShortcut> hotkey;
        static ConfigEntry<Language> language;
        static ConfigFile config;
        static long galaxy = NoGalaxy;
        static bool dirty, threatDirty, syncing;
        static float combatPanelHeight = 719f, hintsTop = 719f;  // the second: without hints
        static readonly Func<GameHistoryData, float> metadataGetter = BuildMetadataGetter();
        static readonly float[] draft = new float[Rows.Length];
        // The values when the panel opened: the new hive rows are the game's own settings, so their hint compares against these, not Normal.
        static float[] opened = new float[Rows.Length];
        // Tokens from the game's own window: panel teal, line cyan, selection orange. Glass order: rest, hover, pressed, text.
        static readonly Color Ink = new Color32(232, 246, 252, 255), Soft = new Color32(176, 208, 220, 255), Accent = new Color32(253, 150, 94, 255), AccentInk = new Color32(28, 14, 6, 255), Scrim = new Color32(4, 22, 30, 168), Well = new Color32(0, 10, 16, 120), Line = new Color32(167, 233, 255, 40);
        static readonly Color[] Glass = { new Color32(167, 233, 255, 56), new Color32(167, 233, 255, 92), new Color32(167, 233, 255, 32), Ink };
        static readonly Color Easier = new Color32(167, 233, 255, 255);
        static GameObject win, content;
        static Text noCombatText, summaryText, hintText;
        static readonly Slider[] sliders = new Slider[Rows.Length];
        static readonly Text[] valueTexts = new Text[Rows.Length];
        static readonly Image[] deviations = new Image[Rows.Length];
        static readonly UIButton[] presetButtons = new UIButton[Presets.Length];

        // The player's own presets: shared by every galaxy, one config line each.
        public const int ProfileSlots = 4;
        static readonly ConfigEntry<string>[] profiles = new ConfigEntry<string>[ProfileSlots];
        static readonly UIButton[] profileButtons = new UIButton[ProfileSlots];
        static InputField profileName;

        void Awake()
        {
            config = Config;
            hotkey = Config.Bind("General", "Hotkey", new KeyboardShortcut(KeyCode.K, KeyCode.LeftControl, KeyCode.LeftShift), "Opens and closes the panel.");
            language = Config.Bind("General", "Language", Language.English, "Language of the panel; also chosen in the panel.");
            Lang.Current = language.Value;
            for (int i = 0; i < ProfileSlots; i++)
                profiles[i] = Config.Bind("Profiles", "Profile " + (i + 1), "", "Your own preset, saved from the panel: name=values in the panel's order. Empty: free.");
            harmony = new Harmony("bug.dsp.darkfogtuner");
            harmony.PatchAll(typeof(Patches));
        }

        void OnDestroy()
        {
            harmony?.UnpatchSelf();
            harmony = null;
            if (win != null) { UnityEngine.Object.Destroy(win); win = null; }
        }

        static bool InGame => GameMain.isRunning && !DSPGame.IsMenuDemo && GameMain.data != null && GameMain.data.gameDesc != null;

        internal static void SyncGalaxy(GameData data)
        {
            if (config == null || DSPGame.IsMenuDemo) return;
            long key = data?.gameDesc != null ? data.GetClusterSeedKey() : NoGalaxy;
            if (key != galaxy) { galaxy = key; LoadGalaxy(); }
        }

        internal static void ClosePanel()
        {
            if (!Open) return;
            if (dirty && InGame) Apply();
            win.SetActive(false);
        }

        void Update()
        {
            long key = InGame ? GameMain.data.GetClusterSeedKey() : NoGalaxy;
            if (key != galaxy) { galaxy = key; LoadGalaxy(); }
            bool uiActive = UIRoot.instance?.uiGame != null && UIRoot.instance.uiGame.active;
            // Only the panel stops here, the galaxy's factors stay loaded. Paused means the Esc menu; the game UI is closed on the main menu and while loading.
            if (key == NoGalaxy || GameMain.isPaused || !uiActive)
            {
                ClosePanel();
                return;
            }
            if (hotkey.Value.IsDown() && !VFInput.inputing)
            {
                if (win == null) Build();
                if (win == null) return;
                if (win.activeSelf) ClosePanel();
                else
                {
                    win.SetActive(true);
                    win.transform.SetAsLastSibling();
                    ReadDraft();
                    ShowDraft();
                    ClampToCanvas((RectTransform)win.transform);
                }
            }
            if (Open && dirty && !Input.GetMouseButton(0))  // on release: rescaling fleets mid-drag would stack rounding and clamps
            {
                Apply();
                ShowDraft();
            }
        }

        internal static bool Open => win != null && win.activeSelf;

        static ConfigEntry<float> Stored(string name) => config.Bind("Galaxy " + galaxy, name, 1f);

        static void LoadGalaxy()
        {
            dirty = false;
            bool none = galaxy == NoGalaxy;
            if (none || config == null)
            {
                AttackFrequency = FleetSizeFactor = FleetGrowthFactor = SpreadFactor = LandingFactor = PerPlanetFactor = UnitCapacity = ProductionFactor = EnemyDamageFactor = EnemyHealthFactor = 1f;
                return;
            }
            bool prevSave = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            try
            {
                AttackFrequency = Load("AttackFrequency", Frequency);
                FleetSizeFactor = Load("FleetSize", FleetSize);
                FleetGrowthFactor = Load("FleetGrowth", FleetGrowth);
                SpreadFactor = Load("Spread", Spread);
                LandingFactor = Load("Landing", Landing);
                PerPlanetFactor = Load("PerPlanet", PerPlanet);
                UnitCapacity = Load("UnitCapacity", Capacity);
                ProductionFactor = Load("Production", Production);
                EnemyDamageFactor = Load("EnemyDamage", EnemyDamage);
                EnemyHealthFactor = Load("EnemyHealth", EnemyHealth);
            }
            finally { config.SaveOnConfigSet = prevSave; }
            if (Open && InGame) { ReadDraft(); ShowDraft(); }
        }

        // A hand-edited config must not reach the patches as 0, NaN, Infinity or extreme overflow values.
        static float Load(string name, int row) => Clamp(Stored(name).Value, Rows[row].ZeroAtLeft ? 0f : Rows[row].Min, Rows[row].Max);

        public static float Clamp(float v, float min) => !float.IsNaN(v) && !float.IsInfinity(v) && v >= min ? v : min;

        public static float Clamp(float v, float min, float max) => float.IsNaN(v) || float.IsNegativeInfinity(v) || v < min ? min : (float.IsPositiveInfinity(v) || v > max ? max : v);

        // Highest attack meter, in percent of its attack threshold, over realized hives and ground bases; with a value, every meter is set to it first.
        // Meters at the game's "never attacks" threshold (passive levels) are left alone.
        static float ThreatLevel(float? set = null)
        {
            float max = 0f;
            void Visit(ref EvolveData e)
            {
                if (e.maxThreat <= 0 || e.maxThreat >= 1000000000) return;
                if (set.HasValue) e.threat = ThreatAt(e.maxThreat, set.Value);
                max = Math.Max(max, 100f * e.threat / e.maxThreat);
            }
            SpaceSector sector = GameMain.data.spaceSector;
            if (sector?.dfHives != null)
                foreach (EnemyDFHiveSystem first in sector.dfHives)
                    for (EnemyDFHiveSystem hive = first; hive != null; hive = hive.nextSibling)
                        if (hive.realized) Visit(ref hive.evolve);
            if (GameMain.data.factories != null)
            foreach (PlanetFactory factory in GameMain.data.factories)
            {
                var bases = factory?.enemySystem?.bases;
                if (bases?.buffer == null) continue;
                for (int i = 1; i < bases.cursor; i++)
                    if (bases.buffer[i] != null && bases.buffer[i].id == i) Visit(ref bases.buffer[i].evolve);
            }
            return max;
        }

        public static int ThreatAt(int maxThreat, float percent) => (int)Math.Min(maxThreat, maxThreat * (double)percent / 100.0);

        static Func<GameHistoryData, float> BuildMetadataGetter()
        {
            MethodInfo m = AccessTools.PropertyGetter(typeof(GameHistoryData), "currentPropertyMultiplier");
            if (m != null)
            {
                try { return (Func<GameHistoryData, float>)Delegate.CreateDelegate(typeof(Func<GameHistoryData, float>), m); }
                catch { }
            }
            return h => Traverse.Create(h).Property<float>("currentPropertyMultiplier").Value;
        }

        public static float MetadataMultiplier(GameHistoryData history) => metadataGetter(history);

        static void ReadDraft()
        {
            ref CombatSettings c = ref GameMain.data.history.combatSettings;
            float aggressiveness = c.aggressiveness;
            draft[Aggression] = Array.FindIndex(AggressionValues, v => Math.Abs(v - aggressiveness) < 0.01f);
            draft[Frequency] = AttackFrequency;
            draft[FleetSize] = FleetSizeFactor;
            draft[FleetGrowth] = FleetGrowthFactor;
            draft[Spread] = SpreadFactor;
            draft[Landing] = LandingFactor;
            draft[PerPlanet] = PerPlanetFactor;
            draft[Growth] = c.growthSpeedFactor;
            draft[PowerThreat] = c.powerThreatFactor;
            draft[BattleThreat] = c.battleThreatFactor;
            draft[BattleExp] = c.battleExpFactor;
            draft[Capacity] = UnitCapacity;
            draft[Production] = ProductionFactor;
            draft[EnemyDamage] = EnemyDamageFactor;
            draft[EnemyHealth] = EnemyHealthFactor;
            draft[NewLevel] = c.initialLevel;
            draft[NewGrowth] = c.initialGrowth;
            draft[Threat] = (float)Math.Round(ThreatLevel());
            dirty = threatDirty = false;
            opened = (float[])draft.Clone();
        }

        static void Apply()
        {
            dirty = false;
            GameHistoryData history = GameMain.data.history;
            ref CombatSettings c = ref history.combatSettings;
            EAggressiveLevel oldLevel = c.aggressiveLevel;
            float oldFreq = AttackFrequency;
            float ratio = FleetSizeFactor > 0f ? draft[FleetSize] / FleetSizeFactor : 1f;
            if (draft[Aggression] >= 0) c.aggressiveness = AggressionValues[(int)draft[Aggression]];  // -1: a value that is none of the game's levels stays
            c.growthSpeedFactor = draft[Growth];
            c.powerThreatFactor = draft[PowerThreat];
            c.battleThreatFactor = draft[BattleThreat];
            c.battleExpFactor = draft[BattleExp];
            c.initialLevel = draft[NewLevel];
            c.initialGrowth = draft[NewGrowth];
            bool prevSave = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            try
            {
                AttackFrequency = Stored("AttackFrequency").Value = draft[Frequency];
                FleetSizeFactor = Stored("FleetSize").Value = draft[FleetSize];
                FleetGrowthFactor = Stored("FleetGrowth").Value = draft[FleetGrowth];
                SpreadFactor = Stored("Spread").Value = draft[Spread];
                LandingFactor = Stored("Landing").Value = draft[Landing];
                PerPlanetFactor = Stored("PerPlanet").Value = draft[PerPlanet];
                UnitCapacity = Stored("UnitCapacity").Value = draft[Capacity];
                ProductionFactor = Stored("Production").Value = draft[Production];
                EnemyDamageFactor = Stored("EnemyDamage").Value = draft[EnemyDamage];
                EnemyHealthFactor = Stored("EnemyHealth").Value = draft[EnemyHealth];
            }
            finally
            {
                config.SaveOnConfigSet = prevSave;
                config.Save();
            }

            // Never mutate gameDesc.combatSettings: GetClusterSeedKey() embeds its difficulty, so changing it shifts the galaxy key
            // (resetting factors and duplicating property.dsp metadata). Patches.HistoryCombatSettings redirects the 5 gameDesc reads to history.

            // Same bookkeeping as the game's own aggressiveness change, so metadata is not earned at a level that was left.
            history.minimalPropertyMultiplier = Math.Min(history.minimalPropertyMultiplier, MetadataMultiplier(history));
            history.minimalDifficulty = Math.Min(history.minimalDifficulty, c.difficulty);

            bool rescaleFleet = Math.Abs(ratio - 1f) > 0.0001f;
            SpaceSector sector = GameMain.data.spaceSector;
            if (sector?.dfHives != null)
                foreach (EnemyDFHiveSystem first in sector.dfHives)
                    for (EnemyDFHiveSystem hive = first; hive != null; hive = hive.nextSibling)
                    {
                        if (rescaleFleet && hive.lancerAssaultCountBase >= 1f) hive.lancerAssaultCountBase = ClampAssault(hive.lancerAssaultCountBase * ratio);
                        hive.CalcFormsSupply();
                    }
            if (GameMain.data.factories != null)
                foreach (PlanetFactory factory in GameMain.data.factories)
                    factory?.enemySystem?.CalcFormsSupply();
            // Only recompute attack thresholds when aggressiveness or attack frequency actually changed (calling on Passive/Dummy wipes counter-attack hatred).
            if (oldLevel != c.aggressiveLevel || Math.Abs(oldFreq - AttackFrequency) > 0.0001f)
                sector?.OnDFAggressivenessChanged(oldLevel, c.aggressiveLevel);
            if (threatDirty) ThreatLevel(draft[Threat]);  // only when that slider moved: it shows the highest meter, not each one
            threatDirty = false;
        }

        // A hive has 1440 lancer ports; capacity 1 keeps the game's own cap of 360.
        public static float FleetCap() => Math.Min(1440f, 360f * UnitCapacity);

        // The game resets the base below 1.
        public static float ClampAssault(float count) => Math.Max(2.5f, Math.Min(FleetCap(), count));

        public static int ScaleSupply(int supply) => ScaleSupply(supply, 0);

        public static int ScaleSupply(int supply, int portCount)
        {
            if (supply <= 0) return supply;
            int scaled = (int)Math.Min(int.MaxValue, Math.Max(0.0, supply * (double)UnitCapacity));
            return portCount > 0 ? Math.Min(portCount, scaled) : scaled;
        }

        // Enemy shots carry caster type Enemy; everything aimed at an enemy is the player's.
        public static int ScaleDamage(int damage, ETargetType target, ETargetType caster)
        {
            if (damage <= 0) return damage;
            float health = EnemyHealthFactor;
            if (target == ETargetType.Enemy) return health == 1f ? damage : Math.Max(1, (int)Math.Min(int.MaxValue, damage / (double)health));
            float enemy = EnemyDamageFactor;
            if (caster != ETargetType.Enemy || enemy == 1f) return damage;
            return Math.Max(1, (int)Math.Min(int.MaxValue, damage * (double)enemy));
        }

        public static int UnscaleEnemyDamage(int damage)
        {
            float enemy = EnemyDamageFactor;
            if (damage <= 0 || enemy == 1f) return damage;
            return (int)Math.Min(int.MaxValue, Math.Max(1.0, Math.Round(damage / (double)enemy)));
        }

        // 1e9 is the game's "never attacks" threshold for passive levels.
        public static int ScaleThreat(int threat) => threat >= 1000000000 ? threat : (int)Math.Min(int.MaxValue, Math.Max(1.0, threat / (double)AttackFrequency));

        public static int ScaleCount(int count) => count <= 0 ? count : Math.Max(1, (int)Math.Min(int.MaxValue, count * (double)FleetSizeFactor + 0.5));

        public static double SpreadChance() => SpreadFactor <= 0f ? -1.0 : 0.0625 * SpreadFactor;

        // Each hive sends at most one relay per demand check (every 600 ticks); a landed relay builds a ground base.
        public static int LandingPasses() => LandingFactor <= 1f ? 1 : (int)(LandingFactor + 0.5f);

        public static bool LandingCheckRuns(float roll) => LandingFactor >= 1f || roll < LandingFactor;

        public static float ScaleRelayDemand(float demand) => demand * Math.Max(1f, LandingFactor);

        // The game's limit: relays out at most 7 per rocky planet of the star (fewer in stars with many hives).
        public static int ScalePlanetRelayCap(int cap) => (int)(cap * (double)PerPlanetFactor);

        // Two significant digits, so a log slider lands on readable values.
        public static float Snap(float v)
        {
            if (v <= 0f) return 0f;
            int digits = Math.Max(0, Math.Min(15, 1 - (int)Math.Floor(Math.Log10(v))));
            return (float)Math.Round(v, digits);
        }

        public static float ToSlider(float min, float max, bool log, float v)
        {
            if (!log) return (v - min) / (max - min);
            if (v <= min) return 0f;
            return (float)(Math.Log(v / min) / Math.Log(max / min));
        }

        public static float FromSlider(float min, float max, bool log, bool zeroAtLeft, bool whole, float t)
        {
            if (zeroAtLeft && t < 0.01f) return 0f;
            if (whole) return (float)Math.Round(min + (max - min) * t);
            return Snap(log ? (float)(min * Math.Pow(max / min, t)) : min + (max - min) * t);
        }

        public static bool Matches(float[] preset, float[] values)
        {
            for (int i = 0; i < preset.Length; i++)
                if (!float.IsNaN(preset[i]) && Math.Abs(preset[i] - values[i]) > 0.001f) return false;
            return true;
        }

        // The Normal preset's value; initialGrowth defaults to 1 in vanilla CombatSettings.SetDefault().
        public static float NormalValue(int i)
        {
            if (i == NewGrowth) return 1f;
            float v = Presets[NormalPreset].Value[i];
            return float.IsNaN(v) ? Rows[i].Min : v;
        }

        // Where a row's slider sits at that value. Log ranges differ per row, so positions only compare against this mark.
        public static float Origin(int i) => ToSlider(Rows[i].Min, Rows[i].Max, Rows[i].Log, NormalValue(i));

        public static string FormatProfile(string name, float[] values) =>
            name + "=" + string.Join(";", values.Select((v, i) => i == Threat || i == Aggression && v < 0f ? "" : v.ToString("R", CultureInfo.InvariantCulture)).ToArray());  // threat is a one-time action, not a setting

        // Values outside a row's range are pulled in; empty or unreadable ones keep the current setting (NaN). Null: no profile.
        public static float[] ParseProfile(string text, out string name)
        {
            int eq = (text ?? "").LastIndexOf('=');
            name = eq > 0 ? text.Substring(0, eq).Trim() : "";
            if (name.Length == 0) return null;
            string[] parts = text.Substring(eq + 1).Split(';');
            var values = new float[Rows.Length];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = float.NaN;
                if (i == Threat || i >= parts.Length || !float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || float.IsNaN(v)) continue;
                v = Clamp(v, Rows[i].ZeroAtLeft ? 0f : Rows[i].Min, Rows[i].Max);
                values[i] = Rows[i].Whole ? (float)Math.Round(v) : v;
            }
            return values;
        }

        // The slot that holds this name, else the first free one; -1 when all are taken by other names.
        public static int ProfileSlot(string[] stored, string name, bool orFree)
        {
            int free = -1;
            for (int i = stored.Length - 1; i >= 0; i--)
            {
                bool used = ParseProfile(stored[i], out string n) != null;
                if (used && string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) return i;
                if (!used) free = i;
            }
            return orFree ? free : -1;
        }

        static string[] StoredProfiles => profiles.Select(p => p.Value).ToArray();

        static void SaveProfile()
        {
            string name = profileName.text.Trim();
            if (name.Length == 0) { UIRealtimeTip.Popup(Lang.T("Type a name for the profile first.")); return; }
            int slot = ProfileSlot(StoredProfiles, name, true);
            if (slot < 0) { UIRealtimeTip.Popup(Lang.F("All {0} profiles are in use: delete one, or save under one of their names.", ProfileSlots)); return; }
            profiles[slot].Value = FormatProfile(name, draft);
            ShowPresets();
            UIRealtimeTip.Popup(Lang.F("Profile saved: {0}", name));
        }

        static void DeleteProfile()
        {
            string name = profileName.text.Trim();
            int slot = ProfileSlot(StoredProfiles, name, false);
            if (slot < 0) { UIRealtimeTip.Popup(Lang.T("Click a profile, or type its name, to choose which one to delete.")); return; }
            profiles[slot].Value = "";
            profileName.text = "";
            ShowPresets();
            UIRealtimeTip.Popup(Lang.F("Profile deleted: {0}", name));
        }

        static void UseValues(float[] values)
        {
            for (int i = 0; i < draft.Length; i++)
                if (!float.IsNaN(values[i])) SetDraft(i, values[i]);
            ShowDraft();
        }

        static void SetDraft(int i, float value)
        {
            draft[i] = value;
            dirty = true;
            threatDirty |= i == Threat;
        }

        static string ValueText(int i)
        {
            var inv = CultureInfo.InvariantCulture;
            Row row = Rows[i];
            return i == Aggression ? (draft[i] >= 0 ? Lang.T(AggressionNames[(int)draft[i]]) : "?") : i == Threat ? draft[i].ToString("0", inv) + "%" : row.Whole ? draft[i].ToString("0", inv) : "×" + draft[i].ToString("0.###", inv);
        }

        // Every row reads "higher is harder", so the bar's side and colour say which way a setting left Normal.
        static void ShowRow(int i)
        {
            valueTexts[i].text = ValueText(i);
            valueTexts[i].color = Math.Abs(draft[i] - NormalValue(i)) > 0.001f ? Ink : Soft;
            float origin = Origin(i), value = sliders[i].value;
            var bar = deviations[i].rectTransform;
            bar.anchorMin = new Vector2(Math.Min(origin, value), 0f);
            bar.anchorMax = new Vector2(Math.Max(origin, value), 1f);
            deviations[i].color = value > origin ? Accent : Easier;
        }

        public static int RowCount => Rows.Length;

        public const int MaxHints = 4;

        // What a combination of sliders needs from the others, most important first; the panel shows the first MaxHints.
        public static List<string> Hints(float[] v, float[] opened)
        {
            var hints = new List<string>();
            bool dummy = v[Aggression] == 0f;
            bool passive = v[Aggression] == 1f;
            bool attackRaised = v[Frequency] > 1f || v[FleetSize] > 1f || v[FleetGrowth] > 1f || v[PowerThreat] > 1f || v[BattleThreat] > 1f || v[Threat] > 0f;
            if (dummy && (attackRaised || v[EnemyDamage] > 1f))
                hints.Add("Dummy never fights back: attack and enemy damage settings do nothing.");
            else if (passive && attackRaised)
                hints.Add("Passive never starts raids: attack settings have no effect (still defends).");
            if (v[Landing] == 0f) hints.Add("Ground bases landing 0: no new ground bases; bases already built stay.");
            else if ((v[Landing] > 1f || v[PerPlanet] > 1f) && v[Spread] <= 1f)
                hints.Add("Bases only land in star systems with a hive: raise Spread to reach empty systems.");
            if (v[Landing] >= 3f && v[Growth] <= 1f)
                hints.Add("Many landings need many relays: raise Build and replication speed too.");
            if (v[Spread] == 0f) hints.Add("Spread 0: no new hives in other star systems.");
            if (v[FleetSize] > 1f && (v[Capacity] <= 1f || v[Production] <= 1f))
                hints.Add("Bigger fleets need units: raise Unit capacity and Free unit production too.");
            if (v[Capacity] >= 5f || v[Production] >= 10f)
                hints.Add("Very high unit capacity or production can lower the frame rate.");
            if (Math.Abs(v[NewLevel] - opened[NewLevel]) > 0.001f)
                hints.Add("New hive level only affects hives founded from now on.");
            if (Math.Abs(v[NewGrowth] - opened[NewGrowth]) > 0.001f)
                hints.Add("New hive head start is only read at galaxy generation, not in-game.");
            return hints;
        }

        static void ShowHints()
        {
            List<string> hints = Hints(draft, opened);
            hintText.text = string.Join("\n", hints.Take(MaxHints).Select(h => "• " + Lang.T(h)).ToArray());
            // The panel is as tall as its hints need.
            combatPanelHeight = hintsTop + (hints.Count == 0 ? 0f : Mathf.Ceil(hintText.preferredHeight) + 8f);
            var root = (RectTransform)win.transform;
            root.sizeDelta = new Vector2(root.sizeDelta.x, combatPanelHeight);
        }

        static void ShowPresets()
        {
            for (int p = 0; p < Presets.Length; p++) presetButtons[p].highlighted = Matches(Presets[p].Value, draft);
            for (int p = 0; p < ProfileSlots; p++)
            {
                float[] values = ParseProfile(profiles[p].Value, out string name);
                profileButtons[p].gameObject.SetActive(values != null);
                if (values == null) continue;
                profileButtons[p].GetComponentInChildren<Text>().text = name;
                profileButtons[p].highlighted = Matches(values, draft);
            }
        }

        static void ShowDraft()
        {
            bool combat = GameMain.data.gameDesc.isCombatMode;
            content.SetActive(combat);
            noCombatText.gameObject.SetActive(!combat);
            var root = (RectTransform)win.transform;
            root.sizeDelta = new Vector2(root.sizeDelta.x, combat ? combatPanelHeight : 112f);
            if (!combat) return;
            syncing = true;
            for (int i = 0; i < Rows.Length; i++)
            {
                sliders[i].value = ToSlider(Rows[i].Min, Rows[i].Max, Rows[i].Log, draft[i]);
                ShowRow(i);
            }
            syncing = false;
            ShowPresets();
            ShowHints();
            GameHistoryData history = GameMain.data.history;
            var inv = CultureInfo.InvariantCulture;
            float liveMeta = MetadataMultiplier(history);
            float minMeta = Math.Min(history.minimalPropertyMultiplier, liveMeta);
            summaryText.text = Lang.F(Math.Abs(liveMeta - minMeta) > 0.005f ? "Difficulty {0}    Metadata ×{1} (live ×{2})" : "Difficulty {0}    Metadata ×{1}",
                history.combatSettings.difficulty.ToString("0.##", inv), minMeta.ToString("0.##", inv), liveMeta.ToString("0.##", inv));
        }

        // Builds the panel anew in the other language, where it stands and with what is set and typed in it.
        static void SetLanguage(Language l)
        {
            if (l == Lang.Current) return;
            language.Value = Lang.Current = l;
            var old = win;
            Vector2 at = ((RectTransform)old.transform).anchoredPosition;
            string typed = profileName.text;
            Build();
            UnityEngine.Object.Destroy(old);
            ((RectTransform)win.transform).anchoredPosition = at;
            profileName.text = typed;
            win.SetActive(true);
            win.transform.SetAsLastSibling();
            ShowDraft();
            ClampToCanvas((RectTransform)win.transform);
        }

        // Same frame and templates as PowerPlantCalc: the generator window with its contents and behaviour removed.
        static void Build()
        {
            const float Width = 610f, Height = 760f, Margin = 34f, LanguageTop = -58f, Top = LanguageTop - 32f, RowsTop = Top - 114f, RowStep = 24f, GroupGap = 9f;
            var src = UIRoot.instance?.uiGame?.generatorWindow?.transform;
            if (src == null) return;
            var buttonTpl = src.Find("ray-receiver/switch-button-1").gameObject;
            var labelTpl = src.Find("power-network-desc/desc-group/label-1").GetComponent<Text>();
            var valueTpl = src.Find("power-network-desc/desc-group/value-1").GetComponent<Text>();
            var thumbSprite = src.Find("boost-switch/thumb-rail/switch-thumb").GetComponent<Image>().sprite;

            var built = UnityEngine.Object.Instantiate(src.gameObject, src.parent, false);
            try
            {
            built.name = "Dark Fog Settings";
            UnityEngine.Object.DestroyImmediate(built.GetComponent<UIPowerGeneratorWindow>());
            foreach (Transform c in built.transform) if (c.name != "panel-bg") UnityEngine.Object.Destroy(c.gameObject);
            // One close button left: the box was sized for two (64 wide), so shrink it to the close button and keep its right edge.
            var box = (RectTransform)built.transform.Find("panel-bg/btn-box");
            UnityEngine.Object.DestroyImmediate(box.Find("menu-wnd-btn").gameObject);
            // 48 wide keeps the frame's slanted left end clear of the 32-wide hover area; right edge and X stay where the game has them.
            box.sizeDelta = new Vector2(48f, box.sizeDelta.y);
            box.anchoredPosition += new Vector2(8f, 0f);
            ((RectTransform)box.Find("close-wnd-btn")).anchoredPosition = new Vector2(8f, 0f);
            StripLocalizers(built);
            Backdrop(built.transform.Find("panel-bg"));
            var close = built.transform.Find("panel-bg/btn-box/close-wnd-btn").GetComponent<Button>();
            close.onClick = new Button.ButtonClickedEvent();
            close.onClick.AddListener(ClosePanel);
            var title = built.transform.Find("panel-bg/title-text").GetComponent<Text>();
            title.text = Lang.T("Dark Fog settings");
            title.rectTransform.sizeDelta = new Vector2(400f, title.rectTransform.sizeDelta.y);
            var root = (RectTransform)built.transform;
            root.anchoredPosition = new Vector2(-500f, 330f);
            root.sizeDelta = new Vector2(Width, Height);

            noCombatText = NewText(labelTpl, root, new Vector2(Margin, LanguageTop - 2f), new Vector2(Width - 2 * Margin - 160f, 20f), TextAnchor.MiddleLeft, Lang.T("This save has no combat mode."));
            var languages = new[] { "EN", "中文", "TR" };
            for (int i = 0; i < languages.Length; i++)
            {
                var l = (Language)i;
                NewButton(buttonTpl, root, new Vector2(Width - Margin - 146f + i * 50f, LanguageTop), new Vector2(46f, 24f), languages[i], () => SetLanguage(l)).highlighted = l == Lang.Current;
            }
            content = new GameObject("content", typeof(RectTransform));
            var area = (RectTransform)content.transform;
            area.SetParent(root, false);
            Place(area, Vector2.zero, new Vector2(Width, Height));

            for (int p = 0; p < Presets.Length; p++)
            {
                float[] values = Presets[p].Value;
                presetButtons[p] = NewButton(buttonTpl, area, new Vector2(Margin + p * 136f, Top), new Vector2(134f, 28f), Lang.T(Presets[p].Key), () => UseValues(values));
            }
            // Own presets: name, save and delete, then one button per saved profile.
            profileName = NewField(valueTpl, area, new Vector2(Margin, Top - 34f), new Vector2(270f, 28f));
            NewButton(buttonTpl, area, new Vector2(Margin + 272f, Top - 34f), new Vector2(134f, 28f), Lang.T("Save profile"), SaveProfile);
            NewButton(buttonTpl, area, new Vector2(Margin + 408f, Top - 34f), new Vector2(134f, 28f), Lang.T("Delete profile"), DeleteProfile);
            for (int p = 0; p < ProfileSlots; p++)
            {
                int slot = p;
                profileButtons[p] = NewButton(buttonTpl, area, new Vector2(Margin + p * 136f, Top - 68f), new Vector2(134f, 28f), "", () =>
                {
                    float[] values = ParseProfile(profiles[slot].Value, out string name);
                    if (values == null) return;
                    profileName.text = name;
                    UseValues(values);
                });
            }
            Card(area, new Vector2(Margin - 8f, RowsTop + 8f), new Vector2(Width - 2 * Margin + 16f, Rows.Length * RowStep + GroupStarts.Length * GroupGap + 12f), Well);
            float y = RowsTop;
            for (int r = 0; r < Rows.Length; r++)
            {
                int i = r;
                Row row = Rows[i];
                if (Array.IndexOf(GroupStarts, i) >= 0)
                {
                    y -= GroupGap;
                    Card(area, new Vector2(Margin, y + 7f), new Vector2(Width - 2 * Margin, 1f), Line);
                }
                NewText(labelTpl, area, new Vector2(Margin, y), new Vector2(190f, 20f), TextAnchor.MiddleLeft, Lang.T(row.Name));
                sliders[i] = NewSlider(i, thumbSprite, area, new Vector2(Margin + 194f, y), new Vector2(256f, 20f));
                valueTexts[i] = NewText(valueTpl, area, new Vector2(Margin + 454f, y), new Vector2(Width - 2 * Margin - 454f, 20f), TextAnchor.MiddleRight, "");
                y -= RowStep;
                sliders[i].onValueChanged.AddListener(t =>
                {
                    if (syncing) return;
                    SetDraft(i, FromSlider(row.Min, row.Max, row.Log, row.ZeroAtLeft, row.Whole, t));
                    ShowRow(i);
                    ShowPresets();
                    ShowHints();
                });
            }
            summaryText = NewText(valueTpl, area, new Vector2(Margin, y - 12f), new Vector2(Width - 2 * Margin, 24f), TextAnchor.MiddleLeft, "");
            summaryText.color = Ink;
            summaryText.fontSize = 16;
            var note = NewText(labelTpl, area, new Vector2(Margin, y - 38f), new Vector2(Width - 2 * Margin, 34f), TextAnchor.UpperLeft, Lang.T("Applies when you release the mouse. Threat level fills every attack meter once; 100% starts attacks. Hive count and starting hives are fixed at new game."));
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
            note.fontSize = 12;
            // Hints follow the sliders as they move, before the change is applied.
            hintText = NewText(labelTpl, area, new Vector2(Margin, y - 82f), new Vector2(Width - 2 * Margin, 1000f), TextAnchor.UpperLeft, "");  // the game's text wraps only in a box with a height
            hintText.verticalOverflow = VerticalWrapMode.Overflow;
            hintText.horizontalOverflow = HorizontalWrapMode.Wrap;
            hintText.fontSize = 12;
            hintText.color = Accent;
            float height = combatPanelHeight = hintsTop = -(y - 82f) + 22f;
            root.sizeDelta = new Vector2(Width, height);
            Place(area, Vector2.zero, new Vector2(Width, height));
            ClampToCanvas(root);
            built.SetActive(false);
            win = built;
            }
            catch
            {
                if (built != null) UnityEngine.Object.Destroy(built);
                throw;
            }
        }

        static readonly Vector3[] clampCorners = new Vector3[4];

        static void ClampToCanvas(RectTransform rt)
        {
            if (rt == null) return;
            var screen = rt.GetComponentInParent<Canvas>()?.rootCanvas?.transform as RectTransform;
            if (screen == null) return;
            Rect area = screen.rect;
            if (area.width <= 16f || area.height <= 16f) return;
            rt.GetWorldCorners(clampCorners);
            Vector2 min = screen.InverseTransformPoint(clampCorners[0]), max = min;
            for (int i = 1; i < 4; i++)
            {
                Vector2 p = screen.InverseTransformPoint(clampCorners[i]);
                if (p.x < min.x) min.x = p.x;
                if (p.x > max.x) max.x = p.x;
                if (p.y < min.y) min.y = p.y;
                if (p.y > max.y) max.y = p.y;
            }
            float dx = 0f, dy = 0f;
            if (max.x > area.xMax - 8f) dx += (area.xMax - 8f) - max.x;
            if (min.x + dx < area.xMin + 8f) dx += (area.xMin + 8f) - (min.x + dx);
            if (min.y < area.yMin + 8f) dy += (area.yMin + 8f) - min.y;
            if (max.y + dy > area.yMax - 8f) dy += (area.yMax - 8f) - (max.y + dy);
            if (dx != 0f || dy != 0f) rt.position += screen.TransformVector(new Vector2(dx, dy));
            Vector3 local = rt.localPosition;
            if (local.z != 0f) rt.localPosition = new Vector3(local.x, local.y, 0f);
        }

        // The options window's volume slider, reduced to a thin track, a Normal mark, a bar from that mark and the game's round switch thumb.
        static Slider NewSlider(int row, Sprite thumbSprite, Transform parent, Vector2 pos, Vector2 size)
        {
            const float Thumb = 12f;
            var s = UnityEngine.Object.Instantiate(UIRoot.instance.optionWindow.audioVolumeComp, parent, false);
            StripLocalizers(s.gameObject);
            s.gameObject.SetActive(true);
            foreach (var ub in s.GetComponentsInChildren<UIButton>(true)) UnityEngine.Object.DestroyImmediate(ub);  // they would recolour the thumb
            Place((RectTransform)s.transform, pos, size);
            s.onValueChanged = new Slider.SliderEvent();
            s.wholeNumbers = false;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.interactable = true;
            s.navigation = new Navigation { mode = Navigation.Mode.None };

            var hit = s.transform.Find("col")?.GetComponent<Image>();
            if (hit != null) hit.color = Color.clear;
            var clickArea = s.GetComponent<Image>();  // the visible track is too thin to click
            if (clickArea == null) clickArea = s.gameObject.AddComponent<Image>();
            clickArea.color = Color.clear;
            var background = s.transform.Find("Background");
            if (background != null)
            {
                foreach (Transform c in background) c.gameObject.SetActive(false);
                Track((RectTransform)background, 0f);
                Flat(background, Glass[0]);
            }
            var fillArea = (RectTransform)s.fillRect.parent;
            var fillAreaImage = fillArea.GetComponent<Image>();
            if (fillAreaImage != null) fillAreaImage.enabled = false;
            Track(fillArea, -Thumb);
            var fill = s.fillRect;
            s.fillRect = null;  // ShowRow draws the bar from the Normal mark, not from the left end
            fill.anchoredPosition = fill.sizeDelta = Vector2.zero;
            if (fill.GetComponent<Image>() == null) fill.gameObject.AddComponent<Image>();
            Flat(fill, Accent);
            deviations[row] = fill.GetComponent<Image>();
            var mark = Card(fillArea, Vector2.zero, new Vector2(1f, 10f), Soft).rectTransform;
            mark.anchorMin = mark.anchorMax = new Vector2(Origin(row), 0.5f);
            mark.pivot = new Vector2(0.5f, 0.5f);
            mark.anchoredPosition = Vector2.zero;

            var handle = s.handleRect;
            foreach (Transform c in handle) UnityEngine.Object.Destroy(c.gameObject);
            var slideArea = (RectTransform)handle.parent;
            slideArea.anchorMin = Vector2.zero;
            slideArea.anchorMax = Vector2.one;
            slideArea.anchoredPosition = Vector2.zero;
            slideArea.sizeDelta = new Vector2(-Thumb, 0f);
            handle.anchoredPosition = Vector2.zero;
            handle.sizeDelta = new Vector2(Thumb, -8f);  // rows are 20 tall, so the thumb is round
            var thumb = handle.GetComponent<Image>();
            if (thumb == null) thumb = handle.gameObject.AddComponent<Image>();
            Flat(handle, Ink);
            thumb.sprite = thumbSprite;
            s.targetGraphic = thumb;
            s.transition = Selectable.Transition.ColorTint;
            var tint = ColorBlock.defaultColorBlock;
            tint.normalColor = new Color(0.82f, 0.82f, 0.82f);
            tint.highlightedColor = Color.white;
            tint.pressedColor = new Color(1f, 0.66f, 0.42f);
            s.colors = tint;
            return s;
        }

        static void Track(RectTransform rt, float inset)
        {
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(inset, 3f);
        }

        static void Flat(Transform t, Color color)
        {
            var image = t.GetComponent<Image>();
            if (image == null) return;
            image.sprite = null;
            image.type = Image.Type.Simple;
            image.material = null;
            image.color = color;
            image.enabled = true;
        }

        static Text NewText(Text tpl, Transform parent, Vector2 pos, Vector2 size, TextAnchor align, string text)
        {
            var t = UnityEngine.Object.Instantiate(tpl, parent, false);
            StripLocalizers(t.gameObject);
            Place(t.rectTransform, pos, size);
            t.alignment = align;
            t.text = text;
            t.material = null;  // the value template's material overdrives bright colours into a glow
            t.color = Soft;
            t.raycastTarget = false;
            return t;
        }

        static InputField NewField(Text tpl, Transform parent, Vector2 pos, Vector2 size)
        {
            var bg = Card(parent, pos, size, Well);
            bg.raycastTarget = true;
            var text = NewText(tpl, bg.transform, new Vector2(10f, 0f), new Vector2(size.x - 20f, size.y), TextAnchor.MiddleLeft, "");
            text.color = Ink;
            text.supportRichText = false;
            var hint = NewText(tpl, bg.transform, new Vector2(10f, 0f), new Vector2(size.x - 20f, size.y), TextAnchor.MiddleLeft, Lang.T("Profile name"));
            hint.color = new Color(Soft.r, Soft.g, Soft.b, 0.5f);
            var field = bg.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            field.placeholder = hint;
            field.targetGraphic = bg;
            field.characterLimit = 14;  // fits a profile button
            field.caretColor = Ink;
            field.selectionColor = new Color32(253, 150, 94, 110);
            return field;
        }

        static UIButton NewButton(GameObject tpl, Transform parent, Vector2 pos, Vector2 size, string label, UnityEngine.Events.UnityAction onClick)
        {
            var go = UnityEngine.Object.Instantiate(tpl, parent, false);
            StripLocalizers(go);
            go.SetActive(true);
            Place((RectTransform)go.transform, pos, size);
            go.GetComponentInChildren<Text>().text = label;
            var b = go.GetComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(onClick);
            var ub = go.GetComponent<UIButton>();
            ub.tips.tipTitle = "";
            ub.tips.tipText = "";
            Style(go, Glass, 14);
            return ub;
        }

        static void Style(GameObject go, Color[] palette, int fontSize)
        {
            var label = go.GetComponentInChildren<Text>();
            foreach (var t in go.GetComponent<UIButton>().transitions)
            {
                if (t.target == null) continue;
                bool isText = t.target is Text;
                t.normalColor = t.disabledColor = isText ? palette[3] : palette[0];
                t.mouseoverColor = isText ? palette[3] : palette[1];
                t.pressedColor = isText ? palette[3] : palette[2];
                t.highlightColorOverride = isText ? AccentInk : Accent;
                t.alphaOnly = false;
                t.mouseoverSize = t.pressedSize = t.highlightSizeMultiplier = 1f;
            }
            go.GetComponent<UIButton>().highlighted = false;  // the cloned template is the receiver's selected mode
            go.GetComponent<Button>().transition = Selectable.Transition.None;
            var fill = go.GetComponent<Image>();
            fill.material = null;  // the template's widget material boosts alpha, so colours would not read as written
            fill.color = palette[0];
            label.color = palette[3];
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            var rt = label.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = rt.sizeDelta = Vector2.zero;
        }

        // Deepens the game's glass so text holds on bright ground. The panel's own sprite keeps the cut corners; first child, so border, title and close button stay on top.
        static void Backdrop(Transform panel)
        {
            var bg = panel.GetComponent<Image>();
            var scrim = new GameObject("scrim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            scrim.transform.SetParent(panel, false);
            scrim.transform.SetAsFirstSibling();
            scrim.rectTransform.anchorMin = Vector2.zero;
            scrim.rectTransform.anchorMax = Vector2.one;
            scrim.rectTransform.anchoredPosition = scrim.rectTransform.sizeDelta = Vector2.zero;
            scrim.sprite = bg.sprite;
            scrim.type = bg.type;
            scrim.color = Scrim;
            scrim.raycastTarget = false;
        }

        static Image Card(Transform parent, Vector2 pos, Vector2 size, Color color)
        {
            var image = new GameObject("card", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            Place(image.rectTransform, pos, size);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
        }

        // Cloned game texts would otherwise be reset to their original translation keys.
        static void StripLocalizers(GameObject go)
        {
            foreach (var l in go.GetComponentsInChildren<Localizer>(true)) UnityEngine.Object.DestroyImmediate(l);
        }
    }

    public static class Patches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(EvolveData), nameof(EvolveData.GetSpaceThreatMaxByWaves))]
        [HarmonyPatch(typeof(EvolveData), nameof(EvolveData.GetGroundThreatMaxByWaves))]
        static void ThreatMax(ref int __result) => __result = Plugin.ScaleThreat(__result);

        [HarmonyPrefix, HarmonyPatch(typeof(EvolveData), nameof(EvolveData.GetGoundAssaultCountByWaves))]
        static void GroundWave(ref int wave)
        {
            if (wave > 0) wave = (int)(wave * Plugin.FleetGrowthFactor + 0.5f);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(EvolveData), nameof(EvolveData.GetGoundAssaultCountByWaves))]
        static void GroundCount(ref int cnt0, ref int cnt1, ref int ap0, ref int ap1)
        {
            // Ground bases have fixed formation port limits (72 raiders, 108 rangers); requesting more stalls assembly forever.
            cnt0 = Math.Min(72, Plugin.ScaleCount(cnt0));
            cnt1 = Math.Min(108, Plugin.ScaleCount(cnt1));
            ap0 = Math.Min(72, Plugin.ScaleCount(ap0));
            ap1 = Math.Min(108, Plugin.ScaleCount(ap1));
        }

        [HarmonyPostfix, HarmonyPatch(typeof(EnemyDFHiveSystem), nameof(EnemyDFHiveSystem.GetLancerAssaultCountInitial))]
        static void SpaceInitial(ref float __result)
        {
            if (__result > 0f) __result = Plugin.ClampAssault(__result * Plugin.FleetSizeFactor);
        }

        // The base already carries the size factor, so each wave's step has to carry it too.
        [HarmonyPostfix, HarmonyPatch(typeof(EnemyDFHiveSystem), nameof(EnemyDFHiveSystem.GetLancerAssaultCountIncrement))]
        static void SpaceIncrement(ref float __result) => __result *= Plugin.FleetSizeFactor * Plugin.FleetGrowthFactor;

        // Sync custom factors as soon as a save loads or starts so Import() sees the right galaxy immediately.
        [HarmonyPostfix, HarmonyPatch(typeof(GameData), nameof(GameData.Import))]
        [HarmonyPatch(typeof(GameData), nameof(GameData.SetForNewGame))]
        static void SyncOnLoad(GameData __instance) => Plugin.SyncGalaxy(__instance);

        // Esc closes only the panel instead of opening the pause menu.
        [HarmonyPostfix, HarmonyPatch(typeof(VFInput), nameof(VFInput.UpdateGameStates))]
        static void Escape()
        {
            if (!VFInput.escape || !Plugin.Open) return;
            VFInput.UseEscape();
            Plugin.ClosePanel();
        }

        // Redirect the 5 vanilla reads of gameDesc.combatSettings.{growthSpeedFactor,battleThreatFactor} to history.combatSettings
        // so gameDesc (and thus GetClusterSeedKey() / property.dsp metadata identity) never has to be mutated.
        [HarmonyTranspiler]
        [HarmonyPatch(typeof(DFSCoreComponent), nameof(DFSCoreComponent.LogicTick))]
        [HarmonyPatch(typeof(DFSCoreComponent), nameof(DFSCoreComponent.LogicTickVirtual))]
        [HarmonyPatch(typeof(DFTinderComponent), nameof(DFTinderComponent.PrepareDispatchLogic))]
        [HarmonyPatch(typeof(DFRelayComponent), nameof(DFRelayComponent.ArriveBase))]
        [HarmonyPatch(typeof(DFRelayComponent), nameof(DFRelayComponent.RelaySailLogic))]
        static IEnumerable<CodeInstruction> HistoryCombatSettings(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var code = instructions.ToList();
            FieldInfo gameDesc = AccessTools.Field(typeof(GameData), nameof(GameData.gameDesc));
            FieldInfo history = AccessTools.Field(typeof(GameData), nameof(GameData.history));
            FieldInfo descCombat = AccessTools.Field(typeof(GameDesc), nameof(GameDesc.combatSettings));
            FieldInfo histCombat = AccessTools.Field(typeof(GameHistoryData), nameof(GameHistoryData.combatSettings));
            FieldInfo growth = AccessTools.Field(typeof(CombatSettings), nameof(CombatSettings.growthSpeedFactor));
            FieldInfo battle = AccessTools.Field(typeof(CombatSettings), nameof(CombatSettings.battleThreatFactor));
            int found = 0;
            for (int i = 0; i + 2 < code.Count; i++)
            {
                if (code[i].opcode == OpCodes.Ldfld && Equals(code[i].operand, gameDesc)
                    && (code[i + 1].opcode == OpCodes.Ldflda || code[i + 1].opcode == OpCodes.Ldfld) && Equals(code[i + 1].operand, descCombat)
                    && code[i + 2].opcode == OpCodes.Ldfld && (Equals(code[i + 2].operand, growth) || Equals(code[i + 2].operand, battle)))
                {
                    code[i].operand = history;
                    code[i + 1].operand = histCombat;
                    found++;
                }
            }
            if (found != 1) throw new InvalidOperationException("DarkFogTuner: gameDesc.combatSettings read not found in " + __originalMethod.DeclaringType?.Name + "." + __originalMethod.Name + " (" + found + ")");
            return code;
        }

        [HarmonyTranspiler, HarmonyPatch(typeof(DFTinderComponent), nameof(DFTinderComponent.PrepareDispatchLogic))]
        static IEnumerable<CodeInstruction> TinderChance(IEnumerable<CodeInstruction> instructions)
        {
            int found = 0;
            foreach (CodeInstruction code in instructions)
            {
                if (code.opcode == OpCodes.Ldc_R8 && (double)code.operand == 0.0625)
                {
                    found++;
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Plugin), nameof(Plugin.SpreadChance))).WithLabels(code.labels);
                }
                else yield return code;
            }
            if (found != 1) throw new InvalidOperationException("DarkFogTuner: tinder launch chance not found (" + found + "); game code changed");
        }

        // Below x1 a hive skips demand checks; above x1 RelayLimits raises the per-check dispatch cap (num17) in a single pass,
        // avoiding stale idleRelayCount overshoot, suppression RNG distortion and repeated Debug.Log spam.
        [HarmonyPrefix, HarmonyPatch(typeof(EnemyDFHiveSystem), nameof(EnemyDFHiveSystem.DetermineRelayDemand))]
        static bool LandingCheck() => Plugin.LandingCheckRuns(UnityEngine.Random.value);

        // Guard against fixed 256-slot idleRelayIds overflow on high PerPlanetFactor in large Galactic Scale systems.
        [HarmonyPrefix, HarmonyPatch(typeof(EnemyDFHiveSystem), nameof(EnemyDFHiveSystem.AddIdleRelay))]
        static void EnsureIdleRelayCapacity(EnemyDFHiveSystem __instance)
        {
            if (__instance.idleRelayIds != null && __instance.idleRelayCount >= __instance.idleRelayIds.Length)
                Array.Resize(ref __instance.idleRelayIds, Math.Max(256, __instance.idleRelayIds.Length * 2));
        }

        // The demand (scaled by maxDensity), the per-star planet cap, and the single-pass dispatch limit num17 = min(num13, LandingPasses()).
        [HarmonyTranspiler, HarmonyPatch(typeof(EnemyDFHiveSystem), nameof(EnemyDFHiveSystem.DetermineRelayDemand))]
        static IEnumerable<CodeInstruction> RelayLimits(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            int density = code.FindIndex(c => c.opcode == OpCodes.Ldfld && c.operand is FieldInfo f && f.Name == nameof(CombatSettings.maxDensity));
            int demand = density < 0 ? -1 : code.FindIndex(density, c => c.opcode.Name.StartsWith("stloc"));
            int hives = code.FindIndex(c => c.opcode == OpCodes.Ldfld && c.operand is FieldInfo f && f.Name == nameof(StarData.maxHiveCount));
            int cap = hives < 0 ? -1 : code.FindIndex(hives, c => c.opcode == OpCodes.Mul);
            int neutral = cap < 0 ? -1 : code.FindIndex(cap, c => c.opcode == OpCodes.Ldfld && c.operand is FieldInfo f && f.Name == nameof(EnemyDFHiveSystem.relayNeutralizedCounter));
            if (demand < 0 || cap < 0 || cap < demand || neutral < 0) throw new InvalidOperationException("DarkFogTuner: relay demand or planet cap not found; game code changed");

            // Right before `relayNeutralizedCounter`, vanilla computes `int num17 = (num13 >= 1) ? 1 : num13;`.
            // In Release IL `if (num13 <= 0) return;` jumps to the method's trailing ret rather than emitting an inline ret.
            int winStart = Math.Max(cap + 1, neutral - 14);
            MethodInfo landingPasses = AccessTools.Method(typeof(Plugin), nameof(Plugin.LandingPasses));
            int dispatchReplaced = 0;
            for (int i = winStart; i < neutral; i++)
            {
                if (code[i].opcode == OpCodes.Ldc_I4_1)
                {
                    code[i] = new CodeInstruction(OpCodes.Call, landingPasses).WithLabels(code[i].labels);
                    dispatchReplaced++;
                }
            }
            if (dispatchReplaced != 2)
            {
                string dump = string.Join("; ", Enumerable.Range(winStart, neutral - winStart).Select(k => k + ":" + code[k].opcode + "(" + code[k].operand + ")"));
                throw new InvalidOperationException("DarkFogTuner: relay dispatch cap pattern changed (" + dispatchReplaced + ") [" + dump + "]");
            }

            code.Insert(cap + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Plugin), nameof(Plugin.ScalePlanetRelayCap))));
            var demandCall = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Plugin), nameof(Plugin.ScaleRelayDemand)));
            demandCall.MoveLabelsFrom(code[demand]);
            code.Insert(demand, demandCall);
            return code;
        }

        [ThreadStatic] static bool producing;
        [ThreadStatic] static double spaceProdFrac, groundProdFrac;

        internal static int ExtraPasses(float factor, ref double frac)
        {
            if (factor <= 1f) { frac = 0.0; return 0; }
            double extra = factor - 1.0;
            int whole = (int)Math.Floor(extra + 1e-6);
            double rem = extra - whole;
            if (rem > 1e-6)
            {
                frac += rem;
                if (frac >= 1.0 - 1e-9) { whole++; frac -= 1.0; }
            }
            return whole;
        }

        // The game forces turboRatio to 1, so extra production has to run the replicator again; matter, energy and matterConsumeStat are preserved so extra passes are truly free.
        [HarmonyPostfix, HarmonyPatch(typeof(DFSReplicatorComponent), nameof(DFSReplicatorComponent.LogicTick))]
        static void SpaceProduction(ref DFSReplicatorComponent __instance, EnemyDFHiveSystem hive, EnemyBuilderComponent[] builderPool, EAggressiveLevel agglv, float turboRatio, bool isLocal)
        {
            float factor = Plugin.ProductionFactor;
            if (producing || factor <= 1f || builderPool == null || __instance.builderId <= 0 || __instance.builderId >= builderPool.Length) return;
            if (hive?.forms == null || __instance.productFormId < 0 || __instance.productFormId >= hive.forms.Length) return;
            ref EnemyBuilderComponent builder = ref builderPool[__instance.builderId];
            if (builder.state < 3) return;
            EnemyFormation form = hive.forms[__instance.productFormId];
            if (form == null || form.vacancyCount <= 0 || form.supplyBalance <= 0) return;
            int extra = ExtraPasses(factor, ref spaceProdFrac);
            if (extra <= 0) return;
            producing = true;
            try
            {
                for (int i = 0; i < extra && builder.state >= 3 && form.vacancyCount > 0 && form.supplyBalance > 0; i++)
                {
                    int savedMatter = builder.matter, savedEnergy = builder.energy, savedStat = hive.matterConsumeStat;
                    builder.matter = Math.Max(savedMatter, __instance.productSpMatter);
                    builder.energy = Math.Max(savedEnergy, __instance.productSpEnergy);
                    __instance.LogicTick(hive, builderPool, agglv, turboRatio, isLocal);
                    builder.matter = savedMatter;
                    builder.energy = savedEnergy;
                    hive.matterConsumeStat = savedStat;
                }
            }
            finally { producing = false; }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(DFGReplicatorComponent), nameof(DFGReplicatorComponent.LogicTick))]
        static void GroundProduction(ref DFGReplicatorComponent __instance, DFGBaseComponent gbase, EnemyBuilderComponent[] builderPool, EAggressiveLevel agglv, float turboRatio, bool isLocal)
        {
            float factor = Plugin.ProductionFactor;
            if (producing || factor <= 1f || builderPool == null || __instance.builderId <= 0 || __instance.builderId >= builderPool.Length) return;
            if (gbase?.forms == null || __instance.productFormId < 0 || __instance.productFormId >= gbase.forms.Length) return;
            ref EnemyBuilderComponent builder = ref builderPool[__instance.builderId];
            if (builder.state < 3) return;
            EnemyFormation form = gbase.forms[__instance.productFormId];
            if (form == null || form.vacancyCount <= 0 || form.supplyBalance <= 0) return;
            int extra = ExtraPasses(factor, ref groundProdFrac);
            if (extra <= 0) return;
            producing = true;
            try
            {
                for (int i = 0; i < extra && builder.state >= 3 && form.vacancyCount > 0 && form.supplyBalance > 0; i++)
                {
                    int savedMatter = builder.matter, savedEnergy = builder.energy;
                    builder.matter = Math.Max(savedMatter, __instance.productSpMatter);
                    builder.energy = Math.Max(savedEnergy, __instance.productSpEnergy);
                    __instance.LogicTick(gbase, builderPool, agglv, turboRatio, isLocal);
                    builder.matter = savedMatter;
                    builder.energy = savedEnergy;
                }
            }
            finally { producing = false; }
        }

        // An unrealized hive returns before recomputing supply, so scaling it there would compound.
        [HarmonyPostfix, HarmonyPatch(typeof(EnemyDFHiveSystem), nameof(EnemyDFHiveSystem.CalcFormsSupply))]
        static void SpaceSupply(EnemyDFHiveSystem __instance)
        {
            if (!__instance.realized || __instance.forms == null) return;
            foreach (EnemyFormation form in __instance.forms) form.supply = Plugin.ScaleSupply(form.supply, form.portCount);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(EnemyDFGroundSystem), nameof(EnemyDFGroundSystem.CalcFormsSupply))]
        static void GroundSupply(EnemyDFGroundSystem __instance)
        {
            DFGBaseComponent[] bases = __instance.bases.buffer;
            for (int i = 1; i < __instance.bases.cursor; i++)
                if (bases[i] != null && bases[i].id == i && bases[i].forms != null)
                    foreach (EnemyFormation form in bases[i].forms) form.supply = Plugin.ScaleSupply(form.supply, form.portCount);
        }

        [HarmonyTranspiler, HarmonyPatch(typeof(EnemyDFHiveSystem), nameof(EnemyDFHiveSystem.AssaultingWavesDetermineAI))]
        static IEnumerable<CodeInstruction> SpaceFleetCap(IEnumerable<CodeInstruction> instructions)
        {
            int found = 0;
            foreach (CodeInstruction code in instructions)
            {
                if (code.opcode == OpCodes.Ldc_R4 && (float)code.operand == 360f)
                {
                    found++;
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Plugin), nameof(Plugin.FleetCap))).WithLabels(code.labels);
                }
                else yield return code;
            }
            if (found != 2) throw new InvalidOperationException("DarkFogTuner: space fleet cap not found; game code changed");
        }

        [ThreadStatic] static int expDamage;

        public static int CaptureAndScaleEnemyDamage(int postArmorDamage)
        {
            if (Plugin.EnemyHealthFactor == 1f || postArmorDamage <= 0) { expDamage = 0; return postArmorDamage; }
            expDamage = postArmorDamage;
            return Plugin.ScaleDamage(postArmorDamage, ETargetType.Enemy, ETargetType.None);
        }

        // Scale enemy-inflicted damage in Prefix; enemy durability is scaled post-armor via transpiler so armor, floor, forecast and EXP stay accurate.
        [HarmonyPrefix, HarmonyAfter("com.ckcz123.DSP_Battle"), HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageObject))]
        static void DamageSpace(ref int damage, ref SkillTarget target, ref SkillTarget caster)
        {
            if (target.type != ETargetType.Enemy) damage = Plugin.ScaleDamage(damage, target.type, caster.type);
        }

        [HarmonyPrefix, HarmonyAfter("com.ckcz123.DSP_Battle"), HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageGroundObjectByLocalCaster))]
        static void DamageGroundLocal(ref int damage, ref SkillTargetLocal target, ref SkillTargetLocal caster)
        {
            if (target.type != ETargetType.Enemy) damage = Plugin.ScaleDamage(damage, target.type, caster.type);
        }

        [HarmonyPrefix, HarmonyAfter("com.ckcz123.DSP_Battle"), HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageGroundObjectByRemoteCaster))]
        static void DamageGroundRemote(ref int damage, ref SkillTargetLocal target, ref SkillTarget caster)
        {
            if (target.type != ETargetType.Enemy) damage = Plugin.ScaleDamage(damage, target.type, caster.type);
        }

        [HarmonyTranspiler, HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageObject))]
        static IEnumerable<CodeInstruction> DamageSpaceEnemy(IEnumerable<CodeInstruction> instructions) => InjectPostArmorEnemyScale(instructions, 1, nameof(SkillSystem.DamageObject));

        [HarmonyTranspiler, HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageGroundObjectByLocalCaster))]
        static IEnumerable<CodeInstruction> DamageGroundLocalEnemy(IEnumerable<CodeInstruction> instructions) => InjectPostArmorEnemyScale(instructions, 2, nameof(SkillSystem.DamageGroundObjectByLocalCaster));

        [HarmonyTranspiler, HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageGroundObjectByRemoteCaster))]
        static IEnumerable<CodeInstruction> DamageGroundRemoteEnemy(IEnumerable<CodeInstruction> instructions) => InjectPostArmorEnemyScale(instructions, 2, nameof(SkillSystem.DamageGroundObjectByRemoteCaster));

        static IEnumerable<CodeInstruction> InjectPostArmorEnemyScale(IEnumerable<CodeInstruction> instructions, int damageArg, string methodName)
        {
            var code = instructions.ToList();
            int floorIdx = -1;
            for (int i = 0; i + 2 < code.Count; i++)
            {
                if (code[i].LoadsConstant(100) && code[i + 2].opcode == OpCodes.Div) { floorIdx = i; break; }
            }
            FieldInfo combatStatId = AccessTools.Field(typeof(EnemyData), nameof(EnemyData.combatStatId));
            int statIdx = floorIdx < 0 ? -1 : code.FindIndex(floorIdx, c => c.opcode == OpCodes.Ldfld && Equals(c.operand, combatStatId));
            if (statIdx < 0) throw new InvalidOperationException("DarkFogTuner: post-armor enemy damage anchor not found in " + methodName);
            // Stack holds `ref EnemyData` right before `ldfld EnemyData::combatStatId`; ldarg/call/starg is stack-neutral.
            var insert = new[]
            {
                new CodeInstruction(OpCodes.Ldarg, damageArg),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Patches), nameof(CaptureAndScaleEnemyDamage))),
                new CodeInstruction(OpCodes.Starg, damageArg),
            };
            insert[0].MoveLabelsFrom(code[statIdx]);
            code.InsertRange(statIdx, insert);
            return code;
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageObject))]
        [HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageGroundObjectByLocalCaster))]
        [HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageGroundObjectByRemoteCaster))]
        static void ClearExpDamage() => expDamage = 0;

        [HarmonyPrefix]
        [HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.AddSpaceEnemyExp))]
        [HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.AddGroundEnemyExp))]
        static void RestoreEnemyExp(ref float damage)
        {
            if (expDamage > 0) { damage = expDamage; expDamage = 0; }
        }

        // Turrets stop firing at targets they expect to die, so the forecast matches the post-armor real hit exactly.
        [HarmonyPostfix, HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.CalculateDamageIncoming))]
        static void DamageForecast(ref int __result, ref SkillTarget target)
        {
            if (target.type == ETargetType.Enemy) __result = Plugin.ScaleDamage(__result, ETargetType.Enemy, ETargetType.None);
        }

        // Mecha personal energy shield resists enemy damage before DamageObject / DamageGroundObjectBy*.
        [HarmonyPrefix, HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.MechaEnergyShieldResist), new[] { typeof(SkillTarget), typeof(int) }, new[] { ArgumentType.Normal, ArgumentType.Ref })]
        static void MechaShieldSpaceHit(ref int damage) => damage = Plugin.ScaleDamage(damage, ETargetType.Player, ETargetType.Enemy);

        [HarmonyPostfix, HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.MechaEnergyShieldResist), new[] { typeof(SkillTarget), typeof(int) }, new[] { ArgumentType.Normal, ArgumentType.Ref })]
        static void MechaShieldSpaceRemainder(ref int damage) => damage = Plugin.UnscaleEnemyDamage(damage);

        [HarmonyPrefix, HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.MechaEnergyShieldResist), new[] { typeof(SkillTargetLocal), typeof(int), typeof(int) }, new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Ref })]
        static void MechaShieldGroundHit(ref int damage) => damage = Plugin.ScaleDamage(damage, ETargetType.Player, ETargetType.Enemy);

        [HarmonyPostfix, HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.MechaEnergyShieldResist), new[] { typeof(SkillTargetLocal), typeof(int), typeof(int) }, new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Ref })]
        static void MechaShieldGroundRemainder(ref int damage) => damage = Plugin.UnscaleEnemyDamage(damage);

        // Only enemy shots reach the planetary shield. It pays the scaled hit; what passes through is unscaled again, because DamageObject scales it next.
        [HarmonyPrefix, HarmonyPatch(typeof(PlanetATField), nameof(PlanetATField.TakeDamage))]
        static void ShieldHit(ref int damage) => damage = Plugin.ScaleDamage(damage, ETargetType.None, ETargetType.Enemy);

        [HarmonyPostfix, HarmonyPatch(typeof(PlanetATField), nameof(PlanetATField.TakeDamage))]
        static void ShieldRemainder(ref int __result) => __result = Plugin.UnscaleEnemyDamage(__result);
    }
}
