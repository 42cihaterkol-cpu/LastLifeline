using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Rota ekranının yerleşimi: her ekran oranında düğmeler, bilgi kutusu ve istasyonlar
    /// birbirine binmez; kredi yalnızca bu ekranda gizlidir; bilgi kutusundaki mesaj sırası.
    /// </summary>
    public sealed class RouteMapLayoutTests
    {
        private const float Elevation = 38f;
        private const float Distance = 40f;

        private static readonly string[] Stations =
        {
            "AlphaDock", "CeresOutpost", "HeliosBioLab", "KeplerRefinery", "VegaColony", "TitanRelay",
        };

        private static Rect[] Boxes(in RouteMapLayout layout)
        {
            var boxes = new Rect[RouteMapLayout.LeftCount + RouteMapLayout.RightCount + RouteMapLayout.SmallCount + 1];
            int n = 0;
            for (int i = 0; i < RouteMapLayout.LeftCount; i++) boxes[n++] = layout.Left(i);
            for (int i = 0; i < RouteMapLayout.RightCount; i++) boxes[n++] = layout.Right(i);
            for (int i = 0; i < RouteMapLayout.SmallCount; i++) boxes[n++] = layout.Small(i);
            boxes[n] = layout.Info;
            return boxes;
        }

        private static bool Touch(Rect a, Rect b) => a.x < b.xMax && b.x < a.xMax && a.y < b.yMax && b.y < a.yMax;

        /// <summary>Harita kamerasının gördüğü yer, çizim biriminde (RouteMapView ile aynı kamera).</summary>
        private static Vector2 Project(in RouteMapLayout layout, float x, float height, float depth)
        {
            float sin = MathF.Sin(Elevation * MathF.PI / 180f);
            float cos = MathF.Cos(Elevation * MathF.PI / 180f);
            float up = (height * cos) + (depth * sin) - 1f;
            float forward = Distance + (depth * cos) - (height * sin);
            float pixels = layout.Height * 0.5f / RouteMapView.HalfHeight(layout.Width / layout.Height) * Distance / forward;
            return new Vector2((layout.Width * 0.5f) + (x * pixels), (layout.Height * 0.5f) - (up * pixels));
        }

        [TestCase(1920f, 1080f)]
        [TestCase(2560f, 1440f)]
        [TestCase(1280f, 720f)]
        [TestCase(1920f, 1200f)]
        [TestCase(1280f, 1024f)]
        [TestCase(1024f, 768f)]
        [TestCase(2560f, 1080f)]
        [TestCase(3840f, 1080f)]
        public void NothingOverlaps_AndEverythingStaysOnScreen(float width, float height)
        {
            var layout = new RouteMapLayout(width, height);
            Rect[] boxes = Boxes(in layout);
            for (int i = 0; i < boxes.Length; i++)
            {
                Rect box = boxes[i];
                Assert.That(box.x >= 0f && box.y >= 0f && box.xMax <= layout.Width && box.yMax <= layout.Height, Is.True, "Ekran dışında: " + i);
                for (int j = i + 1; j < boxes.Length; j++)
                {
                    Assert.That(Touch(box, boxes[j]), Is.False, "Üst üste: " + i + " ve " + j);
                }
            }

            foreach (string name in Stations)
            {
                var asset = AssetDatabase.LoadAssetAtPath<StationDefinition>("Assets/_Project/Data/Stations/Station_" + name + ".asset");
                Assert.That(asset != null, Is.True, name + " bulunamadı");
                Vector2 icon = Project(in layout, asset.MapPosition.x, 0.9f, asset.MapPosition.y);

                // İkon ve altındaki iki satır yazı; yazı yanlara taşarsa panel onu LabelLeft/LabelRight arasında tutar
                float reach = layout.Height * 0.065f;
                float half = 116f;
                float label = Mathf.Clamp(icon.x, layout.LabelLeft + half, layout.LabelRight - half);
                Vector2 text = Project(in layout, asset.MapPosition.x, 0.9f, asset.MapPosition.y) + new Vector2(0f, 1.45f * layout.Height * 0.5f / 9.6f);
                for (int i = 0; i < boxes.Length; i++)
                {
                    Assert.That(Touch(new Rect(icon.x - reach, icon.y - reach, reach * 2f, reach * 2f), boxes[i]), Is.False, name + " ikonu, kutu " + i);
                    Assert.That(Touch(new Rect(label - half, text.y - 15f, half * 2f, 57f), boxes[i]), Is.False, name + " yazısı, kutu " + i);
                }

                Assert.That(MathF.Abs(label - icon.x), Is.LessThan(40f), name + " yazısı ikonundan kopmamalı.");
            }
        }

        [TestCase(1920f, 1080f)]
        [TestCase(1280f, 1024f)]
        public void RightButtons_MirrorTheLeftOnes_InTheMiddle(float width, float height)
        {
            var layout = new RouteMapLayout(width, height);
            for (int i = 0; i < RouteMapLayout.RightCount; i++)
            {
                Rect left = layout.Left(i);
                Rect right = layout.Right(i);
                Assert.That(right.width, Is.EqualTo(left.width).Within(0.01f));
                Assert.That(right.height, Is.EqualTo(left.height).Within(0.01f));
                Assert.That(layout.Width - right.xMax, Is.EqualTo(left.x).Within(0.01f));
            }

            float middle = (layout.Right(0).y + layout.Right(RouteMapLayout.RightCount - 1).yMax) * 0.5f;
            Assert.That(middle, Is.EqualTo(layout.Height * 0.5f).Within(0.01f));
        }

        /// <summary>Onay düğmesi yoktur; onun büyük yerinde öneri düğmesi durur, altında yalnızca "Rotayı Temizle" kalır.</summary>
        [Test]
        public void SuggestButton_TakesTheConfirmPlace()
        {
            Assert.That(Enum.GetNames(typeof(RouteMapAction)), Has.None.EqualTo("Confirm"));
            Assert.That(RouteMapLayout.SmallCount, Is.EqualTo(1));
            var layout = new RouteMapLayout(1920f, 1080f);
            Rect main = layout.Left(RouteMapLayout.LeftCount - 1);
            Assert.That(main.width, Is.EqualTo(layout.Left(0).width).Within(0.01f));
            Assert.That(main.height, Is.EqualTo(layout.Left(0).height).Within(0.01f));
            Assert.That(layout.Small(0).height, Is.LessThan(main.height * 0.6f));
        }

        [Test]
        public void EachChoice_HasItsOwnName()
        {
            Assert.That(RouteMapPanel.ChoiceName(RouteChoice.Safe), Is.EqualTo("GÜVENLİ ROTA"));
            Assert.That(RouteMapPanel.ChoiceName(RouteChoice.Shortcut), Is.EqualTo("KESTİRME ROTA"));
            Assert.That(RouteMapPanel.ChoiceName(RouteChoice.Suggested), Is.EqualTo("ÖNERİLEN ROTA"));
        }

        /// <summary>Yazı tam ortadadır ve hiçbir düğmenin üstüne gelmez.</summary>
        [TestCase(1920f, 1080f)]
        [TestCase(1280f, 1024f)]
        [TestCase(1024f, 768f)]
        public void ChoiceNotice_IsCentered_AndCoversNoButton(float width, float height)
        {
            var layout = new RouteMapLayout(width, height);
            Rect notice = layout.Notice;
            Assert.That(notice.x + (notice.width * 0.5f), Is.EqualTo(layout.Width * 0.5f).Within(0.01f));
            Assert.That(notice.y + (notice.height * 0.5f), Is.EqualTo(layout.Height * 0.5f).Within(0.01f));
            foreach (Rect box in Boxes(in layout))
            {
                Assert.That(Touch(notice, box), Is.False);
            }
        }

        [Test]
        public void StationButtons_KeepOneOrderOnEveryScreen()
        {
            Assert.That(StationRail.TabCount, Is.EqualTo(RouteMapLayout.RightCount));
            Assert.That(StationRail.Title(StationRail.TabAt(0)), Is.EqualTo("ROTA"));
            Assert.That(StationRail.Title(StationRail.TabAt(1)), Is.EqualTo("PAZAR"));
            Assert.That(StationRail.Title(StationRail.TabAt(2)), Is.EqualTo("VAGON BAKIM"));
        }

        [Test]
        public void Credits_AreHiddenOnlyOnTheRouteScreen()
        {
            foreach (GameScreen screen in (GameScreen[])Enum.GetValues(typeof(GameScreen)))
            {
                Assert.That(FlightHudScreen.IsCreditShownOn(screen), Is.EqualTo(screen != GameScreen.StarMapEditor), screen.ToString());
            }
        }

        [Test]
        public void Message_ShowsTheMostUrgentText()
        {
            var state = new RouteMapState { Notice = "haber", RepairMessage = "tamir" };
            Assert.That(RouteMapPanel.PickMessage(in state, "onay", "seçim", out _), Is.EqualTo("seçim"));
            Assert.That(RouteMapPanel.PickMessage(in state, "onay", string.Empty, out _), Is.EqualTo("haber"));
            state.Notice = null;
            Assert.That(RouteMapPanel.PickMessage(in state, "onay", string.Empty, out _), Is.EqualTo("tamir"));
            state.IsConfirmed = true;
            Assert.That(RouteMapPanel.PickMessage(in state, "onay", "seçim", out _), Is.EqualTo("onay"));
            state.IsWarning = true;
            state.Notice = "uyarı";
            Assert.That(RouteMapPanel.PickMessage(in state, "onay", "seçim", out _), Is.EqualTo("uyarı"));
        }
    }
}
