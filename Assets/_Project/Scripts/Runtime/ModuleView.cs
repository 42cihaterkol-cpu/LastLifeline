using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Tek veya çok parçalı (Blender blockout / prefab variant) bir vagonun görsel transform, 3 aşamalı hasar
    /// (Aktif / Sarı Arıza) ve kopuk/gizli enkaz durumunu yansıtan ince bileşen. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Tüm alt <see cref="Renderer"/> bileşenleri ve materyal dizileri yalnızca <c>Awake</c> içinde bir kez
    /// önbelleklenir (0 GC). Paylaşımlı durum materyalleri (<see cref="VisualPaletteConfig"/> veya doğrudan alanlar)
    /// atanmışsa <c>sharedMaterial</c>/<c>sharedMaterials</c> geçişiyle SRP Batcher uyumluluğunu korur;
    /// eski prefab'larda materyal boşsa geriye dönük uyumlu <c>MaterialPropertyBlock</c> yedeğine düşer.
    /// </para>
    /// </summary>
    public sealed class ModuleView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Header("Renderers (Opsiyonel — boşsa Awake'te tüm alt Renderer'lar önbelleklenir)")]
        [SerializeField] private Renderer targetRenderer;

        [Header("Shared State Materials (SRP Batcher Uyumlu — Opsiyonel)")]
        [SerializeField] private VisualPaletteConfig visualPalette;
        [SerializeField] private Material malfunctioningMaterial;
        [SerializeField] private Material detachedMaterial;
        [SerializeField] private Material derelictMaterial;

        [Header("Fallback Tints (Paylaşımlı durum materyali atanmamış eski prefab'lar için)")]
        [SerializeField] private Color attachedTint = Color.white;
        [SerializeField] private Color malfunctioningTint = new Color(0.969f, 0.776f, 0.102f, 1f);
        [SerializeField] private Color detachedTint = new Color(0.788f, 0.337f, 0.196f, 1f);
        [SerializeField] private Color derelictTint = new Color(0.498f, 0.533f, 0.588f, 1f);

        private Transform _cachedTransform;
        private Renderer[] _renderers;
        private Material[][] _originalSharedMaterials;
        private Material[][] _overrideBuffers;
        private MaterialPropertyBlock _fallbackPropertyBlock;

        private bool _lastDetachedVisual;
        private ModuleHealthStage _lastStageVisual;
        private bool _lastDerelictVisual;
        private bool _hasAppliedVisual;
        private bool _hasFallbackBlockActive;

        private void Awake()
        {
            _cachedTransform = transform;

            Renderer[] children = GetComponentsInChildren<Renderer>(includeInactive: true);
            if (children != null && children.Length > 0)
            {
                _renderers = children;
            }
            else if (targetRenderer != null)
            {
                _renderers = new[] { targetRenderer };
            }
            else
            {
                _renderers = System.Array.Empty<Renderer>();
            }

            int count = _renderers.Length;
            _originalSharedMaterials = new Material[count][];
            _overrideBuffers = new Material[count][];

            for (int i = 0; i < count; i++)
            {
                Renderer r = _renderers[i];
                if (r == null)
                {
                    continue;
                }

                Material[] mats = r.sharedMaterials;
                _originalSharedMaterials[i] = mats;
                _overrideBuffers[i] = mats != null && mats.Length > 1 ? new Material[mats.Length] : null;
            }

            _fallbackPropertyBlock = new MaterialPropertyBlock();
        }

        /// <summary>
        /// Simülasyondaki vagon konumunu, yönelimini, 3 aşamalı hasar ve kopuk/enkaz görünümünü uygular. O(R), 0 GC.
        /// </summary>
        public void ApplyState(in ShipModuleState state, float planeY, bool isDetached)
        {
            _cachedTransform.position = new Vector3(state.Position.X, planeY, state.Position.Z);
            _cachedTransform.rotation = Quaternion.Euler(0f, state.HeadingRadians * Mathf.Rad2Deg, 0f);

            ModuleHealthStage stage = state.HealthStage;
            bool isDerelict = state.IsUninspectedDerelict;

            if (_renderers.Length == 0
                || (_hasAppliedVisual
                    && _lastDetachedVisual == isDetached
                    && _lastStageVisual == stage
                    && _lastDerelictVisual == isDerelict))
            {
                return;
            }

            Material overrideMat = ResolveStateMaterial(stage, isDetached, isDerelict);
            bool isNormalAttached = !isDerelict && stage == ModuleHealthStage.Active && !isDetached;

            if (overrideMat != null)
            {
                // Paylaşımlı durum materyali ile SRP Batcher uyumlu, 0 GC geçiş
                ClearFallbackBlocksIfNeeded();
                ApplyOverrideMaterialToAll(overrideMat);
            }
            else if (isNormalAttached && HasAnySharedStateMaterialConfigured())
            {
                // Orijinal paylaşımlı materyallere geri dön (0 GC)
                ClearFallbackBlocksIfNeeded();
                RestoreOriginalMaterials();
            }
            else
            {
                // Eski prefab'lar için geriye dönük uyumlu MaterialPropertyBlock yedeği (0 GC)
                RestoreOriginalMaterials();
                Color tint = isDerelict
                    ? derelictTint
                    : (stage == ModuleHealthStage.Malfunctioning
                        ? malfunctioningTint
                        : (isDetached ? detachedTint : attachedTint));

                _fallbackPropertyBlock.SetColor(BaseColorId, tint);
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null)
                    {
                        _renderers[i].SetPropertyBlock(_fallbackPropertyBlock);
                    }
                }

                _hasFallbackBlockActive = true;
            }

            _lastDetachedVisual = isDetached;
            _lastStageVisual = stage;
            _lastDerelictVisual = isDerelict;
            _hasAppliedVisual = true;
        }

        private Material ResolveStateMaterial(ModuleHealthStage stage, bool isDetached, bool isDerelict)
        {
            if (isDerelict)
            {
                return derelictMaterial != null
                    ? derelictMaterial
                    : (visualPalette != null ? visualPalette.DerelictStateMaterial : null);
            }

            if (stage == ModuleHealthStage.Malfunctioning)
            {
                return malfunctioningMaterial != null
                    ? malfunctioningMaterial
                    : (visualPalette != null ? visualPalette.MalfunctioningStateMaterial : null);
            }

            if (isDetached)
            {
                return detachedMaterial != null
                    ? detachedMaterial
                    : (visualPalette != null ? visualPalette.DetachedStateMaterial : null);
            }

            return null;
        }

        private bool HasAnySharedStateMaterialConfigured()
        {
            return visualPalette != null
                || malfunctioningMaterial != null
                || detachedMaterial != null
                || derelictMaterial != null;
        }

        private void ApplyOverrideMaterialToAll(Material overrideMat)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer r = _renderers[i];
                if (r == null)
                {
                    continue;
                }

                Material[] buffer = _overrideBuffers[i];
                if (buffer != null)
                {
                    for (int m = 0; m < buffer.Length; m++)
                    {
                        buffer[m] = overrideMat;
                    }

                    r.sharedMaterials = buffer;
                }
                else
                {
                    r.sharedMaterial = overrideMat;
                }
            }
        }

        private void RestoreOriginalMaterials()
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer r = _renderers[i];
                Material[] originals = _originalSharedMaterials[i];
                if (r != null && originals != null && originals.Length > 0)
                {
                    if (originals.Length == 1)
                    {
                        r.sharedMaterial = originals[0];
                    }
                    else
                    {
                        r.sharedMaterials = originals;
                    }
                }
            }
        }

        private void ClearFallbackBlocksIfNeeded()
        {
            if (!_hasFallbackBlockActive)
            {
                return;
            }

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].SetPropertyBlock(null);
                }
            }

            _hasFallbackBlockActive = false;
        }
    }
}
