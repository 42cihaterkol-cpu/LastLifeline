using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.PlayMode
{
    /// <summary>Oyunun başı (kokpit, taret, yük vagonu), tıkanan oyuncuya istasyon yardımı ve ses ayarı.</summary>
    public sealed class StartTrainPlayTests : SectorFlightFixture
    {
        [UnityTest]
        public IEnumerator Game_StartsWithCockpitTurretAndFreight_LoadedForCeres()
        {
            yield return LoadGame();
            Assert.That(Chain.AttachedCount, Is.EqualTo(3));
            DLNode<ShipModuleState> turret = Chain.Hull.Next;
            DLNode<ShipModuleState> freight = turret.Next;
            Assert.That(turret.Value.Kind, Is.EqualTo(ModuleKind.Turret));
            Assert.That(freight.Value.Kind, Is.EqualTo(ModuleKind.Freight));
            Assert.That(freight.Value.HasPayload, Is.True, "İlk sefer boş geçmemeli.");
            Assert.That(freight.Value.CargoDestinationId, Is.EqualTo(StationContracts.CeresOutpost));
            Assert.That(Hud.Credits, Is.EqualTo(Hud.Rules.StartingCredits));
            Assert.That(Hud.PayPercent, Is.EqualTo(Hud.Economy.StartPayPercent));
        }

        [UnityTest]
        public IEnumerator BrokePlayer_WhoLostTheFreightWagon_GetsANewOneAtTheStation()
        {
            yield return LoadGame();
            Hud.Wallet.TrySpend(Hud.Credits);
            Depart(threats: false);
            yield return WaitSteps(5);
            Chain.ApplyDamage(Chain.Attached.Tail, 100000f, default);
            Assert.That(Chain.AttachedCount, Is.EqualTo(2));

            // Uzun yol beklenmez: tren etabın sonuna alınır, varış oyunun kendi akışıyla olur
            Hud.RestoreVoyage(100000f, Ship.CurrentState.CorridorDistance);
            Input.Press(Keys.dKey);
            float deadline = Time.time + 5f;
            while (Hud.IsVoyageActive && Time.time < deadline)
            {
                yield return null;
            }

            Input.Release(Keys.dKey);
            Assert.That(Hud.Plan.IsDocked, Is.True, "Tren istasyona yanaşamadı.");
            Assert.That(Chain.AttachedCount, Is.EqualTo(3));
            Assert.That(Chain.Attached.Tail.Value.Kind, Is.EqualTo(ModuleKind.Freight));
            Assert.That(Chain.Attached.Tail.Value.IsOperational, Is.True);
            Assert.That(Hud.Credits, Is.EqualTo(0), "Yardım bedava olmalı.");
            yield return WaitSteps(5);
            yield return null;
            AssertTrainIsWhole("Yardım sonrası");
        }

        [UnityTest]
        public IEnumerator Volume_IsKept_WhenTheGameIsOpenedAgain()
        {
            bool hadVolume = PlayerPrefs.HasKey(AudioFeedback.VolumeKey);
            int oldVolume = PlayerPrefs.GetInt(AudioFeedback.VolumeKey, 0);
            int oldMuted = PlayerPrefs.GetInt(AudioFeedback.MutedKey, 0);
            float oldListener = AudioListener.volume;
            try
            {
                PlayerPrefs.SetInt(AudioFeedback.VolumeKey, 100);
                PlayerPrefs.SetInt(AudioFeedback.MutedKey, 0);
                yield return LoadGame();
                AudioFeedback audio = AudioFeedback.Current;
                Assert.That(AudioListener.volume, Is.EqualTo(1f));
                audio.Volume.Lower();
                audio.Volume.Lower();
                audio.ApplyVolume();
                audio.SaveVolume();
                float lowered = audio.Volume.Output;
                Assert.That(AudioListener.volume, Is.EqualTo(lowered));
                Assert.That(lowered, Is.LessThan(1f));

                yield return LoadGame();
                Assert.That(AudioFeedback.Current, Is.Not.SameAs(audio));
                Assert.That(AudioFeedback.Current.Volume.Output, Is.EqualTo(lowered));
                Assert.That(AudioListener.volume, Is.EqualTo(lowered));
            }
            finally
            {
                if (hadVolume)
                {
                    PlayerPrefs.SetInt(AudioFeedback.VolumeKey, oldVolume);
                    PlayerPrefs.SetInt(AudioFeedback.MutedKey, oldMuted);
                }
                else
                {
                    PlayerPrefs.DeleteKey(AudioFeedback.VolumeKey);
                    PlayerPrefs.DeleteKey(AudioFeedback.MutedKey);
                }

                AudioListener.volume = oldListener;
            }
        }

        [UnityTest]
        public IEnumerator FarEvents_AreQuieterThanNearOnes_AndDoNotAllocate()
        {
            yield return LoadGame();
            AudioFeedback audio = AudioFeedback.Current;
            audio.SetMuted(false); // oyuncunun kayıtlı ayarı testi etkilemesin
            FlightVector2 here = Chain.Hull.Value.Position;
            var far = new FlightVector2(here.X + 500f, here.Z);

            audio.PlayAt(SfxKind.Explosion, far);
            float quiet = VolumeOf(audio, "Sfx_Explosion");
            audio.PlayAt(SfxKind.Explosion, here);
            float loud = VolumeOf(audio, "Sfx_Explosion");
            Assert.That(quiet, Is.GreaterThan(0f), "Uzaktaki olay kısık da olsa duyulmalı.");
            Assert.That(loud, Is.GreaterThan(quiet * 3f));

            Assert.That(() => audio.PlayAt(SfxKind.Impact, far), Is.Not.AllocatingGCMemory());
        }

        /// <summary>Bu sesi taşıyan kaynakların en yükseği.</summary>
        private static float VolumeOf(AudioFeedback audio, string clip)
        {
            float volume = 0f;
            foreach (AudioSource source in audio.GetComponents<AudioSource>())
            {
                if (source.clip != null && source.clip.name == clip)
                {
                    volume = Mathf.Max(volume, source.volume);
                }
            }

            return volume;
        }
    }
}
