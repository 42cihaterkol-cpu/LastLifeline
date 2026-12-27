using System.Collections;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Game.Collections;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// PlayMode testlerinin ortak kurulumu: <c>SectorFlight</c> sahnesini açar ve sahte klavye takar.
    /// Gerçek klavye ve fare test sırasında yok sayılır; tuşa basmak sonucu bozmaz.
    /// </summary>
    public abstract class SectorFlightFixture
    {
        protected const string BootScene = "Boot";
        protected const string GameScene = "SectorFlight";

        private const int AlphaDock = 1;
        private const int CeresOutpost = 2;

        protected static readonly WaitForFixedUpdate FixedStep = new WaitForFixedUpdate();

        protected InputTestFixture Input;
        protected Keyboard Keys;
        protected StarMapAndHudController Hud;
        protected ShipController Ship;
        protected ShipChainController Wagons;
        protected CorridorDefenseController Defense;
        protected StationScreenController Station;
        protected ShipChain Chain;

        private bool _oldRunInBackground;
        private NativeLeakDetectionMode _oldLeakMode;

        [UnitySetUp]
        public IEnumerator PrepareInput()
        {
            _oldRunInBackground = Application.runInBackground;
            _oldLeakMode = NativeLeakDetection.Mode;
            Application.runInBackground = true;
            Time.timeScale = 1f;

            Input = new InputTestFixture();
            Input.Setup();
            Keys = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            Scene game = SceneManager.GetSceneByName(GameScene);
            if (game.isLoaded)
            {
                SceneManager.SetActiveScene(SceneManager.CreateScene("PlayModeTests_Empty"));
                yield return SceneManager.UnloadSceneAsync(game);
            }

            Input.TearDown();
            NativeLeakDetection.Mode = _oldLeakMode;
            Application.runInBackground = _oldRunInBackground;
            Time.timeScale = 1f;
        }

        /// <summary>Oyun sahnesini tek başına açar, bileşenlerini bulur ve oyuncu gibi giriş yazısını geçer.</summary>
        protected IEnumerator LoadGame()
        {
            SceneManager.LoadScene(GameScene);
            yield return null;
            yield return null;
            FindGameObjects();
            if (Hud.ScreenStack.TryPeek(out GameScreen top) && top == GameScreen.Intro)
            {
                Hud.HandleBackOrPause();
                yield return null; // duraklatma karenin sonunda kalkar
            }
        }

        protected void FindGameObjects()
        {
            Hud = Object.FindAnyObjectByType<StarMapAndHudController>();
            Ship = Object.FindAnyObjectByType<ShipController>();
            Wagons = Object.FindAnyObjectByType<ShipChainController>();
            Defense = Object.FindAnyObjectByType<CorridorDefenseController>();
            Station = Object.FindAnyObjectByType<StationScreenController>();
            Assert.That(Hud != null, "Sahnede StarMapAndHudController yok.");
            Assert.That(Ship != null, "Sahnede ShipController yok.");
            Assert.That(Wagons != null, "Sahnede ShipChainController yok.");
            Assert.That(Defense != null, "Sahnede CorridorDefenseController yok.");
            Assert.That(Station != null, "Sahnede StationScreenController yok.");
            Chain = Wagons.Chain;
        }

        /// <summary>
        /// Alpha Dock'tan Ceres Outpost'a kalkar. Bu etap kısa olduğu için rastgele enkaz çıkmaz.
        /// </summary>
        /// <param name="threats"><c>false</c> ise asteroit ve korsan gelmez; sonuç şansa bağlı kalmaz.</param>
        protected void Depart(bool threats)
        {
            Assert.That(Hud.Map.TryFindEdge(AlphaDock, CeresOutpost, RouteEdgeKind.Safe, out RouteEdge edge), Is.True);
            Hud.History.Do(new AddStopCommand(Hud.Plan, edge.EdgeId));
            Hud.DepartStation();
            if (Hud.Plan.IsDocked)
            {
                // Yakıt uyarısı çıktıysa oyuncu gibi ikinci kez gaz verilir
                Hud.DepartStation();
            }

            Assert.That(Hud.IsVoyageActive, Is.True, "Sefer başlamadı.");
            if (!threats)
            {
                Defense.SetSheltered(true);
            }
        }

        /// <summary>Bağlı vagonların kimlikleri, baştan sona.</summary>
        protected int[] AttachedIds()
        {
            var ids = new int[Chain.AttachedCount];
            int i = 0;
            for (DLNode<ShipModuleState> n = Chain.Attached.Head; n != null; n = n.Next)
            {
                ids[i++] = n.Value.ModuleId;
            }

            return ids;
        }

        /// <summary>Bağlı zincirin iki yönlü bağlarını, sırasını, aralıklarını ve görsellerini denetler.</summary>
        protected void AssertTrainIsWhole(string moment)
        {
            Assert.That(Chain.Hull.Value.Kind, Is.EqualTo(ModuleKind.Hull), moment + ": başta kokpit olmalı.");
            Assert.That(Chain.Hull.Prev, Is.Null, moment + ": kokpitin önünde vagon olamaz.");
            Assert.That(Chain.Attached.Tail.Next, Is.Null, moment + ": son vagonun arkası boş olmalı.");

            int count = 1;
            for (DLNode<ShipModuleState> n = Chain.Hull.Next; n != null; n = n.Next)
            {
                count++;
                string wagon = moment + ": vagon #" + n.Value.ModuleId;
                Assert.That(n.Prev.Next, Is.SameAs(n), wagon + " çift yönlü bağlı değil.");

                float dx = n.Prev.Value.Position.X - n.Value.Position.X;
                float dz = n.Prev.Value.Position.Z - n.Value.Position.Z;
                Assert.That(dx, Is.GreaterThan(0f), wagon + " öndekinin arkasında değil.");
                Assert.That(Mathf.Sqrt((dx * dx) + (dz * dz)), Is.EqualTo(n.Value.Spacing).Within(0.05f), wagon + " aralığı yanlış.");

                ModuleView view = Wagons.GetView(n.Value.ModuleId);
                Assert.That(view != null && view.gameObject.activeInHierarchy, wagon + " sahnede görünmüyor.");
                if (n.Prev != Chain.Hull)
                {
                    float ahead = Wagons.GetView(n.Prev.Value.ModuleId).transform.position.x;
                    Assert.That(view.transform.position.x, Is.LessThan(ahead), wagon + " modeli yanlış sırada.");
                }
            }

            Assert.That(count, Is.EqualTo(Chain.AttachedCount), moment + ": vagon sayısı tutmuyor.");
        }

        protected static IEnumerator WaitSteps(int fixedSteps)
        {
            for (int i = 0; i < fixedSteps; i++)
            {
                yield return FixedStep;
            }
        }
    }
}
