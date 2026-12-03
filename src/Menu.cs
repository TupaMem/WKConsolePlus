using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WKConsolePlus
{
    // One grid card (item, perk or entity): click/hover receiver plus the data used by the category tree and search.
    // A card can belong to several categories (e.g. a Delta perk also listed under Standard).
    internal class Card : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public Action<PointerEventData.InputButton, bool, bool> OnClick; // button, shift, ctrl
        public Action OnHover, OnExit;
        public string Filter = "", PerkId = "", PrefabName = "";
        public List<(string top, string sub)> Cats = new List<(string, string)>();
        public TMP_Text Badge;
        public Image Border, Fill;
        public Color Rest = Menu.AmberDim;
        public RectTransform IconRt;
        public int Index;
        public bool Flagged;

        public void OnPointerClick(PointerEventData e) =>
            OnClick?.Invoke(e.button, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift), Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl));
        public void OnPointerEnter(PointerEventData e) { Border.color = Menu.Red; Fill.color = Menu.Hi; OnHover?.Invoke(); }
        public void OnPointerExit(PointerEventData e) { Border.color = Rest; Fill.color = Menu.Panel; OnExit?.Invoke(); }
        void OnDisable() { if (Border) { Border.color = Rest; Fill.color = Menu.Panel; } OnExit?.Invoke(); }

        // Replaces the 2D sprite with a rendered 3D preview.
        public void SetPreview(Texture t)
        {
            foreach (var im in IconRt.GetComponentsInChildren<Image>()) im.enabled = false;
            var raw = new GameObject("Preview", typeof(RectTransform)).AddComponent<RawImage>();
            raw.transform.SetParent(IconRt, false);
            var rt = (RectTransform)raw.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            raw.texture = t; raw.raycastTarget = false;
        }
    }

    internal static class Menu
    {
        // Station-computer look: brown background, amber text, red highlights, 2px square borders.
        static readonly Color Bg = new Color(0.14f, 0.085f, 0.04f, 0.97f);
        internal static readonly Color Panel = new Color(0.09f, 0.055f, 0.025f, 1f);
        internal static readonly Color PanelDark = new Color(0.065f, 0.038f, 0.016f, 1f); // sub-category rows
        internal static readonly Color Hi = new Color(0.27f, 0.10f, 0.04f, 1f);
        internal static readonly Color Amber = new Color(1f, 0.72f, 0.15f, 1f);
        internal static readonly Color AmberDim = new Color(0.58f, 0.42f, 0.12f, 1f);
        internal static readonly Color Red = new Color(0.92f, 0.22f, 0.12f, 1f);

        static GameObject canvas, window, dialog, tip, itemScroll, perkScroll, entityScroll, propScroll;
        static Transform itemGrid, perkGrid, entityGrid, propGrid, treeContent;
        static RectTransform tipRt, infoRt, hintRt;
        static GameObject delAllBtn, delManualBtn;
        static TMP_InputField search;
        static TMP_Text info, hint, tipText;
        static readonly Image[] tabBorders = new Image[4];
        static bool built, prevShowCursor, fontsLogged;
        static int tab; // 0 items, 1 perks, 2 entities
        static string selTop, selSub;
        static readonly HashSet<string> expanded = new HashSet<string>();
        static readonly List<Card> itemCards = new List<Card>(), perkCards = new List<Card>(), entityCards = new List<Card>(), propCards = new List<Card>();
        static readonly List<GameObject> treeRows = new List<GameObject>();
        static readonly List<GameObject> manualSpawns = new List<GameObject>(); // entities we spawned by hand
        // Never listed: a copy of the player would take over ENT_Player.playerObject and Inventory.instance.
        // Tracker has no model of its own in the asset; Prop_Generic is not wanted in the props tab.
        static readonly HashSet<string> Excluded = new HashSet<string> { "CL_Player", "DEN_Pseudopod", "Denizen_Tracker", "Prop_Generic" };
        static bool IsExcluded(string name) => Excluded.Contains(name) || name.IndexOf("Death_Floor", StringComparison.OrdinalIgnoreCase) >= 0;

        public static bool IsOpen => window != null && window.activeSelf;

        public static bool ShouldForceClose() =>
            CommandConsole.IsConsoleVisible() || CL_GameManager.gMan == null || CL_GameManager.gMan.isPaused || CL_GameManager.isDead();

        public static void Toggle() { if (IsOpen) Close(); else Open(); }

        static void Open()
        {
            if (CommandConsole.instance == null || CL_GameManager.gMan == null || CommandConsole.IsConsoleVisible()) return;
            if (!built) Build();
            Refill();
            window.SetActive(true);
            dialog.SetActive(!CommandConsole.cheatsEnabled);
            prevShowCursor = CL_GameManager.showCursor;
            CL_GameManager.showCursor = true; // the game re-hides the cursor every frame unless this is set
            Cursor.lockState = CursorLockMode.None;
            CL_GameManager.gMan.lockPlayerInput = true;
        }

        public static void Close()
        {
            if (window != null) { window.SetActive(false); tip.SetActive(false); }
            if (CL_GameManager.gMan == null) return;
            CL_GameManager.showCursor = prevShowCursor;
            CL_GameManager.gMan.lockPlayerInput = false;
            if (!CL_GameManager.isDead() && !CL_GameManager.gMan.isPaused) Cursor.lockState = CursorLockMode.Locked;
        }

        // Called every frame from Plugin.Update.
        public static void Tick()
        {
            if (!IsOpen) return;
            Cursor.lockState = CursorLockMode.None;
            if (tip.activeSelf) PlaceTip();
        }

        // ---------- categories ----------

        static readonly string[] PerkTops = { "std", "debuff", "unstable", "delta", "rho", "chimney", "trinket", "bind", "dev" };
        static readonly string[] ItemTops = { "weapons", "tools", "consumables", "disks", "trinkets", "artifacts", "misc", "dev" };
        static readonly string[] EntityTops = { "periph", "mech", "other" };
        static readonly string[] PropTops = { "prop" };
        static string[] Tops => tab == 1 ? PerkTops : tab == 2 ? EntityTops : tab == 3 ? PropTops : ItemTops;

        // Fallback tags for items that are not in ItemTable (mod items); table entries win. Index matches ItemTops.
        static readonly string[][] ItemCatTags =
        {
            new[] { "weapon", "gun", "firearm", "melee", "explosive", "ammo" },
            new[] { "tool", "piton", "rebar", "hammer", "flashlight", "lightsource", "key" },
            new[] { "food", "consumable", "consumeable", "drug", "pills", "injector" },
            new[] { "disk" },
            new[] { "trinket" },
            new[] { "artifact", "peripheral", "contraband" },
            new string[0],
            new string[0],
        };
        static readonly HashSet<string> NoiseTags = new HashSet<string>
            { "standard", "basic", "experimental", "unstable", "allowinrhochallenge", "trinket", "binding", "rho", "chimney", "upgrade" };

        static string ItemTop(Item it)
        {
            var tags = it.itemTags ?? new List<string>();
            if (tags.Contains("trinket")) return "trinkets"; // checked first: trinkets also carry the tool tag
            for (int i = 0; i < ItemCatTags.Length; i++)
                if (ItemCatTags[i].Any(t => tags.Contains(t) || it.itemTag == t)) return ItemTops[i];
            return "misc";
        }

        static IEnumerable<(string top, string sub)> PerkCats(Perk p)
        {
            var tags = p.tags ?? new List<string>();
            if (p.id == "Perk_Rho_Blessing_Judgement") yield return ("dev", "~"); // Judgement is also listed in Dev
            switch (p.perkType)
            {
                case Perk.PerkType.standard: case Perk.PerkType.orange: yield return ("std", "~"); break;
                case Perk.PerkType.red: yield return ("debuff", "~"); break;
                case Perk.PerkType.unstable:
                    yield return ("unstable", tags.FirstOrDefault(t => !NoiseTags.Contains(t)) ?? "~"); break;
                case Perk.PerkType.peripheral: yield return ("dev", "~"); break;
                case Perk.PerkType.delta:
                    yield return ("delta", "~");
                    if (tags.Contains("standard")) yield return ("std", "~");                       // regular delta perks also count as Standard
                    if (tags.Contains("unstable-mixed")) yield return ("unstable", "unstable-mixed"); // Peripheral Binding
                    break;
                case Perk.PerkType.rho: yield return ("rho", "~"); break;
                case Perk.PerkType.kappa: yield return ("chimney", "~"); break;
                case Perk.PerkType.trinket: yield return ("trinket", "~"); break;
                case Perk.PerkType.binding: yield return ("bind", "~"); break;
            }
        }

        static string Pretty(string tag)
        {
            if (tag == "~") return Loc.Get("other");
            if (tag.StartsWith("unstable-")) tag = tag.Substring(9);
            tag = Regex.Replace(tag.Replace('-', ' ').Replace('_', ' '), @"^tier(\d)", "Tier $1");
            return tag.Length == 0 ? tag : char.ToUpper(tag[0]) + tag.Substring(1);
        }

        static string SubLabel(string sk) => tab == 2 ? Loc.Get("ec_" + sk) : Pretty(sk);

        // A copy of a database object (the Teeth) placed at the crosshair and turned to face the player.
        // The copy stays inactive until it is placed, so its scripts start only after placement.
        static void SpawnAsset(GameObject src)
        {
            if (!CommandConsole.cheatsEnabled) { dialog.SetActive(true); return; }
            if (src == null) return;
            var holder = new GameObject("WKConsolePlus_CopyHolder");
            holder.SetActive(false);
            var obj = UnityEngine.Object.Instantiate(src, holder.transform, true);
            obj.transform.SetParent(null, true);
            UnityEngine.Object.DestroyImmediate(holder);
            var cam = Camera.main.transform;
            Vector3 pos = cam.position + cam.forward;
            if (Physics.Raycast(cam.position, cam.forward, out var h, float.PositiveInfinity)) pos = h.point;
            Vector3 front = Vector3.ProjectOnPlane(obj.transform.TransformDirection(Preview.LocalFront(src.name)), Vector3.up), toPlayer = Vector3.ProjectOnPlane(cam.position - pos, Vector3.up);
            float yaw = front.sqrMagnitude < 1e-4f || toPlayer.sqrMagnitude < 1e-4f ? 0f : Vector3.SignedAngle(front, toPlayer, Vector3.up);
            obj.transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * obj.transform.rotation;
            obj.transform.position = pos;
            obj.SetActive(true);
            manualSpawns.Add(obj);
        }

        // Entity tab: Peripherals (Lambda, Zeta), Mechanisms and Other. Anything not listed falls into Other.
        static readonly HashSet<string> LambdaEntities = new HashSet<string>
        {
            "Denizen_Barnacle", "Denizen_Barnacle_Harpoon", "Denizen_Barnacle_Small", "Denizen_Barnacle_Small_Icy", "Denizen_Barnacle_Tiny",
            "Denizen_Barnacle_Zombie_Scientist", "Denizen_Barnacle_Zombie_Security",
            "Denizen_Bloodbug", "Denizen_Bloodbug_Christmas", "Denizen_Bloodbug_Immortal", "Denizen_Bloodbug_Rudolph",
            "Denizen_Bloodbug_Spitter", "Denizen_Bloodbug_Worker", "Denizen_Bloodbug_Swarmer", "Denizen_Moth",
            "Denizen_Roach", "Denizen_Roach_Explosive", "Denizen_Roach_Tick", "Denizen_GiantRoach", "Denizen_Hopper", "Denizen_Hopper_Explosive", "Denizen_Breeder",
            "Denizen_Gasbag", "Denizen_Gasbag_Vernal", "Denizen_Ropebag", "Denizen_Grub_Aunt", "Denizen_Grub_Sister", "Denizen_Grub_Sister_Passive",
            "DEN_Mother", "DEN_Myzont", "Denizen_Ravelin", "Denizen_Shrale_Infected", "Denizen_Sprider_Hoarder", "Denizen_Sprider_Swarmer", "Denizen_WasteStrider",
        };
        static readonly HashSet<string> ZetaEntities = new HashSet<string>
            { "Denizen_Phage", "Denizen_Phage_Hard", "Denizen_Screecher", "Denizen_Adenocell", "Denizen_ZetaTrap" };
        static readonly HashSet<string> MechEntities = new HashSet<string>
        {
            "Denizen_Turret_Basic", "Denizen_Turret_Heavy", "Denizen_Turret_Rocket", "Denizen_GantryTurret",
            "Denizen_Drone", "Denizen_Drone_Buddy", "Denizen_Drone_Core", "Denizen_Drone_Gun", "Denizen_Drone_Heavy", "Denizen_Drone_Pulser",
            "Denizen_Android_Heavy", "Denizen_Android_Light", "Denizen_Barnacle_Mechanical",
        };

        static IEnumerable<(string top, string sub)> EntityCats(string name)
        {
            if (LambdaEntities.Contains(name)) yield return ("periph", "lambda");
            else if (ZetaEntities.Contains(name)) yield return ("periph", "zeta");
            else if (MechEntities.Contains(name)) yield return ("mech", "~");
            else yield return ("other", "~");
        }

        // Props: Prop_, SmallPlantPot_, Present_ and Skull prefabs, plus the artifact handhold (it is listed with the props).
        static bool IsPropName(string name) =>
            name.StartsWith("Prop_") || name.StartsWith("SmallPlantPot_") || name.StartsWith("Present_") || name == "Skull" || name == "Item_Artifact_Remote_Handhold";

        // Items keep their Items-tab names; the rest lose the Denizen, DEN, Prop or Item prefix.
        static string EntityLabel(string name)
        {
            if (ItemTable.Map.TryGetValue(name, out var known)) return known.Name;
            foreach (var p in new[] { "Denizen_", "DEN_", "Prop_", "Item_" })
                if (name.StartsWith(p)) { name = name.Substring(p.Length); break; }
            return name.Replace('_', ' ');
        }

        static string TopLabel(string key) => Loc.Get((tab == 1 ? "pc_" : tab == 2 ? "ec_" : "ic_") + key);
        static int TopOrder(string key) => Array.IndexOf(Tops, key);

        // Order of items inside the selected category: Dev flagged items last, then ItemTable.Order rules.
        // Unlisted items keep the creation order (bucket 0, rank = Index).
        static (int bucket, float rank) ItemOrder(Card c)
        {
            if (selTop == "dev" && c.Flagged) return (1, c.Index);
            foreach (var o in ItemTable.Order)
            {
                if (o.Cat != selTop || o.Prefab != c.PrefabName) continue;
                if (o.After == null) return (o.Bucket, c.Index);
                var anchor = itemCards.Find(x => x.PrefabName == o.After);
                return (o.Bucket, anchor != null ? anchor.Index + 0.5f : c.Index);
            }
            return (0, c.Index);
        }

        // ---------- data ----------

        static void Refill()
        {
            // Rebuilt on every open so items, perks and entities added by other mods show up.
            foreach (var c in itemCards) if (c) UnityEngine.Object.Destroy(c.gameObject);
            foreach (var c in perkCards) if (c) UnityEngine.Object.Destroy(c.gameObject);
            foreach (var c in entityCards) if (c) UnityEngine.Object.Destroy(c.gameObject);
            foreach (var c in propCards) if (c) UnityEngine.Object.Destroy(c.gameObject);
            itemCards.Clear(); perkCards.Clear(); entityCards.Clear(); propCards.Clear();
            Preview.Clear();

            var db = CL_AssetManager.GetFullCombinedAssetDatabase();
            var seen = new HashSet<string>(); // the game's item list holds one prefab twice
            foreach (var go in db.itemPrefabs)
            {
                var io = go != null ? go.GetComponent<Item_Object>() : null;
                if (io == null || io.itemData == null || !io.itemData.IsUnlocked()) continue;
                string prefab = go.name, label = Strip(string.IsNullOrEmpty(io.itemData.itemName) ? prefab : io.itemData.itemName);
                if (ItemTable.Hidden.Contains(prefab) || !seen.Add(prefab)) continue;
                var cats = new[] { ItemTop(io.itemData) };
                if (ItemTable.Map.TryGetValue(prefab, out var known)) { label = known.Name; cats = known.Cats; }
                var card = MakeCard(itemGrid, io.itemData.normalSprite, label, prefab + " " + label);
                foreach (var cat in cats) card.Cats.Add((cat, "~"));
                card.Index = itemCards.Count;
                card.PrefabName = prefab;
                if (ItemTable.Flagged.Contains(prefab)) { card.Flagged = true; card.Rest = Red; card.Border.color = Red; }
                card.OnClick = (btn, shift, ctrl) =>
                {
                    if (ctrl) { if (btn == PointerEventData.InputButton.Left) SpawnInFront(prefab, go); return; }
                    if (btn == PointerEventData.InputButton.Left && Run("spawnitem " + prefab + " " + (shift ? 5 : 1))) Sfx.PlayPickup(io.itemData.pickupSounds);
                };
                card.OnHover = () => info.text = "<color=#FFB826>" + label + "</color>  <alpha=#88>(" + prefab + ")";
                card.OnExit = () => info.text = "";
                itemCards.Add(card);
                if (Plugin.Preview3D.Value)
                {
                    var rt = Preview.Cached(prefab);
                    if (rt != null) card.SetPreview(rt); else Preview.Enqueue(go, card);
                }
            }

            foreach (var p in db.perkAssets)
            {
                if (p == null || string.IsNullOrEmpty(p.id)) continue;
                var perk = p;
                string title = Strip(perk.GetTitle(false));
                var card = MakeCard(perkGrid, perk.icon, title, perk.id + " " + title); // inventory icon, not the station card art
                card.PerkId = perk.id;
                card.Cats.AddRange(PerkCats(perk));
                card.Badge = AddBadge(card.transform);
                card.OnClick = (btn, shift, ctrl) => PerkClick(perk, btn, shift);
                card.OnHover = () => ShowTip(perk);
                card.OnExit = () => tip.SetActive(false);
                perkCards.Add(card);
            }

            // Entities: the game's spawn list first, then the rest of the database's entityPrefabs.
            // Props go to their own tab. Items already live in the Items tab, so they are not repeated here.
            var entityList = new List<GameObject>();
            foreach (var ge in CL_GameManager.gMan.gameEntityPrefabs ?? new List<GameEntity>()) if (ge != null) entityList.Add(ge.gameObject);
            entityList.AddRange(db.entityPrefabs);
            // Teeth is in no spawn list: the database's references reach it (RefPaths). A loaded level object is the fallback.
            var root = CL_AssetManager.GetBaseAssetDatabase();
            var teeth = RefPaths.Find("DEN_Teeth", root) as GameObject
                ?? UnityEngine.Object.FindObjectsByType<DEN_Teeth>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(d => d.gameObject).FirstOrDefault();
            if (teeth != null) entityList.Add(teeth);
            var seenEntities = new HashSet<string>();
            foreach (var go in entityList)
            {
                if (go == null || ItemTable.Hidden.Contains(go.name) || ItemTable.Map.ContainsKey(go.name) || IsExcluded(go.name) || !seenEntities.Add(go.name)) continue;
                string name = go.name, label = EntityLabel(name);
                bool prop = IsPropName(name);
                var card = MakeCard(prop ? propGrid : entityGrid, null, label, name + " " + label);
                card.PrefabName = name;
                if (prop) card.Cats.Add(("prop", "~")); else card.Cats.AddRange(EntityCats(name));
                card.OnClick = (btn, shift, ctrl) => { if (btn == PointerEventData.InputButton.Left) { if (name == "DEN_Teeth") SpawnAsset(go); else SpawnEntityCard(name, go); } };
                card.OnHover = () => info.text = "<color=#FFB826>" + label + "</color>  <alpha=#88>(" + name + ")";
                card.OnExit = () => info.text = "";
                (prop ? propCards : entityCards).Add(card);
                if (Plugin.Preview3D.Value)
                {
                    var rt = Preview.Cached(name);
                    if (rt != null) card.SetPreview(rt); else Preview.Enqueue(go, card);
                }
            }

            RefPaths.LogTeeth(teeth != null);

            RefreshBadges();
            ShowTab();            RefreshBadges();
            ShowTab();
        }

        static void PerkClick(Perk perk, PointerEventData.InputButton btn, bool shift)
        {
            if (btn == PointerEventData.InputButton.Left && Run("addperk " + perk.id + " " + (shift ? 5 : 1))) Sfx.PlayChime();
            else if (btn == PointerEventData.InputButton.Right && CommandConsole.cheatsEnabled) ENT_Player.GetPlayer()?.RemovePerk(perk.id, false);
            RefreshBadges();
        }

        static void RefreshBadges()
        {
            var player = ENT_Player.GetPlayer();
            foreach (var c in perkCards)
            {
                Perk have = player != null && player.perks != null ? player.perks.Find(x => x.id == c.PerkId) : null;
                c.Badge.text = have == null ? "" : "x" + Mathf.Max(1, have.GetStackAmount());
                c.Rest = have == null ? AmberDim : Amber; // owned perks get a bright border
                c.Border.color = c.Rest;
            }
        }

        static bool Run(string cmd)
        {
            if (!CommandConsole.cheatsEnabled) { dialog.SetActive(true); return false; }
            CommandConsole.instance.ExecuteCommand(cmd, false);
            return true;
        }

        // Ctrl+LMB on an item: items the game's entity list knows are spawned upright like the rest; others use SpawnDrop.
        static void SpawnInFront(string prefab, GameObject go)
        {
            if (!CommandConsole.cheatsEnabled) { dialog.SetActive(true); return; }
            var native = NativePrefab(prefab);
            if (native != null) SpawnUpright(native);
            else SpawnDrop(go);
        }

        // Same steps as Item.CreateDropObject and the drop placement in Item.cs, without an inventory item.
        static void SpawnDrop(GameObject go)
        {
            var io = go.GetComponent<Item_Object>();
            if (io == null || io.itemData == null) return;
            var cam = Camera.main.transform;
            Vector3 pos = cam.position + cam.forward;
            if (Physics.Raycast(cam.position, cam.forward, out var hit, float.PositiveInfinity)) pos = hit.point + hit.normal * 0.3f;
            var drop = io.itemData.GetClone().CreateDropObject();
            drop.transform.position = pos;
            drop.gameObject.SetActive(true);
            drop.transform.parent = WorldLoader.GetCurrentLevelParentRoot();
            var rb = drop.GetComponent<Rigidbody>();
            if (rb != null) rb.linearVelocity = Vector3.zero;
            var prop = drop.GetComponent<CL_Prop>();
            if (prop != null) prop.Drop();
        }

        // Entities and props: our own spawn, upright. LookRotation(normal) would lay floor objects on their side.
        static void SpawnEntityCard(string name, GameObject go)
        {
            if (!CommandConsole.cheatsEnabled) { dialog.SetActive(true); return; }
            SpawnOwnEntity(go);
        }

        // The game's own GameEntity prefab with this name (the one spawnentity would use), or null.
        static GameObject NativePrefab(string name)
        {
            var e = CL_GameManager.gMan.gameEntityPrefabs?.FirstOrDefault(x => x != null && string.Equals(x.name, name, StringComparison.OrdinalIgnoreCase));
            return e != null ? e.gameObject : null;
        }

        // Entities, props and the game's own items: our own spawn, upright. The prefab keeps its own rotation
        // (its authored upright pose); only the turn around up is added, so the object faces the player.
        static void SpawnUpright(GameObject prefab)
        {
            var cam = Camera.main.transform;
            Vector3 pos = cam.position + cam.forward;
            bool hit = Physics.Raycast(cam.position, cam.forward, out var h, float.PositiveInfinity);
            if (hit) pos = h.point;
            var obj = UnityEngine.Object.Instantiate(prefab);
            if (!obj.activeSelf) obj.SetActive(true); // a level object (Teeth) can be stored inactive
            if (Preview.IgnoresRoot(prefab.name)) obj.transform.rotation = Quaternion.identity; // same standing pose as the preview
            // Turn around up so the prefab's front (Preview.LocalFront) faces the player; the authored tilt is kept.
            Vector3 front = Vector3.ProjectOnPlane(obj.transform.TransformDirection(Preview.LocalFront(prefab.name)), Vector3.up), toPlayer = Vector3.ProjectOnPlane(cam.position - pos, Vector3.up);
            float yaw = front.sqrMagnitude < 1e-4f || toPlayer.sqrMagnitude < 1e-4f ? 0f : Vector3.SignedAngle(front, toPlayer, Vector3.up);
            obj.transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * obj.transform.rotation;
            obj.transform.position = pos;
            manualSpawns.Add(obj);
            var ge = obj.GetComponent<GameEntity>();
            if (hit && ge != null && ge.spawnWithBounds)
            {
                var col = obj.GetComponent<Collider>();
                if (col != null) obj.transform.position += h.normal * col.bounds.extents.magnitude;
            }
        }

        // Entities and props from the entity tab. Items go through SpawnDrop, which already works.
        static void SpawnOwnEntity(GameObject prefab)
        {
            if (prefab.GetComponent<Item_Object>() != null) { SpawnDrop(prefab); return; }
            SpawnUpright(prefab);
        }

        // Props: "Delete all loaded" never removes them.
        static bool IsProp(GameObject g) => IsPropName(g.name.Replace("(Clone)", "").Trim());

        // Items in the inventory are never touched (their references would break).
        static bool InInventory(GameObject g)
        {
            var io = g.GetComponent<Item_Object>();
            return io != null && io.itemData != null && io.itemData.inventory != null;
        }

        // Every loaded GameEntity except the player, props and items in the inventory, plus our own non-prop spawns.
        static void DeleteAllLoaded()
        {
            if (!CommandConsole.cheatsEnabled) { dialog.SetActive(true); return; }
            var targets = new HashSet<GameObject>();
            foreach (var e in UnityEngine.Object.FindObjectsByType<GameEntity>(FindObjectsSortMode.None))
                if (e.GetComponentInParent<ENT_Player>() == null && !InInventory(e.gameObject) && !IsProp(e.gameObject)) targets.Add(e.gameObject);
            foreach (var g in manualSpawns) if (g != null && !InInventory(g) && !IsProp(g)) targets.Add(g);
            DestroyTargets(targets);
        }

        // Only what we spawned by hand.
        static void DeleteManual()
        {
            if (!CommandConsole.cheatsEnabled) { dialog.SetActive(true); return; }
            DestroyTargets(manualSpawns.Where(g => g != null && !InInventory(g)).ToList());
        }

        static void DestroyTargets(IEnumerable<GameObject> targets)
        {
            int n = 0;
            foreach (var g in targets.ToList()) if (g != null) { UnityEngine.Object.Destroy(g); n++; }
            manualSpawns.Clear();
            info.text = Loc.Get("deleted") + n;
        }

        static string Clean(string s) => Regex.Replace(s ?? "", @"<(?!/?(color|b|i|u|s|alpha|size|mark)\b)[^>]*>", "");
        static string Strip(string s) => Regex.Replace(s ?? "", "<.*?>", "");

        static List<Card> Cur() => tab == 1 ? perkCards : tab == 2 ? entityCards : tab == 3 ? propCards : itemCards;

        static void ApplyFilter()
        {
            string q = search != null ? search.text.Trim().ToLowerInvariant() : "";
            foreach (var c in Cur())
                c.gameObject.SetActive(c.Cats.Any(x => (selTop == null || x.top == selTop) && (selSub == null || x.sub == selSub))
                    && (q.Length == 0 || c.Filter.ToLowerInvariant().Contains(q)));
            // Category order for items (see ItemOrder); the rest keeps the creation order.
            if (tab == 0)
                foreach (var c in itemCards.OrderBy(x => ItemOrder(x).bucket).ThenBy(x => ItemOrder(x).rank))
                    c.transform.SetAsLastSibling();
        }

        // Tab click: clears the category choice.
        static void SetTab(int t)
        {
            tab = t;
            selTop = selSub = null;
            ShowTab();
        }

        // Reopen or tab switch: keeps the chosen category if it still has items.
        static void ShowTab()
        {
            if (selTop != null && !Cur().Any(c => c.Cats.Any(x => x.top == selTop && (selSub == null || x.sub == selSub))))
                selTop = selSub = null;
            itemScroll.SetActive(tab == 0);
            perkScroll.SetActive(tab == 1);
            entityScroll.SetActive(tab == 2);
            propScroll.SetActive(tab == 3);
            delAllBtn.SetActive(tab == 2);
            delManualBtn.SetActive(tab == 2);
            infoRt.offsetMax = new Vector2(tab == 2 ? -720 : -8, 0);
            hintRt.offsetMax = new Vector2(tab == 2 ? -720 : -8, 22);
            hint.text = Loc.Get(tab == 1 ? "hint_perks" : tab == 2 ? "hint_entities" : tab == 3 ? "hint_props" : "hint_items");
            info.text = "";
            tip.SetActive(false);
            for (int i = 0; i < tabBorders.Length; i++) tabBorders[i].color = i == tab ? Red : AmberDim;
            BuildTree();
            ApplyFilter();
        }

        // ---------- category tree (left panel) ----------

        static void BuildTree()
        {
            foreach (var r in treeRows) UnityEngine.Object.Destroy(r);
            treeRows.Clear();
            var cards = Cur();
            AddRow(0, Loc.Get("all") + " (" + cards.Count + ")", selTop == null, () => { selTop = selSub = null; BuildTree(); ApplyFilter(); });
            if (tab == 3) return; // props: only "Все"
            var entries = cards.SelectMany(c => c.Cats.Select(x => (x.top, x.sub, c)));
            foreach (var g in entries.GroupBy(e => e.top).OrderBy(g => TopOrder(g.Key)))
            {
                string key = g.Key;
                var subs = g.Where(e => e.sub != "~").GroupBy(e => e.sub).OrderBy(x => tab == 2 ? TopOrder(x.Key) : 0).ThenBy(x => Pretty(x.Key)).ToList();
                bool open = subs.Count > 0 && expanded.Contains(key);
                string mark = subs.Count == 0 ? "  " : open ? "- " : "+ ";
                AddRow(0, mark + TopLabel(key) + " (" + g.Count() + ")", selTop == key && selSub == null, () =>
                {
                    selTop = key; selSub = null;
                    if (!expanded.Remove(key)) expanded.Add(key);
                    BuildTree(); ApplyFilter();
                });
                if (!open) continue;
                foreach (var s in subs)
                {
                    string sk = s.Key;
                    AddRow(1, SubLabel(sk) + " (" + s.Count() + ")", selTop == key && selSub == sk, () => { selTop = key; selSub = sk; BuildTree(); ApplyFilter(); });
                }
                int rest = g.Count(e => e.sub == "~");
                if (rest > 0) AddRow(1, Loc.Get("other") + " (" + rest + ")", selTop == key && selSub == "~", () => { selTop = key; selSub = "~"; BuildTree(); ApplyFilter(); });
            }
        }

        static void AddRow(int depth, string label, bool selected, Action click)
        {
            var box = Box(treeContent, "Row", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, selected ? Red : Panel, selected ? Hi : depth > 0 ? PanelDark : Panel);
            box.outer.gameObject.AddComponent<LayoutElement>().preferredHeight = 32;
            box.outer.gameObject.AddComponent<Button>().onClick.AddListener(() => click());
            var tr = Rect("T", box.inner, Vector2.zero, Vector2.one, new Vector2(8 + depth * 30, 0), new Vector2(-4, 0));
            Txt(tr, label, 20, TextAlignmentOptions.MidlineLeft, selected ? Red : Amber);
            treeRows.Add(box.outer.gameObject);
        }

        // ---------- tooltip for perks ----------

        static void ShowTip(Perk perk)
        {
            var have = ENT_Player.GetPlayer()?.perks?.Find(x => x.id == perk.id);
            string stack = have != null ? " <color=#aaaaaa>(" + Mathf.Max(1, have.GetStackAmount()) + ")</color>" : "";
            tipText.text = Clean(perk.GetTitle(true)) + stack + "\n<color=#E0B050>" + Clean(perk.GetDescription(true)) + "</color>";
            tip.SetActive(true);
            PlaceTip();
        }

        // Keeps the tooltip next to the cursor, inside the screen.
        static void PlaceTip()
        {
            var cr = (RectTransform)canvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(cr, Input.mousePosition, null, out var p);
            LayoutRebuilder.ForceRebuildLayoutImmediate(tipRt);
            var half = cr.rect.size / 2f; var sz = tipRt.rect.size;
            float x = p.x + 20, y = p.y - 20;
            if (x + sz.x > half.x) x = p.x - 20 - sz.x;
            if (y - sz.y < -half.y) y = -half.y + sz.y;
            tipRt.anchoredPosition = new Vector2(x, y);
        }

        // ---------- UI construction ----------

        // The menu uses the font of the computers' perk headings and of the notice popup: Ticketing SDF Smooth.
        const string PixelFont = "Ticketing SDF Smooth";
        const string FontPopup = "UI/Popups/Popup-Notice-Generic";
        static TMP_FontAsset cachedFont;

        static TMP_FontAsset Font()
        {
            if (cachedFont != null) return cachedFont;
            if (!fontsLogged)
            {
                fontsLogged = true;
                Plugin.Log.LogInfo("TMP fonts: " + string.Join(", ", Resources.FindObjectsOfTypeAll<TMP_FontAsset>().Select(f => f.name).Distinct()));
            }
            string want = string.IsNullOrEmpty(Plugin.FontName.Value) ? PixelFont : Plugin.FontName.Value;
            var loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            var f = loaded.FirstOrDefault(x => string.Equals(x.name, want, StringComparison.OrdinalIgnoreCase))
                ?? loaded.FirstOrDefault(x => x.name.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0)
                ?? FromPopup(want)
                ?? FromDatabase(want);
            if (f == null)
                f = CommandConsole.instance != null && CommandConsole.instance.historyText != null ? CommandConsole.instance.historyText.fontAsset : TMP_Settings.defaultFontAsset;
            cachedFont = f;
            return f;
        }

        // The notice popup is a game prefab in Resources; its texts carry the font, so it can be read without a level.
        static TMP_FontAsset FromPopup(string fontName)
        {
            try
            {
                var popup = Resources.Load<GameObject>(FontPopup);
                if (popup == null) return null;
                foreach (var t in popup.GetComponentsInChildren<TMP_Text>(true))
                    if (t.font != null && string.Equals(t.font.name, fontName, StringComparison.OrdinalIgnoreCase)) return t.font;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Font from the popup failed: " + e.Message); }
            return null;
        }

        // If the database is not ready, the console font is used.
        static TMP_FontAsset FromDatabase(string want)
        {
            try { return RefPaths.FontAsset(want, CL_AssetManager.GetBaseAssetDatabase()); }
            catch (System.Exception e) { Plugin.Log.LogWarning("Font from the database not ready: " + e.Message); return null; }
        }

        static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
            return rt;
        }

        static RectTransform Fill(string name, Transform parent) => Rect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        static Image Img(GameObject go, Color c) { var i = go.AddComponent<Image>(); i.color = c; return i; }

        class Boxed { public RectTransform outer, inner; public Image border, fill; }

        // 2px square border around a filled rect: the pixel-UI frame used everywhere.
        static Boxed Box(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color border, Color fill)
        {
            var b = new Boxed { outer = Rect(name, parent, aMin, aMax, oMin, oMax) };
            b.border = Img(b.outer.gameObject, border);
            b.inner = Rect("In", b.outer, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            b.fill = Img(b.inner.gameObject, fill);
            return b;
        }

        static TMP_Text Txt(Transform parent, string s, float size, TextAlignmentOptions align, Color? color = null)
        {
            var rt = Fill("Text", parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = Font(); t.text = s; t.fontSize = size; t.alignment = align;
            t.color = color ?? Amber; t.raycastTarget = false; t.richText = true;
            return t;
        }

        static Boxed Btn(Transform parent, string label, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color border, Color fill, Action click)
        {
            var b = Box(parent, "Button_" + label, aMin, aMax, oMin, oMax, border, fill);
            var btn = b.outer.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => click());
            Txt(b.inner, label, 22, TextAlignmentOptions.Center, Amber);
            return b;
        }

        static TMP_Text AddBadge(Transform card)
        {
            var rt = Rect("Badge", card, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-54, -28), new Vector2(-6, -6));
            return Txt(rt, "", 22, TextAlignmentOptions.TopRight, Amber);
        }

        static Card MakeCard(Transform grid, Sprite sprite, string label, string filter)
        {
            var box = Box(grid, "Card", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, AmberDim, Panel);
            var card = box.outer.gameObject.AddComponent<Card>();
            card.Border = box.border; card.Fill = box.fill; card.Filter = filter;
            card.IconRt = Rect("Icon", box.inner, Vector2.zero, Vector2.one, new Vector2(10, 40), new Vector2(-10, -10));
            if (sprite != null)
            {
                var im = card.IconRt.gameObject.AddComponent<Image>(); // default UI material: custom icon materials ignore scroll clipping
                im.sprite = sprite; im.preserveAspect = true; im.raycastTarget = false;
            }
            var tr = Rect("Label", box.inner, Vector2.zero, new Vector2(1, 0), new Vector2(3, 3), new Vector2(-3, 36));
            var t = Txt(tr, label, 17, TextAlignmentOptions.Center);
            t.enableAutoSizing = true; t.fontSizeMin = 9; t.fontSizeMax = 17;
            return card;
        }

        // Scroll area clipped by RectMask2D.
        static (GameObject scroll, Transform content) MakeScroll(Transform parent, Vector2 aMax, Vector2 oMin, Vector2 oMax, Vector2? cell)
        {
            var box = Box(parent, "Scroll", Vector2.zero, aMax, oMin, oMax, AmberDim, Panel);
            var sr = box.outer.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false; sr.scrollSensitivity = 35;
            var vp = Fill("Viewport", box.inner);
            vp.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", vp, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0.5f, 1);
            if (cell.HasValue)
            {
                var g = content.gameObject.AddComponent<GridLayoutGroup>();
                g.cellSize = cell.Value; g.spacing = new Vector2(8, 8); g.padding = new RectOffset(8, 8, 8, 8);
            }
            else
            {
                var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
                v.spacing = 3; v.padding = new RectOffset(4, 4, 4, 4);
                v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            }
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = vp; sr.content = content;
            return (box.outer.gameObject, content);
        }

        static void Build()
        {
            canvas = new GameObject("WKConsolePlus", typeof(RectTransform));
            UnityEngine.Object.DontDestroyOnLoad(canvas);
            var cv = canvas.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 5000;
            var sc = canvas.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            canvas.AddComponent<GraphicRaycaster>();

            var win = Box(canvas.transform, "Window", new Vector2(0.09f, 0.07f), new Vector2(0.92f, 0.93f), Vector2.zero, Vector2.zero, Amber, Bg);
            window = win.outer.gameObject;
            var w = win.inner;

            // header: X on the left, title on the right, amber rule under it (as in the perk station)
            Btn(w, "X", new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -54), new Vector2(54, -10), Panel, Panel, Close);
            Txt(Rect("Title", w, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-320, -58), new Vector2(-16, -8)), Loc.Get("title"), 32, TextAlignmentOptions.MidlineRight, Amber);
            search = MakeInput(w, new Vector2(0, 1), new Vector2(1, 1), new Vector2(66, -54), new Vector2(-330, -10));
            Img(Rect("Rule", w, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -62), new Vector2(0, -60)).gameObject, Amber);

            // vertical tabs hanging off the left edge
            tabBorders[0] = SideTab(w, Loc.Get("items"), 0, () => SetTab(0));
            tabBorders[1] = SideTab(w, Loc.Get("perks"), 1, () => SetTab(1));
            tabBorders[2] = SideTab(w, Loc.Get("entities"), 2, () => SetTab(2));
            tabBorders[3] = SideTab(w, Loc.Get("props"), 3, () => SetTab(3));

            var (_, c0) = MakeScroll(w, new Vector2(0, 1), new Vector2(12, 92), new Vector2(290, -72), null);
            treeContent = c0;
            var (s1, c1) = MakeScroll(w, Vector2.one, new Vector2(298, 92), new Vector2(-12, -72), new Vector2(132, 156)); itemScroll = s1; itemGrid = c1;
            var (s2, c2) = MakeScroll(w, Vector2.one, new Vector2(298, 92), new Vector2(-12, -72), new Vector2(132, 156)); perkScroll = s2; perkGrid = c2;
            var (s3, c3) = MakeScroll(w, Vector2.one, new Vector2(298, 92), new Vector2(-12, -72), new Vector2(132, 156)); entityScroll = s3; entityGrid = c3;
            var (s4, c4) = MakeScroll(w, Vector2.one, new Vector2(298, 92), new Vector2(-12, -72), new Vector2(132, 156)); propScroll = s4; propGrid = c4;

            var ib = Box(w, "InfoBar", Vector2.zero, new Vector2(1, 0), new Vector2(12, 8), new Vector2(-12, 84), AmberDim, Panel);
            info = Txt(Rect("Info", ib.inner, Vector2.zero, Vector2.one, new Vector2(8, 22), new Vector2(-8, 0)), "", 21, TextAlignmentOptions.TopLeft);
            hint = Txt(Rect("Hint", ib.inner, Vector2.zero, new Vector2(1, 0), new Vector2(8, 2), new Vector2(-8, 22)), "", 16, TextAlignmentOptions.BottomLeft, AmberDim);
            infoRt = (RectTransform)info.transform.parent; hintRt = (RectTransform)hint.transform.parent;
            delAllBtn = Btn(ib.inner, Loc.Get("del_all"), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-700, 14), new Vector2(-360, 58), Red, Panel, DeleteAllLoaded).outer.gameObject;
            delManualBtn = Btn(ib.inner, Loc.Get("del_manual"), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-350, 14), new Vector2(-10, 58), AmberDim, Panel, DeleteManual).outer.gameObject;

            BuildDialog();
            BuildTip();
            window.SetActive(false);
            built = true;
        }

        static Image SideTab(Transform w, string label, int index, Action click)
        {
            var b = Btn(w, label, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero, AmberDim, Panel, click);
            b.outer.pivot = new Vector2(0.5f, 0.5f);
            b.outer.sizeDelta = new Vector2(170, 46);
            b.outer.anchoredPosition = new Vector2(-21, -120 - index * 182);
            b.outer.localRotation = Quaternion.Euler(0, 0, 90); // text reads bottom-to-top like the station tabs
            return b.border;
        }

        static TMP_InputField MakeInput(Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var box = Box(parent, "Search", aMin, aMax, oMin, oMax, AmberDim, Panel);
            var vp = Rect("Viewport", box.inner, Vector2.zero, Vector2.one, new Vector2(10, 2), new Vector2(-10, -2));
            vp.gameObject.AddComponent<RectMask2D>();
            var ph = Txt(vp, "> " + Loc.Get("search"), 22, TextAlignmentOptions.MidlineLeft, AmberDim);
            var tx = Txt(vp, "", 22, TextAlignmentOptions.MidlineLeft, Amber);
            var f = box.outer.gameObject.AddComponent<TMP_InputField>();
            f.textViewport = vp; f.textComponent = tx; f.placeholder = ph; f.fontAsset = Font();
            f.onValueChanged.AddListener(_ => ApplyFilter());
            return f;
        }

        static void BuildTip()
        {
            tipRt = Rect("Tooltip", canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            tipRt.pivot = new Vector2(0, 1);
            tip = tipRt.gameObject;
            Img(tip, Panel).raycastTarget = false;
            var ol = tip.AddComponent<Outline>(); ol.effectColor = Amber; ol.effectDistance = new Vector2(2, -2);
            var lg = tip.AddComponent<VerticalLayoutGroup>();
            lg.padding = new RectOffset(14, 14, 10, 10); lg.childControlWidth = lg.childControlHeight = true; lg.childForceExpandWidth = lg.childForceExpandHeight = false;
            var fit = tip.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var tr = new GameObject("Text", typeof(RectTransform));
            tr.transform.SetParent(tip.transform, false);
            tipText = tr.AddComponent<TextMeshProUGUI>();
            tipText.font = Font(); tipText.fontSize = 22; tipText.richText = true; tipText.raycastTarget = false; tipText.color = Amber;
            tr.AddComponent<LayoutElement>().preferredWidth = 440;
            tip.SetActive(false);
        }

        static void BuildDialog()
        {
            var d = Fill("CheatDialog", window.transform);
            dialog = d.gameObject;
            Img(dialog, new Color(0, 0, 0, 0.8f)); // blocks clicks to the window underneath
            var box = Box(d, "Box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-300, -140), new Vector2(300, 140), Amber, Bg);
            Txt(Rect("T", box.inner, new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -56), new Vector2(-10, -8)), Loc.Get("cheat_title"), 30, TextAlignmentOptions.Center, Red);
            Txt(Rect("B", box.inner, Vector2.zero, Vector2.one, new Vector2(16, 70), new Vector2(-16, -60)), Loc.Get("cheat_text"), 20, TextAlignmentOptions.Center, Amber);
            Btn(box.inner, Loc.Get("yes"), Vector2.zero, Vector2.zero, new Vector2(30, 16), new Vector2(280, 62), Amber, Panel, () =>
            {
                CommandConsole.instance.ExecuteCommand("cheats true", false);
                dialog.SetActive(false);
            });
            Btn(box.inner, Loc.Get("no"), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-280, 16), new Vector2(-30, 62), Red, Panel, () => { dialog.SetActive(false); Close(); });
        }
    }
}
