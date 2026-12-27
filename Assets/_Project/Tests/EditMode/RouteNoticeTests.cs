using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Rota seçilince çıkan "ROTA SEÇİLDİ" yazısı.</summary>
    public class RouteNoticeTests
    {
        [Test]
        public void Notice_AppearsAtOnce_FadesAndGoesAway()
        {
            var notice = new RouteNotice(1.4f);
            Assert.That(notice.AlphaAt(0f), Is.EqualTo(0f), "Seçim yokken yazı olmaz.");
            notice.Show(RouteChoice.Safe, 10f);
            Assert.That(notice.AlphaAt(10f), Is.EqualTo(1f));
            Assert.That(notice.AlphaAt(10.9f), Is.EqualTo(1f));
            Assert.That(notice.AlphaAt(11.2f), Is.InRange(0.3f, 0.7f));
            Assert.That(notice.AlphaAt(11.41f), Is.EqualTo(0f));
        }

        [Test]
        public void NewChoice_ReplacesTheOldOne_AndStartsOver()
        {
            var notice = new RouteNotice(1.4f);
            notice.Show(RouteChoice.Safe, 10f);
            notice.Show(RouteChoice.Shortcut, 11.3f);
            Assert.That(notice.Choice, Is.EqualTo(RouteChoice.Shortcut));
            Assert.That(notice.AlphaAt(11.5f), Is.EqualTo(1f));
            notice.Hide();
            Assert.That(notice.AlphaAt(11.5f), Is.EqualTo(0f));
        }

        [Test]
        public void ZeroSeconds_TurnsItOff_AndNothingAllocates()
        {
            var off = new RouteNotice(0f);
            off.Show(RouteChoice.Safe, 5f);
            Assert.That(off.AlphaAt(5f), Is.EqualTo(0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RouteNotice(-1f));

            var notice = new RouteNotice(1f);
            float sum = 0f;
            Assert.That(() =>
            {
                notice.Show(RouteChoice.Suggested, 1f);
                sum += notice.AlphaAt(1.5f);
                notice.Hide();
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
