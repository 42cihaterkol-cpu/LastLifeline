using UnityEngine;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Modüllerin arasındaki kenetlenme bağlantıları (eski körüğün yerinde). Parçalar hazır durur; her kare trenin o anki dizilişine göre yerleştirildiği
    /// için kopma, patlama, sıra değişimi ve geri sarma ayrıca izlenmez. Yalnızca görseldir. Katman: <c>Game.Runtime</c>.
    /// <para>Kurulum O(parça); her kare O(vagon), 0 GC.</para>
    /// </summary>
    public sealed class WagonBellows
    {
        public const string PieceName = "WagonBellows";

        // Boyu Z'de 1 birim olan tek mesh; malzemeleri model dosyasındaki eşlemeden gelir
        private const string ModelPath = "Wagons/Docking_Link";

        private readonly Transform[] _pieces;
        private readonly Material[] _materials;
        private readonly Mesh _mesh;
        private int _used;
        private int _shown;

        /// <param name="parent">Parçaların duracağı yer; ölçeği 1 ve sabit olmalıdır.</param>
        /// <param name="count">Aynı anda görünebilecek en çok geçiş.</param>
        public WagonBellows(Transform parent, int count)
        {
            GameObject model = Resources.Load<GameObject>(ModelPath);
            MeshFilter filter = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
            if (filter == null)
            {
                Debug.LogWarning("[WagonBellows] Bağlantı modeli bulunamadı: " + ModelPath, parent);
                _materials = System.Array.Empty<Material>();
            }
            else
            {
                _mesh = filter.sharedMesh;
                _materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
            }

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

        /// <summary>Hazır duran parçaları siler; sahne kapanırken bir kez çağrılır.</summary>
        public void Dispose()
        {
            foreach (Transform piece in _pieces)
            {
                if (piece != null)
                {
                    Object.Destroy(piece.gameObject);
                }
            }
        }

        private Transform CreatePiece(Transform parent)
        {
            var piece = new GameObject(PieceName);
            piece.transform.SetParent(parent, false);
            piece.AddComponent<MeshFilter>().sharedMesh = _mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterials = _materials;
            return piece.transform;
        }
    }
}
