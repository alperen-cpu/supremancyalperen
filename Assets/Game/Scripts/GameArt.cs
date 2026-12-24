using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>Order matches Tools/Art/pack.py. Buildings, the first units and resources follow their rule enums.</summary>
    public enum Icon
    {
        Industry, Barracks, Factory, Airbase, Fort,
        Infantry, Tank, Plane,
        Money, Steel, Oil, Manpower,
        War, Peace, Alliance, Capture, Crown, Hammer,
        /// <summary>Raid is a plane seen from above, nose to the right.</summary>
        Ship, Raid,
        Artillery, AirDefence, Warship,
        Shipyard, Truck
    }

    /// <summary>All pictures of the game, cut from two atlases.</summary>
    [CreateAssetMenu(menuName = "Game/Art")]
    public class GameArt : ScriptableObject
    {
        [SerializeField, Tooltip("128x96 hücreler, ülke sırasıyla")] Texture2D flags;
        [SerializeField, Tooltip("256x256 hücreler, Icon sırasıyla")] Texture2D icons;
        [SerializeField] Material spriteMaterial;

        // Unity would otherwise bring these back as empty arrays after a recompile.
        [System.NonSerialized] Sprite[] flagSprites;
        [System.NonSerialized] Sprite[] iconSprites;

        public Sprite Flag(int country) => Cut(ref flagSprites, flags, country, 128, 96);
        public Sprite Of(Icon icon) => Cut(ref iconSprites, icons, (int)icon, 256, 256);
        public Sprite Of(Building b) => Of(b == Building.Shipyard ? Icon.Shipyard : Icon.Industry + (int)b);
        public Sprite Of(Unit u) => Of(u <= Unit.Plane ? Icon.Infantry + (int)u : Icon.Artillery + (u - Unit.Artillery));
        public Sprite Of(Rules.Resource r) => Of(Icon.Money + (int)r);

        public Material SpriteMaterial(Texture2D texture) => new(spriteMaterial) { mainTexture = texture };

        /// <summary>Adds a sprite one unit wide to the map.</summary>
        public SpriteRenderer Place(Sprite sprite, Transform parent, Vector2 at, float size, int order)
        {
            var go = new GameObject("Simge");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = Vector3.one * size;
            var rend = go.AddComponent<SpriteRenderer>();
            rend.sprite = sprite;
            rend.sharedMaterial = spriteMaterial;
            rend.sortingOrder = order;
            return rend;
        }

        static Sprite Cut(ref Sprite[] cache, Texture2D atlas, int index, int width, int height)
        {
            int columns = atlas.width / width;
            cache ??= new Sprite[columns * (atlas.height / height)];
            if (cache[index]) return cache[index];
            var cell = new Rect(index % columns * width, atlas.height - (index / columns + 1) * height, width, height);
            return cache[index] = Sprite.Create(atlas, cell, new Vector2(.5f, .5f), width, 0, SpriteMeshType.FullRect);
        }

        void OnDisable() => flagSprites = iconSprites = null;
    }
}
