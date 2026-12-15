using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Tek bir modül prefab örneğinin görsel transform ve kopuk/bağlı renk durumunu yansıtan ince bileşen.
    /// Katman: <c>Game.Runtime</c>.
    /// <para>
    /// <c>GetComponent</c> ve <see cref="MaterialPropertyBlock"/> tahsisi yalnızca <c>Awake</c> içinde yapılır;
    /// çalışma zamanında yeni materyal kopyası oluşturmaz (0 GC).
    /// </para>
    /// </summary>
    public sealed class ModuleView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Color attachedTint = Color.white;
        [SerializeField] private Color detachedTint = new Color(1f, 0.45f, 0.25f, 1f);

        private Transform _cachedTransform;
        private MaterialPropertyBlock _propertyBlock;
        private bool _lastDetachedVisual;
        private bool _hasAppliedTint;

        private void Awake()
        {
            _cachedTransform = transform;
            if (targetRenderer == null)
            {
                targetRenderer = GetComponentInChildren<Renderer>();
            }

            _propertyBlock = new MaterialPropertyBlock();
        }

        /// <summary>
        /// Simülasyondaki modül konumunu, yönelimini ve bağlı/kopuk görsel tonunu sahne objesine uygular. O(1), 0 GC.
        /// </summary>
        public void ApplyState(in ShipModuleState state, float planeY, bool isDetached)
        {
            _cachedTransform.position = new Vector3(state.Position.X, planeY, state.Position.Z);
            _cachedTransform.rotation = Quaternion.Euler(0f, state.HeadingRadians * Mathf.Rad2Deg, 0f);

            if (targetRenderer != null && (!_hasAppliedTint || _lastDetachedVisual != isDetached))
            {
                _propertyBlock.SetColor(BaseColorId, isDetached ? detachedTint : attachedTint);
                targetRenderer.SetPropertyBlock(_propertyBlock);
                _lastDetachedVisual = isDetached;
                _hasAppliedTint = true;
            }
        }
    }
}
