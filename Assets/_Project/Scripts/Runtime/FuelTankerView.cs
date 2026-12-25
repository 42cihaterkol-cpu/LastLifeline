using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Acil yakıt tankerinin görüntüsü: oyuncunun lokomotif modeli ve arkasında tek yakıt vagonu. Yalnızca görseldir;
    /// zamanı ve yakıtı <c>Game.Simulation.FuelRescue</c> yönetir. Katman: <c>Game.Runtime</c>.
    /// <para>Model sahne başında bir kez kurulur (O(parça)); gösterme, taşıma ve gizleme O(1), 0 GC.</para>
    /// </summary>
    public sealed class FuelTankerView : MonoBehaviour
    {
        // Yan şerit: korsanların yanaştığı mesafeyle aynı
        private const float LaneOffset = 4.5f;

        private Transform _cachedTransform;
        private Vector3 _anchor;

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
