using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="UIScreenStack{TScreen}"/> birim testleri:
    /// Push/Pop/Peek/Clear, geri tuşu akışı, event sıralaması ve Zero-GC doğrulaması.
    /// </summary>
    public class UIScreenStackTests
    {
        private enum MenuScreen
        {
            MainHud = 0,
            StarMap = 1,
            StationDock = 2,
            Market = 3,
            Pause = 4,
        }

        [Test]
        public void PushPopPeek_BackReturnsToPreviousScreen_AndFiresEvents()
        {
            var stack = new UIScreenStack<MenuScreen>(8);
            MenuScreen lastTop = default;
            int pushed = 0;
            int popped = 0;

            stack.ScreenPushed += _ => pushed++;
            stack.ScreenPopped += _ => popped++;
            stack.TopScreenChanged += s => lastTop = s;

            Assert.That(stack.IsEmpty, Is.True);
            Assert.That(stack.CanGoBack, Is.False);
            Assert.Throws<InvalidOperationException>(() => stack.Pop());
            Assert.Throws<InvalidOperationException>(() => stack.Peek());
            Assert.That(stack.TryPop(out _), Is.False);
            Assert.That(stack.TryPeek(out _), Is.False);

            stack.Push(MenuScreen.MainHud);
            Assert.That(stack.CanGoBack, Is.False);
            Assert.That(stack.Peek(), Is.EqualTo(MenuScreen.MainHud));
            Assert.That(lastTop, Is.EqualTo(MenuScreen.MainHud));

            stack.Push(MenuScreen.StarMap);
            stack.Push(MenuScreen.Pause);
            Assert.That(stack.Count, Is.EqualTo(3));
            Assert.That(stack.CanGoBack, Is.True);
            Assert.That(lastTop, Is.EqualTo(MenuScreen.Pause));

            // Geri (Back) -> StarMap
            Assert.That(stack.Pop(), Is.EqualTo(MenuScreen.Pause));
            Assert.That(stack.Peek(), Is.EqualTo(MenuScreen.StarMap));
            Assert.That(lastTop, Is.EqualTo(MenuScreen.StarMap));

            // Geri (Back) -> MainHud
            Assert.That(stack.TryPop(out MenuScreen closed), Is.True);
            Assert.That(closed, Is.EqualTo(MenuScreen.StarMap));
            Assert.That(lastTop, Is.EqualTo(MenuScreen.MainHud));
            Assert.That(pushed, Is.EqualTo(3));
            Assert.That(popped, Is.EqualTo(2));

            stack.Clear();
            Assert.That(stack.IsEmpty, Is.True);
        }

        [Test]
        public void PushPopPeek_WithinCapacity_AllocatesZeroGCMemory()
        {
            var stack = new UIScreenStack<MenuScreen>(8);

            TestDelegate cycle = () =>
            {
                stack.Push(MenuScreen.MainHud);
                stack.Push(MenuScreen.StarMap);
                stack.Push(MenuScreen.Market);
                stack.TryPeek(out _);
                stack.TryPop(out _);
                stack.TryPop(out _);
                stack.TryPop(out _);
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }
    }
}
