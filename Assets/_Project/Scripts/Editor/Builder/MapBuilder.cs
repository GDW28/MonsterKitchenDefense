using System.Collections.Generic;
using MonsterKitchen.World;
using TMPro;
using UnityEngine;

namespace MonsterKitchen.EditorTools
{
    /// <summary>
    /// 방어 맵과 주방 맵을 한 씬 안에 서로 떨어진 위치에 만든다(배치는 MapLayout.json).
    /// 두 맵 사이는 포털로 순간이동한다.
    /// </summary>
    public static class MapBuilder
    {
        public class Result
        {
            public MapLayoutData Layout;
            public MapArea Defense;
            public MapArea Kitchen;
            public Vector3 LobbySpawnA;
            public Vector3 LobbySpawnB;
            public Transform StartPointA;
            public Transform StartPointB;
            public Transform Restaurant;
            public Defense.PathRoute Route;
            public readonly List<Defense.PlacementSlot> Slots = new();
            public readonly List<(string type, GameObject go)> Stations = new();
        }

        static Defense.PlacementSlot BuildSlot(Transform parent, int index, Vector2 position)
        {
            var go = BuilderUtil.Create($"Slot{index + 1}", parent, (Vector3)position);
            go.layer = Layers.SlotIndex;
            go.AddComponent<Unity.Netcode.NetworkObject>();
            var slot = go.AddComponent<Defense.PlacementSlot>();
            BuilderUtil.Set(slot, "index", index);
            var circle = go.AddComponent<CircleCollider2D>();
            circle.radius = 0.62f;
            circle.isTrigger = true;

            var pad = BuilderUtil.SpriteChild(go.transform, "Pad", BuilderUtil.Sprite("Map", "slot_pad"), Vector3.zero, Layers.SortGround, 10);
            var glow = BuilderUtil.SpriteChild(go.transform, "Glow", BuilderUtil.Sprite("Map", "slot_glow"), Vector3.zero, Layers.SortGround, 11);
            glow.enabled = false;
            var range = BuilderUtil.SpriteChild(go.transform, "Range", BuilderUtil.Sprite("FX", "fx_range"), Vector3.zero, Layers.SortGround, 12);
            range.enabled = false;

            // 레벨 표시 별 5개(칸 아래쪽)
            var pips = new Object[5];
            for (int i = 0; i < 5; i++)
            {
                var pip = BuilderUtil.SpriteChild(go.transform, $"Pip{i + 1}", BuilderUtil.Sprite("FX", "fx_pip"),
                    new Vector3((i - 2) * 0.23f, -0.5f, 0f), Layers.SortGround, 13);
                pip.transform.localScale = Vector3.one * 0.42f;
                pip.enabled = false;
                pips[i] = pip;
            }

            var visual = go.AddComponent<Defense.SlotVisual>();
            BuilderUtil.SetArray(visual, "levelPips", pips);
            BuilderUtil.Set(visual, "slot", slot);
            BuilderUtil.Set(visual, "pad", pad);
            BuilderUtil.Set(visual, "glow", glow);
            BuilderUtil.Set(visual, "rangeRing", range);
            return slot;
        }

        public static Result Build(Transform world)
        {
            var layout = MapLayoutData.Load();
            var result = new Result { Layout = layout };

            BuildDefense(world, layout.defense, result);
            BuildKitchen(world, layout.kitchen, result);

            var defensePortal = result.Defense.GetComponentInChildren<Portal>();
            var kitchenPortal = result.Kitchen.GetComponentInChildren<Portal>();
            BuilderUtil.Set(defensePortal, "destination", kitchenPortal);
            BuilderUtil.Set(kitchenPortal, "destination", defensePortal);
            return result;
        }

        // ------------------------------------------------------------ 방어 맵

        static void BuildDefense(Transform world, MapLayoutData.DefenseLayout d, Result result)
        {
            var area = CreateArea(world, "DefenseMap", MapId.Defense, d.center, d.size, d.cameraSize, d.cameraOffset);
            var root = area.transform;
            Background(root, "defense_bg");

            // 맵 밖으로 나가지 못하게 테두리를 막는다.
            Walls(root, new Vector2(-d.size.x / 2 + 0.25f, -d.size.y / 2 + 0.15f), new Vector2(d.size.x / 2 - 0.25f, d.size.y / 2 - 0.35f));

            var restaurant = BuilderUtil.SpriteChild(root, "Restaurant", BuilderUtil.Sprite("Map", "restaurant"),
                (Vector3)(d.restaurant + new Vector2(0f, -1.4f)));
            restaurant.gameObject.layer = Layers.WallIndex;
            var box = restaurant.gameObject.AddComponent<BoxCollider2D>();
            box.size = new Vector2(2.4f, 1.2f);
            box.offset = new Vector2(0f, 0.8f);
            var restaurantComponent = restaurant.gameObject.AddComponent<Defense.Restaurant>();
            BuilderUtil.Set(restaurantComponent, "building", restaurant);
            result.Restaurant = restaurant.transform;

            // 적이 걷는 길
            var pathGo = BuilderUtil.Create("Path", root);
            var route = pathGo.AddComponent<Defense.PathRoute>();
            BuilderUtil.SetArray(route, "points", d.path.ConvertAll(p => (Vector3)p).ToArray());
            result.Route = route;

            // 배치 칸 8개
            var slots = BuilderUtil.Create("Slots", root);
            for (int i = 0; i < d.slots.Count; i++)
                result.Slots.Add(BuildSlot(slots.transform, i, d.slots[i]));

            BuildPortal(root, "Portal", d.portal, d.portalExit, MapId.Defense);

            result.StartPointA = BuilderUtil.Create("StartPointA", root, (Vector3)d.startA).transform;
            result.LobbySpawnA = area.transform.position + (Vector3)d.lobbyA;
            result.LobbySpawnB = area.transform.position + (Vector3)d.lobbyB;
            result.Defense = area;
        }

