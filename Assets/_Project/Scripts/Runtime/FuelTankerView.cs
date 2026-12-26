using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Yardım gemisinin görüntüsü: oyuncunun lokomotif modeli ve arkasında tek vagon (yakıt tankerinde yakıt, acil yardım
    /// gemisinde yük vagonu). Yalnızca görseldir; <see cref="RescueShips"/> taşır. Katman: <c>Game.Runtime</c>.
    /// <para>Model sahne başında bir kez kurulur (O(parça)); gösterme, taşıma ve gizleme O(1), 0 GC.</para>
    /// </summary>
    public sealed class FuelTankerView : MonoBehaviour
    {
        // Yan şerit: korsanların yanaştığı mesafeyle aynı
        public const float LaneOffset = 4.5f;

        private Transform _cachedTransform;
        private Vector3 _anchor;

        /// <summary>Vagonun en üst noktası (yerel Y); vagon yoksa 0.</summary>
        public float WagonTop { get; private set; }

        /// <summary>
        /// Modelleri betiksiz kopyalar (mesh ve malzemeler paylaşılır) ve gizler. <paramref name="wagon"/> boşsa yalnızca
        /// lokomotif gelir.
        /// </summary>
        public void Build(Transform locomotive, GameObject wagon, float spacing)
        {
            _cachedTransform = transform;
            if (locomotive != null)
            {
                CopyVisual(locomotive, _cachedTransform, Vector3.zero, Quaternion.identity);
            }

            if (wagon != null)
            {
                CopyVisual(wagon.transform, _cachedTransform, new Vector3(0f, 0f, -spacing), Quaternion.identity);
                WagonTop = MeasureTop(_cachedTransform.GetChild(_cachedTransform.childCount - 1));
            }

            gameObject.SetActive(false);
        }

        /// <summary>Tankeri trenin yan şeridine koyar ve görünür yapar.</summary>
        public void Show(Vector3 shipPosition, Quaternion shipRotation, float offset)
        {
            _anchor = shipPosition + new Vector3(0f, 0f, LaneOffset);
            _cachedTransform.rotation = shipRotation;
            SetOffset(offset);
            gameObject.SetActive(true);
        }

        /// <summary>Durduğu noktaya göre ileri veya geri taşır.</summary>
        public void SetOffset(float offset)
        {
            _cachedTransform.position = _anchor + (_cachedTransform.forward * offset);
        }

        public void Hide() => gameObject.SetActive(false);

        /// <summary>Kopyalanan parçaların en üst noktası; kapalı nesnede de doğru olsun diye mesh'ten ölçülür. O(parça).</summary>
        private float MeasureTop(Transform wagon)
        {
            float top = 0f;
            foreach (MeshFilter filter in wagon.GetComponentsInChildren<MeshFilter>(true))
            {
                Bounds bounds = filter.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                    Vector3 point = filter.transform.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, sign));
                    top = Mathf.Max(top, _cachedTransform.InverseTransformPoint(point).y);
                }
            }

            return top;
        }

        private static void CopyVisual(Transform source, Transform parent, Vector3 position, Quaternion rotation)
        {
            var copy = new GameObject(source.name);
            copy.layer = source.gameObject.layer;
            Transform target = copy.transform;
            target.SetParent(parent, false);
            target.localPosition = position;
            target.localRotation = rotation;
            target.localScale = source.localScale;

            MeshFilter filter = source.GetComponent<MeshFilter>();
            MeshRenderer renderer = source.GetComponent<MeshRenderer>();
            if (filter != null && renderer != null && renderer.enabled)
            {
                copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                MeshRenderer view = copy.AddComponent<MeshRenderer>();
                view.sharedMaterials = renderer.sharedMaterials;
                view.shadowCastingMode = renderer.shadowCastingMode;
                view.receiveShadows = renderer.receiveShadows;
            }

            for (int i = 0; i < source.childCount; i++)
            {
                Transform child = source.GetChild(i);
                if (child.gameObject.activeSelf)
                {
                    CopyVisual(child, target, child.localPosition, child.localRotation);
                }
            }
        }
    }
}
