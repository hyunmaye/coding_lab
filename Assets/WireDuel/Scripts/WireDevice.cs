using System;
using System.Collections.Generic;
using UnityEngine;

namespace WireDuel
{
    /// <summary>One visual mesh, one non-convex collider. Gray triangles occlude wires.</summary>
    public sealed class WireDevice : MonoBehaviour
    {
        public static readonly string[] Names =
        {
            "Wire_01_Red", "Wire_02_Yellow", "Wire_03_Blue", "Wire_04_Green",
            "Wire_05_Violet", "Wire_06_Orange", "Original_Untextured_Surface"
        };
        public MeshRenderer surface;
        public MeshCollider target;
        public Vector3[] anchors = new Vector3[6];
        readonly int[] slots = new int[6];
        readonly int[] states = new int[6];
        readonly Color[] tint = new Color[6];
        readonly Vector3[] cuts = new Vector3[6];
        MaterialPropertyBlock block;
        int[] triangles;
        static readonly int Base = Shader.PropertyToID("_BaseColor");
        static readonly int Glow = Shader.PropertyToID("_EmissionColor");

        void Awake() => Initialize();

        public void Initialize()
        {
            var mesh = target.sharedMesh;
            var materials = surface.sharedMaterials;
            if (mesh != surface.GetComponent<MeshFilter>().sharedMesh || target.convex ||
                mesh.subMeshCount != materials.Length)
                throw new InvalidOperationException("FBX 메시와 재질, 콜라이더 연결을 확인하세요.");
            var seen = new HashSet<int>();
            int size = 0;
            for (int s=0; s<materials.Length; ++s) size += (int)mesh.GetIndexCount(s)/3;
            triangles = new int[size];
            int cursor = 0;
            for (int s=0; s<materials.Length; ++s)
            {
                var mat = materials[s];
                int id = mat ? Array.IndexOf(Names, mat.name) : -1;
                if (id < 0 || !seen.Add(id))
                    throw new InvalidOperationException("알 수 없거나 중복된 FBX 재질: " + (mat ? mat.name : "(null)"));
                int count = (int)mesh.GetIndexCount(s)/3;
                if (count==0) throw new InvalidOperationException("빈 서브메시: "+mat.name);
                if (id < 6)
                {
                    slots[id] = s;
                    tint[id] = mat.GetColor(Base);
                    states[id] = -1;
                }
                Array.Fill(triangles, id < 6 ? id : -1, cursor, count);
                cursor += count;
            }
            for (int id=0; id<Names.Length; id++)
                if (!seen.Contains(id)) throw new InvalidOperationException("FBX 재질 누락: "+Names[id]);
            block = new MaterialPropertyBlock();
        }

        public int Hit(Ray ray, out Vector3 point)
        {
            point = default;
            if (!target.Raycast(ray, out var hit, 40f)) return -1;
            point = hit.point;
            int i = hit.triangleIndex;
            return i>=0 && i<triangles.Length ? triangles[i] : -1;
        }

        public void Mark(int id, Vector3 point) => cuts[id] = point;
        public Vector3 CutPoint(int id, bool player) => player ? cuts[id] : anchors[id];

        public void Display(Duel game, int hover)
        {
            for (int i=0; i<6; i++)
            {
                bool cut = game!=null && (game.PlayerPicks.Contains(i) || game.EnemyPicks.Contains(i));
                int state = cut ? 2 : hover==i ? 1 : 0;
                if (!cut) cuts[i] = anchors[i];
                if (state==states[i]) continue;
                states[i] = state;
                if (state==0) { surface.SetPropertyBlock(null,slots[i]); continue; }
                var color = tint[i];
                block.Clear();
                block.SetColor(Base, cut ? Color.Lerp(color,Color.black,.73f) : Color.Lerp(color,Color.white,.52f));
                block.SetColor(Glow, cut ? Color.black : color.linear*2.5f + Color.white*.42f);
                surface.SetPropertyBlock(block,slots[i]);
            }
        }
    }
}
