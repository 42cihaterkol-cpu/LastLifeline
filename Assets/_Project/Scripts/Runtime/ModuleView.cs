using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Tek bir vagon prefab örneğinin görsel transform, 3 aşamalı hasar (Aktif/Sarı Arıza) ve
    /// kopuk/gizli enkaz renk durumunu yansıtan ince bileşen. Katman: <c>Game.Runtime</c>.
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
        [SerializeField] private Color malfunctioningTint = new Color(1f, 0.85f, 0.15f, 1f);
        [SerializeField] private Color detachedTint = new Color(1f, 0.45f, 0.25f, 1f);
        [SerializeField] private Color derelictTint = new Color(0.68f, 0.68f, 0.74f, 1f);

        private Transform _cachedTransform;
        private MaterialPropertyBlock _propertyBlock;
        private bool _lastDetachedVisual;
        private ModuleHealthStage _lastStageVisual;
        private bool _lastDerelictVisual;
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
        /// Simülasyondaki vagon konumunu, yönelimini, 3 aşamalı hasar ve kopuk/enkaz tonunu uygular. O(1), 0 GC.
        /// </summary>
        public void ApplyState(in ShipModuleState state, float planeY, bool isDetached)
        {
            _cachedTransform.position = new Vector3(state.Position.X, planeY, state.Position.Z);
            _cachedTransform.rotation = Quaternion.Euler(0f, state.HeadingRadians * Mathf.Rad2Deg, 0f);

            ModuleHealthStage stage = state.HealthStage;
            bool isDerelict = state.IsUninspectedDerelict;

            if (targetRenderer != null
                && (!_hasAppliedTint
                    || _lastDetachedVisual != isDetached
                    || _lastStageVisual != stage
                    || _lastDerelictVisual != isDerelict))
            {
                Color tint = isDerelict
                    ? derelictTint
                    : (stage == ModuleHealthStage.Malfunctioning
                        ? malfunctioningTint
                        : (isDetached ? detachedTint : attachedTint));

                _propertyBlock.SetColor(BaseColorId, tint);
                targetRenderer.SetPropertyBlock(_propertyBlock);
                _lastDetachedVisual = isDetached;
                _lastStageVisual = stage;
                _lastDerelictVisual = isDerelict;
                _hasAppliedTint = true;
            }
        }
    }
}
