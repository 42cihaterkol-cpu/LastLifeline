using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Tek veya çok parçalı (Blender blockout / prefab variant) bir vagonun görsel transform, 3 aşamalı hasar
    /// (Aktif / Sarı Arıza) ve kopuk durumunu yansıtan ince bileşen. Katman: <c>Game.Runtime</c>.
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

        [Header("Fallback Tints (Paylaşımlı durum materyali atanmamış eski prefab'lar için)")]
        [SerializeField] private Color attachedTint = Color.white;
        [SerializeField] private Color malfunctioningTint = new Color(0.969f, 0.776f, 0.102f, 1f);
        [SerializeField] private Color detachedTint = new Color(0.788f, 0.337f, 0.196f, 1f);

        private Transform _cachedTransform;
        private Renderer[] _renderers;
        private Material[][] _originalSharedMaterials;
        private Material[][] _overrideBuffers;
        private MaterialPropertyBlock _fallbackPropertyBlock;

        private bool _lastDetachedVisual;
        private ModuleHealthStage _lastStageVisual;
        private bool _hasAppliedVisual;
        private bool _hasFallbackBlockActive;
        private GameObject _flame;

        // Taret parçaları (yalnızca modelde Turret_Yaw ve Gun_Pitch bulunan vagonlarda dolu)
        private const float AimHoldSeconds = 0.8f;
        private const float ReturnDegreesPerSecond = 180f;
        private const float MinPitch = -30f;
        private const float MaxPitch = 60f;

        private Transform _turretYaw;
        private Transform _gunPitch;
        private Quaternion _yawRestLocal;
        private Quaternion _pitchRestLocal;
        private Vector3 _restBarrelLocal;
        private Vector3 _muzzleLocal;
        private float _yawAngle;
        private float _pitchAngle;
        private float _aimHold;
        private bool _aiming;

        private void Awake()
        {
            _cachedTransform = transform;
            CacheTurretParts();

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
        /// Vagonun itici alevini verir. Alev yalnızca sağlam ve trene bağlı vagonda yanar; arıza rengi ona uygulanmaz. O(1).
        /// </summary>
        public void SetFlame(GameObject flame)
        {
            _flame = flame;
            _hasAppliedVisual = false;
        }

        /// <summary>
        /// Taret kafasını ve namluyu hedefe çevirir, namlu ucunun dünya konumunu verir. Modelde taret parçaları
        /// yoksa <c>false</c> döner. Yalnızca görseldir; hasar ve menzile etkisi yoktur. O(1), 0 GC.
        /// </summary>
        public bool AimTurretAt(Vector3 target, out Vector3 muzzle)
        {
            if (_turretYaw == null || _gunPitch == null)
            {
                muzzle = default;
                return false;
            }

            Vector3 rest = _turretYaw.parent.TransformDirection(_restBarrelLocal);
            rest.y = 0f;
            Vector3 flat = target - _turretYaw.position;
            flat.y = 0f;
            _yawAngle = Vector3.SignedAngle(rest, flat, Vector3.up);

            Vector3 fromGun = target - _gunPitch.position;
            float horizontal = Mathf.Sqrt((fromGun.x * fromGun.x) + (fromGun.z * fromGun.z));
            _pitchAngle = Mathf.Clamp(Mathf.Atan2(fromGun.y, horizontal) * Mathf.Rad2Deg, MinPitch, MaxPitch);

            _aimHold = AimHoldSeconds;
            _aiming = true;
            ApplyAim();
            muzzle = _gunPitch.TransformPoint(_muzzleLocal);
            return true;
        }

        // Ateş kesilince kafa yumuşakça eski yönüne döner
        private void LateUpdate()
        {
            if (!_aiming)
            {
                return;
            }

            if (_aimHold > 0f)
            {
                _aimHold -= Time.deltaTime;
            }
            else
            {
                float step = ReturnDegreesPerSecond * Time.deltaTime;
                _yawAngle = Mathf.MoveTowards(_yawAngle, 0f, step);
                _pitchAngle = Mathf.MoveTowards(_pitchAngle, 0f, step);
                _aiming = _yawAngle != 0f || _pitchAngle != 0f;
            }

            ApplyAim();
        }

        private void ApplyAim()
        {
            _turretYaw.rotation = Quaternion.AngleAxis(_yawAngle, Vector3.up)
                * (_turretYaw.parent.rotation * _yawRestLocal);

            Vector3 barrel = _turretYaw.parent.TransformDirection(_restBarrelLocal);
            barrel.y = 0f;
            barrel = Quaternion.AngleAxis(_yawAngle, Vector3.up) * barrel.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, barrel);
            // Önce dinlenme duruşuna al, sonra yükseliş açısını uygula
            _gunPitch.localRotation = _pitchRestLocal;
            _gunPitch.rotation = Quaternion.AngleAxis(-_pitchAngle, right) * _gunPitch.rotation;
        }

        /// <summary>Taret parçalarını, namlu yönünü ve ucunu model geometrisinden bir kez bulur.</summary>
        private void CacheTurretParts()
        {
            foreach (Transform part in GetComponentsInChildren<Transform>(includeInactive: true))
            {
                string partName = part.name;
                if (partName.Contains("Body"))
                {
                    continue;
                }

                if (_turretYaw == null && partName.StartsWith("Turret_Yaw", System.StringComparison.Ordinal))
                {
                    _turretYaw = part;
                }
                else if (_gunPitch == null && partName.StartsWith("Gun_Pitch", System.StringComparison.Ordinal))
                {
                    _gunPitch = part;
                }
            }

            MeshFilter gun = _gunPitch != null ? _gunPitch.GetComponentInChildren<MeshFilter>(true) : null;
            if (_turretYaw == null || gun == null || gun.sharedMesh == null)
            {
                _turretYaw = null;
                _gunPitch = null;
                return;
            }

            Bounds bounds = gun.sharedMesh.bounds;
            Vector3 pivot = _gunPitch.position;
            Vector3 center = gun.transform.TransformPoint(bounds.center);
            Vector3 forward = center - pivot;
            forward.y = 0f;
            forward.Normalize();

            float reach = 0f;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 sign = new Vector3(
                    (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                Vector3 point = gun.transform.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, sign));
                reach = Mathf.Max(reach, Vector3.Dot(point - pivot, forward));
            }

            Vector3 tip = center + (forward * (reach - Vector3.Dot(center - pivot, forward)));
            _muzzleLocal = _gunPitch.InverseTransformPoint(tip);
            _yawRestLocal = _turretYaw.localRotation;
            _pitchRestLocal = _gunPitch.localRotation;
            _restBarrelLocal = _turretYaw.parent.InverseTransformDirection(forward);
        }

        /// <summary>
        /// Simülasyondaki vagon konumunu, yönelimini, 3 aşamalı hasar ve kopuk görünümünü uygular. O(R), 0 GC.
        /// </summary>
        public void ApplyState(in ShipModuleState state, float planeY, bool isDetached)
        {
            _cachedTransform.position = new Vector3(state.Position.X, planeY, state.Position.Z);
            _cachedTransform.rotation = Quaternion.Euler(0f, state.HeadingRadians * Mathf.Rad2Deg, 0f);

            ApplyLook(state.HealthStage, isDetached);
        }

        /// <summary>Durum malzemelerini başka bir vagondan alır; oyun açılırken üretilen kokpit görünümü içindir. O(1).</summary>
        /// <returns>O vagonda durum malzemesi yoksa <c>false</c>.</returns>
        public bool UseStateMaterialsOf(ModuleView other)
        {
            visualPalette = other.visualPalette;
            malfunctioningMaterial = other.malfunctioningMaterial;
            detachedMaterial = other.detachedMaterial;
            _hasAppliedVisual = false;
            return HasAnySharedStateMaterialConfigured();
        }

        /// <summary>Yalnızca renkleri uygular, yeri değiştirmez. Değişiklik yoksa O(1), varsa O(R); 0 GC.</summary>
        public void ApplyLook(ModuleHealthStage stage, bool isDetached)
        {
            if (_renderers.Length == 0
                || (_hasAppliedVisual
                    && _lastDetachedVisual == isDetached
                    && _lastStageVisual == stage))
            {
                return;
            }

            Material overrideMat = ResolveStateMaterial(stage, isDetached);
            bool isNormalAttached = stage == ModuleHealthStage.Active && !isDetached;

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
                Color tint = stage == ModuleHealthStage.Malfunctioning
                    ? malfunctioningTint
                    : (isDetached ? detachedTint : attachedTint);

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

            if (_flame != null)
            {
                _flame.SetActive(isNormalAttached);
            }

            _lastDetachedVisual = isDetached;
            _lastStageVisual = stage;
            _hasAppliedVisual = true;
        }

        private Material ResolveStateMaterial(ModuleHealthStage stage, bool isDetached)
        {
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
                || detachedMaterial != null;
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
