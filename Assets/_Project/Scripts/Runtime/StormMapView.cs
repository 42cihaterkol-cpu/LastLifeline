using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Güneş fırtınasının rota haritasındaki kızıl, dumanlı alanı: harita düzleminde yatan tek dörtgen. Yerini ve büyüklüğünü
    /// <see cref="StormField"/> bilir. Katman: <c>Game.Runtime</c>. Kurulum bir kez; her kare O(1), 0 GC.
    /// </summary>
    public sealed class StormMapView
    {
        private const string MaterialPath = "Effects/LL_Storm_Map";
        private const float Height = 1f;

        // Duman kuralın dairesinden biraz taşar; gölgelendiricideki sayıyla aynı olmalıdır
        private const float Spread = 1.4f;
        private const float FormingStrength = 0.45f;
        private const float FadeSeconds = 1.5f;
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");

        private readonly WorldEvents _events;
        private readonly Transform _cloud;
        private readonly Material _material;
        private readonly Mesh _mesh;
        private float _strength;

        /// <param name="map">Haritanın kökü; yerel X ve Z harita eksenleridir.</param>
        /// <param name="events">Fırtınanın aşaması ve yeri.</param>
        public StormMapView(Transform map, WorldEvents events)
        {
            _events = events;
            var source = Resources.Load<Material>(MaterialPath);
            if (source == null)
            {
                Debug.LogWarning("[StormMapView] Malzeme bulunamadı: " + MaterialPath, map);
                return;
            }

            _material = new Material(source);
            _mesh = CorridorBackdropController.BuildScreenQuad("StormCloudMesh", 1f, 1f, 1f, 1f);
            _cloud = CorridorBackdropController.CreateBackdropObject("StormCloud", map, _mesh, _material, 1).transform;
            _cloud.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float size = events.Field.Radius * Spread;
            _cloud.localScale = new Vector3(size, size, 1f);
            _cloud.gameObject.SetActive(false);
        }

        /// <summary>Alanı yerine taşır; belirirken soluk, sürerken tam, biterken yavaşça kaybolur.</summary>
        public void Tick(float deltaTime)
        {
            if (_cloud == null)
            {
                return;
            }

            float target = _events.Storm == StormPhase.Active ? 1f : _events.Storm == StormPhase.Warning ? FormingStrength : 0f;
            _strength = Mathf.MoveTowards(_strength, target, deltaTime / FadeSeconds);
            bool visible = _strength > 0f;
            if (_cloud.gameObject.activeSelf != visible)
            {
                _cloud.gameObject.SetActive(visible);
            }

            if (visible)
            {
                _cloud.localPosition = new Vector3(_events.Field.X, Height, _events.Field.Y);
                _material.SetFloat(StrengthId, _strength);
            }
        }

        /// <summary>Üretilen malzemeyi ve mesh'i siler; sahne kapanırken bir kez çağrılır.</summary>
        public void Dispose()
        {
            Object.Destroy(_material);
            Object.Destroy(_mesh);
        }
    }
}
