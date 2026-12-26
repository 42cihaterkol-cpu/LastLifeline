using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>Kalkıştan varışa kadar, ekranda görünen hiçbir istasyon kaybolmaz ve yer değiştirmez.</summary>
    public sealed class StationViewPlayTests : SectorFlightFixture
    {
        /// <summary>Vagonlar oyunun ilk karesinde eklenir; istasyon onlardan önce ölçülüp yana kaymış kalmamalı.</summary>
        [UnityTest]
        public IEnumerator FirstStation_IsCentredOnTheWholeTrain()
        {
            yield return LoadGame();
            var stations = Object.FindAnyObjectByType<StationBackdrop>();
            var follow = Object.FindAnyObjectByType<CorridorCameraFollow>();
            Assert.That(Chain.AttachedCount, Is.GreaterThan(1), "Bu test en az 1 vagon ister.");

            // Alpha Dock'un peronu, modelin ortasından 1 birim (ölçeksiz) geridedir
            float middle = (Chain.Hull.Value.Position.X + Chain.Attached.Tail.Value.Position.X) * 0.5f;
            Assert.That(stations.IsPlaced(StationContracts.AlphaDock), Is.True);
            Assert.That(stations.PositionOf(StationContracts.AlphaDock), Is.EqualTo(middle + follow.StationScale).Within(0.1f));
        }

        [UnityTest]
        public IEnumerator VisibleStations_NeverVanishOrMove_OnTheWholeLeg()
        {
            yield return LoadGame();
            var stations = Object.FindAnyObjectByType<StationBackdrop>();
            Assert.That(stations != null, "Sahnede StationBackdrop yok.");
            Depart(threats: false);

            var seen = new bool[StationContracts.StationCount + 1];
            var places = new float[StationContracts.StationCount + 1];
            Input.Press(Keys.dKey);
            float deadline = Time.time + 90f;
            while (Hud.IsVoyageActive && Time.time < deadline)
            {
                for (int id = 1; id <= StationContracts.StationCount; id++)
                {
                    seen[id] = stations.IsSeen(id);
                    places[id] = stations.PositionOf(id);
                }

                yield return null;
                for (int id = 1; id <= StationContracts.StationCount; id++)
                {
                    if (seen[id])
                    {
                        Assert.That(stations.IsPlaced(id), Is.True, "Görünen istasyon kayboldu: " + id);
                        Assert.That(stations.PositionOf(id), Is.EqualTo(places[id]), "Görünen istasyon yer değiştirdi: " + id);
                    }
                }
            }

            Input.Release(Keys.dKey);
            Assert.That(Hud.Plan.IsDocked, Is.True, "Tren 90 saniyede varamadı.");
            Assert.That(stations.IsPlaced(Hud.Plan.StartNodeId), Is.True);
            Assert.That(stations.PositionOf(Hud.Plan.StartNodeId), Is.EqualTo(Ship.transform.position.x).Within(20f));
        }
    }
}
