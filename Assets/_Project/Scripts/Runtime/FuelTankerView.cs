using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Yardım gemisinin görüntüsü: yakıt gemisi veya tamir gemisi, kendi tek parça modeliyle. Yalnızca görseldir;
    /// <see cref="RescueShips"/> taşır. Katman: <c>Game.Runtime</c>.
    /// <para>Model sahne başında bir kez kurulur (O(parça)); gösterme, taşıma ve gizleme O(1), 0 GC.</para>
    /// </summary>
    public sealed class FuelTankerView : MonoBehaviour
    {
        // Yan şerit: korsanların yanaştığı mesafeyle aynı
        public const float LaneOffset = 4.5f;

        /// <summary>Kokpit ortasından burna ve iş bölümünün ortasından arkaya bırakılan pay (m).</summary>
        public const float HalfLength = 1.3f;

        // Modeldeki bağlantı noktası (Tools/Blender/build_support_ships.py)
        private const string MountName = "Mount";

        private Transform _cachedTransform;
        private Vector3 _anchor;
        private float _lead;

        /// <summary>Geminin burnundan arkasına boy (m).</summary>
        public float Length => _lead + (2f * HalfLength);

        /// <summary>Borunun veya kolların oturduğu yükseklik (yerel Y); model yoksa 0.</summary>
        public float MountHeight { get; private set; }

        /// <summary>
        /// Boru ve robot kolların bağlandığı yer: iş bölümünün ortası. Gemi hangi yandan gelirse gelsin yerel +X'i trene bakar.
        /// </summary>
        public Transform Rig { get; private set; }

        /// <summary>Modeli kurar ve gizler. Yalnızca sahne başında çağrılır.</summary>
        /// <param name="model">Geminin modeli; <c>null</c> olabilir.</param>
        /// <param name="flameSource">Alevi kopyalanacak kokpit; alev onunla aynı mesh'i ve malzemeyi kullanır.</param>
        public void Build(GameObject model, Transform flameSource)
        {
            _cachedTransform = transform;
            if (model != null)
            {
                Transform mount = Instantiate(model, _cachedTransform).transform.Find(MountName);
                if (mount != null)
                {
                    Vector3 place = _cachedTransform.InverseTransformPoint(mount.position);
                    _lead = -place.z;
                    MountHeight = place.y;
                }
                else
                {
                    Debug.LogWarning("[FuelTankerView] Modelde bağlantı noktası yok: " + model.name, this);
                }
            }

            Transform flame = flameSource != null ? flameSource.Find(TrainThrusters.FlameName) : null;
            if (flame != null)
            {
                Instantiate(flame.gameObject, _cachedTransform, worldPositionStays: false);
            }

            Rig = new GameObject("Rig").transform;
            Rig.SetParent(_cachedTransform, false);
            Rig.localPosition = new Vector3(0f, 0f, -_lead);
            gameObject.SetActive(false);
        }

        /// <summary>Gemiyi, iş bölümü verilen yerin tam yanına gelecek biçimde şeride koyar ve görünür yapar. O(1), 0 GC.</summary>
        /// <param name="target">Yardım edilen kokpitin veya vagonun yeri.</param>
        /// <param name="rotation">Onun yönü; şerit buna göre ölçülür.</param>
        /// <param name="top">Üst şerit mi.</param>
        /// <param name="offset">Durduğu noktaya uzaklığı (m).</param>
        public void Show(Vector3 target, Quaternion rotation, bool top, float offset)
        {
            _anchor = target + (rotation * new Vector3(top ? -LaneOffset : LaneOffset, 0f, _lead));
            _cachedTransform.rotation = rotation;
            Rig.localRotation = Quaternion.Euler(0f, top ? 0f : 180f, 0f);
            SetOffset(offset);
            gameObject.SetActive(true);
        }

        /// <summary>Durduğu noktaya göre ileri veya geri taşır.</summary>
        public void SetOffset(float offset)
        {
            _cachedTransform.position = _anchor + (_cachedTransform.forward * offset);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
