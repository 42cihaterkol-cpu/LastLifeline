using NUnit.Framework;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Haritadaki HAT AL düğmesinin yazısı, iki tıklamalı onayı ve haritada görünen
    /// hatlar. Harita 6 istasyonlu halkadır; 3, 4 ve 5 kilitli başlar.
    /// </summary>
    public sealed class TrackMapPanelTests
    {
        private TrackNetwork _tracks;
        private TrackMapPanel _panel;
        private CreditWallet _wallet;

        [SetUp]
        public void SetUp()
        {
            var nodes = new StarNode[StationContracts.StationCount];
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i] = new StarNode(i + 1, "S" + (i + 1), i * 3f, i % 2);
            }

            StarMap map = StarMap.CreateRing(nodes, 22f, 2.3f);
            _tracks = new TrackNetwork(map, new[] { false, false, true, true, true, false }, 1);
            _panel = new TrackMapPanel(EconomyRules.Default);
            _wallet = new CreditWallet(5000);
        }

        [Test]
        public void Label_ShowsTheNextPrice_AfterEveryPurchase()
        {
            Assert.That(_panel.LabelOf(3, _tracks), Is.EqualTo("HAT AL: 400 kr"));
            _tracks.TryBuy(3, true, _wallet);
            Assert.That(_panel.LabelOf(5, _tracks), Is.EqualTo("HAT AL: 700 kr"));
            _tracks.TryBuy(5, true, _wallet);
            Assert.That(_panel.LabelOf(4, _tracks), Is.EqualTo("HAT AL: 1000 kr"));
            _tracks.Arrive(5);
            _tracks.TryBuy(4, true, _wallet);
            Assert.That(_panel.LabelOf(4, _tracks), Is.EqualTo("HAT AL: 1000 kr"), "Üçüncüden sonra ücret aynı kalmalı.");
        }

        [Test]
        public void Purchase_NeedsASecondPressInTime()
        {
            Assert.That(_panel.Press(3, 10f), Is.False);
            Assert.That(_panel.LabelOf(3, _tracks), Is.EqualTo("ONAYLA: 400 kr"));
            Assert.That(_panel.LabelOf(5, _tracks), Is.EqualTo("HAT AL: 400 kr"));
            Assert.That(_panel.Press(3, 11f), Is.True);
            Assert.That(_panel.LabelOf(3, _tracks), Is.EqualTo("HAT AL: 400 kr"));
        }

        [Test]
        public void LatePress_OrAnotherStation_StartsOver()
        {
            _panel.Press(3, 10f);
            Assert.That(_panel.Press(3, 10f + ConfirmTimer.Seconds + 0.1f), Is.False, "Süresi dolan onay geçmemeli.");
            Assert.That(_panel.Press(5, 15f), Is.False);
            Assert.That(_panel.Press(3, 15.5f), Is.False);
            Assert.That(_panel.Press(3, 16f), Is.True);
        }

        [Test]
        public void Confirmation_IsForgotten_WhenItExpiresOrTheMapCloses()
        {
            _panel.Press(3, 10f);
            _panel.Tick(12f);
            Assert.That(_panel.LabelOf(3, _tracks), Does.StartWith("ONAYLA"));
            _panel.Tick(10f + ConfirmTimer.Seconds + 0.1f);
            Assert.That(_panel.LabelOf(3, _tracks), Does.StartWith("HAT AL"));

            _panel.Press(3, 20f);
            _panel.Reset();
            Assert.That(_panel.Press(3, 20.5f), Is.False);
        }

        [Test]
        public void Hint_TellsWhyTheStationIsLocked()
        {
            Assert.That(TrackMapPanel.HintOf(_tracks.Check(3, true, 400)), Does.EndWith("HAT AL düğmesine iki kez bas."));
            Assert.That(TrackMapPanel.HintOf(_tracks.Check(3, true, 399)), Does.EndWith("kredin yetmiyor."));
            Assert.That(TrackMapPanel.HintOf(_tracks.Check(4, true, 5000)), Does.EndWith("sonra hattını al."));
        }

        [Test]
        public void MapLines_AppearOnlyWhenTheTrackIsBought()
        {
            Assert.That(_tracks.HasLine(1, 2), Is.True);
            Assert.That(_tracks.HasLine(2, 3), Is.False);
            Assert.That(_tracks.HasLine(3, 4), Is.False);

            _tracks.TryBuy(3, true, _wallet);
            Assert.That(_tracks.HasLine(2, 3), Is.True);
            Assert.That(_tracks.HasLine(3, 2), Is.True);
            Assert.That(_tracks.HasLine(3, 4), Is.False);

            // İki ucu da keşfedilmemiş hat kullanılamaz, bu yüzden görünmez
            _tracks.TryBuy(5, true, _wallet);
            _tracks.Arrive(5);
            _tracks.TryBuy(4, true, _wallet);
            Assert.That(_tracks.HasLine(4, 5), Is.True);
            Assert.That(_tracks.HasLine(3, 4), Is.False);
            _tracks.Arrive(4);
            Assert.That(_tracks.HasLine(3, 4), Is.True);
        }
    }
}