        // ------------------------------------------------------------ 주방 맵

        static void BuildKitchen(Transform world, MapLayoutData.KitchenLayout k, Result result)
        {
            var area = CreateArea(world, "KitchenMap", MapId.Kitchen, k.center, k.size, k.cameraSize, k.cameraOffset);
            var root = area.transform;
            Background(root, "kitchen_bg");
            Walls(root, k.floorMin, k.floorMax);

            var stations = BuilderUtil.Create("Stations", root);
            int index = 0;
            foreach (var entry in k.stations)
            {
                var go = BuilderUtil.Create($"{index:00}_{entry.type}", stations.transform, (Vector3)entry.Position);
                go.layer = Layers.StationIndex;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = BuilderUtil.Sprite("Kitchen", "station_" + entry.type);
                sr.sortingLayerName = Layers.SortDefault;

                var collider = go.AddComponent<BoxCollider2D>();
                Vector2 interact;
                switch (entry.type)
                {
                    case "delivery":
                        collider.size = new Vector2(0.92f, 1.75f);
                        collider.offset = new Vector2(0f, 1.05f);
                        interact = new Vector2(0f, 1.0f);
                        break;
                    case "trash":
                        collider.size = new Vector2(0.72f, 0.5f);
                        collider.offset = new Vector2(0f, 0.25f);
                        interact = new Vector2(0f, 0.25f);
                        break;
                    default:
                        collider.size = new Vector2(0.98f, 0.62f);
                        collider.offset = new Vector2(0f, 0.33f);
                        interact = new Vector2(0f, 0.32f);
                        break;
                }
                BuildStationLogic(go, sr, entry.type, interact);
                result.Stations.Add((entry.type, go));
                index++;
            }

            BuildPortal(root, "Portal", k.portal, k.portalExit, MapId.Kitchen);
            result.StartPointB = BuilderUtil.Create("StartPointB", root, (Vector3)k.startB).transform;
            result.Kitchen = area;
        }

        static Kitchen.StationType StationTypeOf(string key) => key switch
        {
            "board" => Kitchen.StationType.Board,
            "grill" => Kitchen.StationType.Grill,
            "pot" => Kitchen.StationType.Pot,
            "plate" => Kitchen.StationType.Plate,
            "delivery" => Kitchen.StationType.Delivery,
            "trash" => Kitchen.StationType.Trash,
            "box_meat" => Kitchen.StationType.BoxMeat,
            "box_fish" => Kitchen.StationType.BoxFish,
            "box_veg" => Kitchen.StationType.BoxVeg,
            _ => Kitchen.StationType.Counter,
        };

        /// <summary>주방 시설의 네트워크 상태(올려 둔 물건, 진행도)와 표시용 자식들을 붙인다.</summary>
        static void BuildStationLogic(GameObject go, SpriteRenderer body, string key, Vector2 interact)
        {
            var type = StationTypeOf(key);
            go.AddComponent<Unity.Netcode.NetworkObject>();
            go.AddComponent<UnityEngine.Rendering.SortingGroup>();
            var station = go.AddComponent<Kitchen.KitchenStation>();
            BuilderUtil.SetEnum(station, "type", (int)type);
            BuilderUtil.Set(station, "interactOffset", interact);

            var visual = go.AddComponent<Kitchen.StationVisual>();
            BuilderUtil.Set(visual, "station", station);
            BuilderUtil.Set(visual, "body", body);

            bool holdsItems = type is not (Kitchen.StationType.Delivery or Kitchen.StationType.Trash
                or Kitchen.StationType.BoxMeat or Kitchen.StationType.BoxFish or Kitchen.StationType.BoxVeg);
            if (!holdsItems)
                return;

            var item = BuilderUtil.SpriteChild(go.transform, "Item", null, new Vector3(0f, 0.66f, 0f), Layers.SortDefault, 2);
            BuilderUtil.Set(visual, "itemOnTop", item);
            if (type == Kitchen.StationType.Plate)
            {
                var second = BuilderUtil.SpriteChild(go.transform, "Item2", null, new Vector3(0.14f, 0.7f, 0f), Layers.SortDefault, 3);
                BuilderUtil.Set(visual, "secondItem", second);
            }

            if (type is Kitchen.StationType.Board or Kitchen.StationType.Grill or Kitchen.StationType.Pot)
            {
                var bar = BuilderUtil.Create("Progress", go.transform, new Vector3(0f, 1.28f, 0f));
                var bg = BuilderUtil.SpriteChild(bar.transform, "Bg", UIFactory.RoundedSmall, Vector3.zero, Layers.SortDefault, 30);
                bg.drawMode = SpriteDrawMode.Sliced;
                bg.size = new Vector2(0.86f, 0.17f);
                bg.color = new Color(0.15f, 0.1f, 0.12f, 0.85f);
                var fill = BuilderUtil.SpriteChild(bar.transform, "Fill", UIFactory.RoundedSmall, Vector3.zero, Layers.SortDefault, 31);
                fill.drawMode = SpriteDrawMode.Sliced;
                fill.size = new Vector2(0.78f, 0.1f);
                fill.color = Palette.Good;
                bar.SetActive(false);
                BuilderUtil.Set(visual, "progressRoot", bar.transform);
                BuilderUtil.Set(visual, "progressFill", fill);
            }
            if (type is Kitchen.StationType.Grill or Kitchen.StationType.Pot)
            {
                var warning = BuilderUtil.SpriteChild(go.transform, "Warning", BuilderUtil.Sprite("FX", "fx_warning"), new Vector3(0.5f, 1.5f, 0f), Layers.SortDefault, 32);
                warning.transform.localScale = Vector3.one * 0.42f;
                warning.enabled = false;
                BuilderUtil.Set(visual, "warning", warning);
            }
        }

