using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>The round picture of a general beside the plate of an army, with stars below it.</summary>
    public class MapFace
    {
        const float Star = .65f;
        static readonly int Ring = Shader.PropertyToID("_Ring"), Top = Shader.PropertyToID("_Top"), Bottom = Shader.PropertyToID("_Bottom"),
            From = Shader.PropertyToID("_From"), To = Shader.PropertyToID("_To"), Blend = Shader.PropertyToID("_Blend");
        static Mesh square;
        static readonly Mesh[] stars = new Mesh[Balance.MostRank + 1], edges = new Mesh[Balance.MostRank + 1];

        readonly GameObject root;
        readonly Material material;
        readonly MeshFilter star, edge;
        General general;
        int rank = -1;

        /// <param name="radius">Of the picture, in the units of the parent.</param>
        public MapFace(GameArt art, MapDraw draw, Material gold, Material dark, Transform parent, Vector2 at, float radius, int order)
        {
            root = new GameObject("General");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = at;
            if (!square) square = new Mesh { name = "General", vertices = new[] { new Vector3(-1.2f, -1.2f), new Vector3(-1.2f, 1.2f), new Vector3(1.2f, 1.2f), new Vector3(1.2f, -1.2f) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            draw.Add("Yüz", square, material = art.FaceMaterial(), order, root.transform).transform.localScale = Vector3.one * radius;
            edge = draw.Add("Yıldız kenarı", null, dark, order + 1, root.transform);
            star = draw.Add("Yıldız", null, gold, order + 2, root.transform);
            star.transform.localPosition = edge.transform.localPosition = new Vector3(0, -radius - .2f);
        }

        public void Show(General g, Look look, Color ring)
        {
            if (!root.activeSelf) root.SetActive(true);
            if (general != g)
            {
                general = g;
                material.SetColor(Top, GeneralText.Top(g.Kind));
                material.SetColor(Bottom, GeneralText.Bottom(g.Kind));
            }
            material.SetColor(Ring, ring);
            material.SetVector(From, Cell(g.Kind, look.From));
            material.SetVector(To, Cell(g.Kind, look.To));
            material.SetFloat(Blend, look.Blend);
            if (rank == g.Rank) return;
            rank = g.Rank;
            star.sharedMesh = stars[rank] ? stars[rank] : stars[rank] = Row(rank, 0);
            edge.sharedMesh = edges[rank] ? edges[rank] : edges[rank] = Row(rank, .16f);
        }

        public void Hide()
        {
            if (root.activeSelf) root.SetActive(false);
        }

        /// <summary>Its army is gone, and the picture with it.</summary>
        public void Dispose() => Object.Destroy(material);

        static Vector4 Cell(GeneralKind kind, Mood mood)
        {
            var r = GameArt.FaceCell(kind, mood, false);
            return new Vector4(r.x, r.y, r.width, r.height);
        }

        /// <summary>One star more than the rank, side by side, each this much larger.</summary>
        static Mesh Row(int rank, float more)
        {
            var one = MapMeshes.Marker("Yıldız", 5, Star + more * 1.7f, (Star * .44f + more) / (Star + more * 1.7f));
            var parts = new CombineInstance[rank + 1];
            for (int i = 0; i <= rank; i++) parts[i] = new CombineInstance { mesh = one, transform = Matrix4x4.Translate(new Vector3((i - rank / 2f) * Star * 2.1f, 0)) };
            var mesh = new Mesh { name = "Yıldızlar" };
            mesh.CombineMeshes(parts);
            return mesh;
        }
    }
}
