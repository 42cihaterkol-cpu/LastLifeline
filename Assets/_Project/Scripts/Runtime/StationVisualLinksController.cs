using UnityEngine;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Güvenli istasyonlarda (<c>IsDocked</c>) çalışan taretlerin menzil halkalarını
    /// (<see cref="CorridorCombatSimulation.TurretRange"/> = 7m) ve komşu (<c>Prev</c>/<c>Next</c>)
    /// <c>FuelCryo–BioCargo</c> soğutma bağlarını 12'lik önceden ayrılmış <see cref="LineRenderer"/>
    /// havuzuyla çizen ince görselleştirme bileşeni. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Zero-GC: Havuzdaki 12 <c>LineRenderer</c>, birim çember tabloları ve köşe tamponları yalnızca
    /// <c>Awake</c> içinde ayrılır; <c>LateUpdate</c> içinde hiçbir tahsis yapılmaz.
    /// </para>
    /// </summary>
    public sealed class StationVisualLinksController : MonoBehaviour
    {
        private const int PoolSize = 12;
        private const float DefaultTurretRange = 7.0f;

        [SerializeField] private StarMapAndHudController hudController;
        [SerializeField] private ShipController shipController;
        [SerializeField] private ShipChainController chainController;
        [SerializeField] private CorridorDefenseController defenseController;
        [SerializeField] private Material turretRangeMaterial;
        [SerializeField] private Material cryoLinkMaterial;
        [SerializeField, Min(12)] private int circleSegments = 36;
        [SerializeField] private float lineHeightOffsetY = 0.25f;
        [SerializeField, Min(0.02f)] private float turretLineWidth = 0.08f;
        [SerializeField, Min(0.02f)] private float cryoLineWidth = 0.14f;

        private readonly LineRenderer[] _pool = new LineRenderer[PoolSize];
        private readonly Vector3[] _linkPoints = new Vector3[2];
        private Vector3[] _circlePoints;
        private float[] _unitCos;
        private float[] _unitSin;
        private int _activeCount;

        private void Awake()
        {
            if (hudController == null)
            {
                hudController = GetComponent<StarMapAndHudController>();
            }

            if (defenseController == null)
            {
                defenseController = GetComponent<CorridorDefenseController>();
            }

            BuildUnitCircleTables();
            AllocateLinePool();
        }

        private void LateUpdate()
        {
            bool isDocked = hudController != null
                && !hudController.IsGameOver
                && hudController.Plan != null
                && hudController.Plan.IsDocked;

            ShipChain chain = chainController != null ? chainController.Chain : null;
            if (!isDocked || chain == null || chain.Attached.Head == null)
            {
                if (_activeCount > 0)
                {
                    DisablePoolFrom(0);
                    _activeCount = 0;
                }

                return;
            }

            float y = (shipController != null ? shipController.FlightPlaneY : 0f) + lineHeightOffsetY;
            float range = defenseController != null && defenseController.Combat != null
                ? defenseController.Combat.TurretRange
                : DefaultTurretRange;

            int used = 0;

            // 1) Çalışan her taret için 7m yarıçaplı menzil halkası
            for (DLNode<ShipModuleState> n = chain.Attached.Head.Next; n != null && used < PoolSize; n = n.Next)
            {
                if (!n.Value.IsTurretOperational)
                {
                    continue;
                }

                DrawTurretRing(_pool[used], n.Value.Position.X, y, n.Value.Position.Z, range);
                used++;
            }

            // 2) Bitişik (Prev/Next) aktif FuelCryo – BioCargo çiftleri arasında soğutma bağı çizgisi
            for (DLNode<ShipModuleState> n = chain.Attached.Head.Next; n != null && n.Next != null && used < PoolSize; n = n.Next)
            {
                DLNode<ShipModuleState> next = n.Next;
                if (!IsCryoBioPair(in n.Value, in next.Value))
                {
                    continue;
                }

                DrawCryoLink(
                    _pool[used],
                    n.Value.Position.X,
                    n.Value.Position.Z,
                    next.Value.Position.X,
                    next.Value.Position.Z,
                    y + 0.1f);
                used++;
            }

            if (used < _activeCount)
            {
                DisablePoolFrom(used);
            }

            _activeCount = used;
        }

        private static bool IsCryoBioPair(in ShipModuleState a, in ShipModuleState b)
        {
            bool aCryoToBio = a.IsCryoActive && b.Kind == ModuleKind.BioCargo && !b.IsUninspectedDerelict;
            bool bCryoToBio = b.IsCryoActive && a.Kind == ModuleKind.BioCargo && !a.IsUninspectedDerelict;
            return aCryoToBio || bCryoToBio;
        }

        private void DrawTurretRing(LineRenderer lr, float cx, float y, float cz, float radius)
        {
            for (int i = 0; i < _circlePoints.Length; i++)
            {
                _circlePoints[i] = new Vector3(cx + (_unitCos[i] * radius), y, cz + (_unitSin[i] * radius));
            }

            lr.loop = true;
            if (lr.positionCount != _circlePoints.Length)
            {
                lr.positionCount = _circlePoints.Length;
            }

            lr.SetPositions(_circlePoints);
            lr.startWidth = turretLineWidth;
            lr.endWidth = turretLineWidth;

            if (turretRangeMaterial != null && !ReferenceEquals(lr.sharedMaterial, turretRangeMaterial))
            {
                lr.sharedMaterial = turretRangeMaterial;
            }

            if (!lr.enabled)
            {
                lr.enabled = true;
            }
        }

        private void DrawCryoLink(LineRenderer lr, float x0, float z0, float x1, float z1, float y)
        {
            _linkPoints[0] = new Vector3(x0, y, z0);
            _linkPoints[1] = new Vector3(x1, y, z1);

            lr.loop = false;
            if (lr.positionCount != 2)
            {
                lr.positionCount = 2;
            }

            lr.SetPositions(_linkPoints);
            lr.startWidth = cryoLineWidth;
            lr.endWidth = cryoLineWidth;

            if (cryoLinkMaterial != null && !ReferenceEquals(lr.sharedMaterial, cryoLinkMaterial))
            {
                lr.sharedMaterial = cryoLinkMaterial;
            }

            if (!lr.enabled)
            {
                lr.enabled = true;
            }
        }

        private void DisablePoolFrom(int startIndex)
        {
            for (int i = startIndex; i < PoolSize; i++)
            {
                if (_pool[i] != null && _pool[i].enabled)
                {
                    _pool[i].enabled = false;
                }
            }
        }

        private void BuildUnitCircleTables()
        {
            int segs = Mathf.Max(12, circleSegments);
            _circlePoints = new Vector3[segs];
            _unitCos = new float[segs];
            _unitSin = new float[segs];

            float step = (Mathf.PI * 2f) / segs;
            for (int i = 0; i < segs; i++)
            {
                float angle = i * step;
                _unitCos[i] = Mathf.Cos(angle);
                _unitSin[i] = Mathf.Sin(angle);
            }
        }

        private void AllocateLinePool()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var child = new GameObject("StationVisualLink_" + i);
                child.transform.SetParent(transform, worldPositionStays: false);

                LineRenderer lr = child.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.allowOcclusionWhenDynamic = false;
                lr.numCapVertices = 2;
                lr.numCornerVertices = 2;
                if (turretRangeMaterial != null)
                {
                    lr.sharedMaterial = turretRangeMaterial;
                }

                lr.enabled = false;
                _pool[i] = lr;
            }
        }
    }
}