        // ------------------------------------------------------------ 공용

        static MapArea CreateArea(Transform world, string name, MapId id, Vector2 center, Vector2 size, float cameraSize, Vector2 cameraOffset)
        {
            var root = BuilderUtil.Create(name, world, (Vector3)center);
            var area = root.AddComponent<MapArea>();
            BuilderUtil.SetEnum(area, "mapId", (int)id);
            BuilderUtil.Set(area, "size", size);
            BuilderUtil.Set(area, "cameraSize", cameraSize);
            BuilderUtil.Set(area, "cameraOffset", cameraOffset);
            return area;
        }

        static void Background(Transform root, string sprite)
        {
            BuilderUtil.SpriteChild(root, "Background", BuilderUtil.Sprite("Map", sprite), Vector3.zero, Layers.SortBackground);
        }

        static void Walls(Transform root, Vector2 min, Vector2 max)
        {
            var walls = BuilderUtil.Create("Walls", root);
            walls.layer = Layers.WallIndex;
            var edge = walls.AddComponent<EdgeCollider2D>();
            edge.points = new[]
            {
                new Vector2(min.x, min.y), new Vector2(max.x, min.y), new Vector2(max.x, max.y),
                new Vector2(min.x, max.y), new Vector2(min.x, min.y),
            };
        }

        static Portal BuildPortal(Transform parent, string name, Vector2 position, Vector2 exit, MapId map)
        {
            var root = BuilderUtil.Create(name, parent, (Vector3)position);
            BuilderUtil.SpriteChild(root.transform, "Base", BuilderUtil.Sprite("Map", "portal_base"), new Vector3(0f, -0.1f, 0f), Layers.SortGround, 5);
            var ring = BuilderUtil.SpriteChild(root.transform, "Ring", BuilderUtil.Sprite("Map", "portal_ring"), new Vector3(0f, 0.72f, 0f));
            ring.transform.localScale = new Vector3(0.9f, 0.9f, 1f);
            var exitPoint = BuilderUtil.Create("Exit", root.transform, (Vector3)(exit - position));

            var prompt = BuilderUtil.Create("Prompt", root.transform, new Vector3(0f, 2.0f, 0f));
            var bubble = prompt.AddComponent<SpriteRenderer>();
            bubble.sprite = UIFactory.Pill;
            bubble.drawMode = SpriteDrawMode.Sliced;
            bubble.size = new Vector2(2.7f, 0.62f);
            bubble.color = Palette.Ink.WithAlpha(0.88f);
            bubble.sortingLayerName = Layers.SortWorldUI;

            var labelGo = BuilderUtil.Create("Label", prompt.transform, new Vector3(0f, 0.02f, 0f));
            var label = labelGo.AddComponent<TextMeshPro>();
            label.font = UIFactory.BoldFont;
            label.fontSize = 3.4f;
            label.color = Palette.Cream;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(2.6f, 0.6f);
            label.text = "F  이동";
            labelGo.GetComponent<MeshRenderer>().sortingLayerName = Layers.SortWorldUI;
            label.sortingOrder = 1;

            var portal = root.AddComponent<Portal>();
            BuilderUtil.SetEnum(portal, "map", (int)map);
            BuilderUtil.Set(portal, "exitPoint", exitPoint.transform);
            BuilderUtil.Set(portal, "ring", ring.transform);
            BuilderUtil.Set(portal, "prompt", prompt);
            BuilderUtil.Set(portal, "promptLabel", label);
            return portal;
        }
    }
}
