using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Fırtınanın uçuştaki görüntüsü: yıldızların arkasında akan kızıl dalgalar ve yalnızca ekranın kenarlarında kızıllık. İkisi
    /// de kameraya bağlı birer dörtgendir; gemiler dalgaların önündedir, ekranın ortası temiz kalır.
    /// Katman: <c>Game.Runtime</c>. Kurulum bir kez; her kare O(1), 0 GC.
    /// </summary>
    public sealed class StormView
    {
        private const string MaterialPath = "Effects/LL_Storm_Flight";

        // Bulutsudan (400 m) yakın, trenden ve istasyonlardan uzak
        private const float WaveDistance = 390f;
        private const float EdgeDistance = 1f;
        private const float MaxAspect = 2.6f;
        private const float Overlap = 1.05f;
        private const float WaveKind = 1f;
        private const float EdgeKind = 2f;
        private const int WaveOrder = -3;
        private const int EdgeOrder = 100;
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private static readonly int KindId = Shader.PropertyToID("_Kind");
        private static readonly int DepthTestId = Shader.PropertyToID("_ZTest");

        private readonly GameObject[] _layers = new GameObject[2];
        private readonly Material[] _materials = new Material[2];
        private readonly Mesh[] _meshes = new Mesh[2];
        private float _shown;

        /// <param name="camera">Uçuş kamerası; yoksa görüntü çizilmez.</param>
        public StormView(Camera camera)
        {
            var source = Resources.Load<Material>(MaterialPath);
            if (source == null || camera == null)
            {
                Debug.LogWarning("[StormView] Kamera veya malzeme bulunamadı: " + MaterialPath, camera);
                return;
            }

            Build(0, camera, source, "StormWaves", WaveDistance, WaveKind, WaveOrder);
            Build(1, camera, source, "StormEdges", Mathf.Max(EdgeDistance, camera.nearClipPlane * 1.5f), EdgeKind, EdgeOrder);
            _materials[1].SetFloat(DepthTestId, (float)UnityEngine.Rendering.CompareFunction.Always);
        }

        /// <summary>Görüntünün gücünü ayarlar; 0'da hiçbir şey çizilmez. O(1), 0 GC.</summary>
        public void Show(float strength)
        {
            if (_layers[0] == null || strength == _shown)
            {
                return;
            }

            for (int i = 0; i < _layers.Length; i++)
            {
                if (strength > 0f != _layers[i].activeSelf)
                {
                    _layers[i].SetActive(strength > 0f);
                }

                _materials[i].SetFloat(StrengthId, strength);
            }

            _shown = strength;
        }

        /// <summary>Üretilen malzemeleri ve mesh'leri siler; sahne kapanırken bir kez çağrılır.</summary>
        public void Dispose()
        {
            for (int i = 0; i < _layers.Length; i++)
            {
                Object.Destroy(_materials[i]);
                Object.Destroy(_meshes[i]);
            }
        }

        private void Build(int index, Camera camera, Material source, string name, float distance, float kind, int order)
        {
            // UV birimi ekran yüksekliğidir: ekranın altı -0.5, üstü +0.5
            float halfHeight = distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * Overlap;
            float halfV = 0.5f * Overlap;
            _meshes[index] = CorridorBackdropController.BuildScreenQuad(
                name, halfHeight * MaxAspect, halfHeight, halfV * MaxAspect, halfV);
            _materials[index] = new Material(source);
            _materials[index].SetFloat(KindId, kind);
            _layers[index] = CorridorBackdropController.CreateBackdropObject(
                name, camera.transform, _meshes[index], _materials[index], order);
            _layers[index].transform.localPosition = new Vector3(0f, 0f, distance);
            _layers[index].SetActive(false);
        }
    }
}
