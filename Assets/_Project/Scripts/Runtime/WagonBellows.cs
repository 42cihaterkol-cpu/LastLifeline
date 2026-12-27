using UnityEngine;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Vagonların arasındaki körüklü geçişler. Parçalar hazır durur; her kare trenin o anki dizilişine göre yerleştirildiği
    /// için kopma, patlama, sıra değişimi ve geri sarma ayrıca izlenmez. Yalnızca görseldir. Katman: <c>Game.Runtime</c>.
    /// <para>Kurulum O(parça); her kare O(vagon), 0 GC.</para>
    /// </summary>
    public sealed class WagonBellows
    {
        public const string PieceName = "WagonBellows";

        private const int Ribs = 11;
        private const int Corners = 8;

        // Uçtaki çerçeve, büyük kıvrım, küçük kıvrım
        private static readonly string[] MaterialPaths =
        {
            "Stations/Fuel/Fuel_SC_HullLight", "Stations/Fuel/Fuel_SC_HullMid", "Stations/Fuel/Fuel_SC_Dark",
        };

        private static readonly Vector2[] Sizes = { new Vector2(0.72f, 0.52f), new Vector2(0.64f, 0.45f), new Vector2(0.52f, 0.34f) };

        private readonly Transform[] _pieces;
        private readonly Material[] _materials = new Material[MaterialPaths.Length];
        private readonly Mesh _mesh;
        private int _used;
        private int _shown;

        /// <param name="parent">Parçaların duracağı yer; ölçeği 1 ve sabit olmalıdır.</param>
        /// <param name="count">Aynı anda görünebilecek en çok geçiş.</param>
        public WagonBellows(Transform parent, int count)
        {
            for (int i = 0; i < _materials.Length; i++)
            {
                _materials[i] = Resources.Load<Material>(MaterialPaths[i]);
                if (_materials[i] == null)
                {
                    Debug.LogWarning("[WagonBellows] Malzeme bulunamadı: " + MaterialPaths[i], parent);
                }
            }

            _mesh = BuildMesh();
            _pieces = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                _pieces[i] = CreatePiece(parent);
                _pieces[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Bu karede görünen geçiş sayısı.</summary>
        public int ShownCount => _shown;

        /// <summary>Trenden bağımsız tek geçiş ekler (yardım gemilerinin iki vagonu arası). Yalnızca kurulumda çağrılır.</summary>
        /// <param name="parent">Geminin kökü.</param>
        /// <param name="spacing">Lokomotif ile vagonun merkez aralığı (m).</param>
        public void AddFixed(Transform parent, float spacing)
        {
            float length = spacing - (2f * WagonGap.BodyHalfLength);
            if (length > 0f)
            {
                Transform piece = CreatePiece(parent);
                piece.localPosition = new Vector3(0f, 0f, -spacing * 0.5f);
                piece.localScale = new Vector3(1f, 1f, length);
            }
        }

        /// <summary>Yeni kareye başlar; ardından her vagon dizisi için <see cref="Place"/>, sonunda <see cref="End"/> çağrılır.</summary>
        public void Begin() => _used = 0;

        /// <summary>Dizideki her komşu çiftin arasına bir geçiş koyar. O(k), 0 GC.</summary>
        /// <param name="first">Dizinin ilk vagonu; <c>null</c> olabilir.</param>
        /// <param name="planeY">Uçuş düzleminin yüksekliği.</param>
        public void Place(DLNode<ShipModuleState> first, float planeY)
        {
            for (DLNode<ShipModuleState> n = first; n != null && n.Next != null; n = n.Next)
            {
                var gap = new WagonGap(in n.Value, in n.Next.Value);
                if (!gap.IsBridged || _used == _pieces.Length)
                {
                    continue;
                }

                Transform piece = _pieces[_used++];
                piece.SetPositionAndRotation(
                    new Vector3(gap.Center.X, planeY, gap.Center.Z), Quaternion.Euler(0f, gap.HeadingRadians * Mathf.Rad2Deg, 0f));
                piece.localScale = new Vector3(1f, 1f, gap.Length);
            }
        }

        /// <summary>Bu karede kullanılmayan geçişleri gizler. O(değişen), 0 GC.</summary>
        public void End()
        {
            for (; _shown < _used; _shown++)
            {
                _pieces[_shown].gameObject.SetActive(true);
            }

            while (_shown > _used)
            {
                _pieces[--_shown].gameObject.SetActive(false);
            }
        }

        /// <summary>Üretilen mesh'i siler; sahne kapanırken bir kez çağrılır.</summary>
        public void Dispose() => Object.Destroy(_mesh);

        private Transform CreatePiece(Transform parent)
        {
            var piece = new GameObject(PieceName);
            piece.transform.SetParent(parent, false);
            piece.AddComponent<MeshFilter>().sharedMesh = _mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterials = _materials;
            return piece.transform;
        }

        /// <summary>
        /// Köşeleri kırık dikdörtgen kesitli, art arda büyük ve küçük halkalar; boyu Z'de 1 birimdir. Her malzeme ayrı alt
        /// mesh'tir. Yalnızca kurulumda çağrılır.
        /// </summary>
        private static Mesh BuildMesh()
        {
            const int RibVertices = Corners * 6; // yan yüzler (4) ve iki kapak (1 + 1), düz gölge için ayrı köşeler
            const int RibIndices = (Corners * 6) + ((Corners - 2) * 6);
            var vertices = new Vector3[Ribs * RibVertices];
            var triangles = new int[MaterialPaths.Length][];
            var filled = new int[MaterialPaths.Length];
            for (int kind = 0; kind < triangles.Length; kind++)
            {
                int count = 0;
                for (int rib = 0; rib < Ribs; rib++)
                {
                    count += KindOf(rib) == kind ? 1 : 0;
                }

                triangles[kind] = new int[count * RibIndices];
            }

            var outline = new Vector2[Corners];
            int v = 0;
            for (int rib = 0; rib < Ribs; rib++)
            {
                int kind = KindOf(rib);
                int[] list = triangles[kind];
                int t = filled[kind];
                FillOutline(outline, Sizes[kind]);
                float back = ((float)rib / Ribs) - 0.5f;
                float front = ((rib + 1f) / Ribs) - 0.5f;
                for (int i = 0; i < Corners; i++)
                {
                    Vector2 a = outline[i];
                    Vector2 b = outline[(i + 1) % Corners];
                    vertices[v] = new Vector3(a.x, a.y, back);
                    vertices[v + 1] = new Vector3(b.x, b.y, back);
                    vertices[v + 2] = new Vector3(b.x, b.y, front);
                    vertices[v + 3] = new Vector3(a.x, a.y, front);
                    list[t++] = v;
                    list[t++] = v + 1;
                    list[t++] = v + 2;
                    list[t++] = v;
                    list[t++] = v + 2;
                    list[t++] = v + 3;
                    v += 4;
                }

                for (int cap = 0; cap < 2; cap++)
                {
                    int first = v;
                    for (int i = 0; i < Corners; i++)
                    {
                        vertices[v++] = new Vector3(outline[i].x, outline[i].y, cap == 0 ? back : front);
                    }

                    for (int i = 1; i < Corners - 1; i++)
                    {
                        list[t++] = first;
                        list[t++] = cap == 0 ? first + i + 1 : first + i;
                        list[t++] = cap == 0 ? first + i : first + i + 1;
                    }
                }

                filled[kind] = t;
            }

            var mesh = new Mesh { name = "WagonBellows" };
            mesh.vertices = vertices;
            mesh.subMeshCount = triangles.Length;
            for (int kind = 0; kind < triangles.Length; kind++)
            {
                mesh.SetTriangles(triangles[kind], kind);
            }

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int KindOf(int rib) => rib == 0 || rib == Ribs - 1 ? 0 : rib % 2 == 1 ? 1 : 2;

        /// <summary>Köşeleri kırık dikdörtgen; önden bakınca (kamera +Z'ye bakarken) saat yönünün tersine döner.</summary>
        private static void FillOutline(Vector2[] outline, Vector2 size)
        {
            const float Cut = 0.09f;
            float x = size.x * 0.5f;
            float y = size.y * 0.5f;
            outline[0] = new Vector2(x, -y + Cut);
            outline[1] = new Vector2(x, y - Cut);
            outline[2] = new Vector2(x - Cut, y);
            outline[3] = new Vector2(-x + Cut, y);
            outline[4] = new Vector2(-x, y - Cut);
            outline[5] = new Vector2(-x, -y + Cut);
            outline[6] = new Vector2(-x + Cut, -y);
            outline[7] = new Vector2(x - Cut, -y);
        }
    }
}
