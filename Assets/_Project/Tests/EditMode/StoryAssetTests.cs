using NUnit.Framework;
using UnityEditor;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Hikâye asset'i oyuna bağlı mı ve metinler onaylanan yazıyla birebir aynı mı.
    /// </summary>
    public class StoryAssetTests
    {
        private const string RulesPath = "Assets/_Project/Data/GameRules.asset";
        private const string StoryPath = "Assets/_Project/Data/Story.asset";

        private static StoryDefinition Load()
        {
            StoryDefinition story = AssetDatabase.LoadAssetAtPath<StoryDefinition>(StoryPath);
            Assert.That(story != null, Is.True, StoryPath + " bulunamadı");
            return story;
        }

        [Test]
        public void GameRules_ReferenceTheStory()
        {
            GameRulesDefinition rules = AssetDatabase.LoadAssetAtPath<GameRulesDefinition>(RulesPath);
            Assert.That(rules.Story == Load(), Is.True, "GameRules içindeki hikâye bağlantısı boş veya yanlış.");
        }

        [Test]
        public void IntroAndVictory_AreWordForWord()
        {
            StoryDefinition story = Load();
            Assert.That(story.IntroText, Is.EqualTo(
                "Büyük Güneş Patlaması hatları yaktı; istasyonlar birer birer sustu. Sen Kaptan Deniz Aral'sın, gemin Turna hâlâ uçabilen son yük gemilerinden. Kardeşin Ege yardım taşırken kayboldu; geriye zamanı birkaç saniye geri saran bir kara kutu kaldı. Hatları yeniden bağla ve onun izini sür."));
            Assert.That(story.VictoryText, Is.EqualTo(
                "Altı istasyon yeniden konuşuyor. Telgrafta zayıf bir ses: \"Deniz? Ben Ege.\""));
        }

        [Test]
        public void WreckLogs_AreWordForWord_AndInOrder()
        {
            StoryDefinition story = Load();
            string[] expected =
            {
                "Ege, kayıt 1: Helios'ta ilaç bitiyor. Bekleyemem, yola çıkıyorum.",
                "Kayıt 2: Korsanlar rotaları önceden biliyor. Birisi onlara haber veriyor.",
                "Kayıt 3: Konsorsiyum hatların kapalı kalmasını istiyor. Fiyatlar böyle yükseliyor.",
                "Kayıt 4: Peşimdeler. Kara kutuyu bırakıyorum, Deniz bulursa anlar.",
                "Kayıt 5: Kepler'in ötesinde sinyalsiz bir liman var. Hatlar açılınca gel.",
            };
            Assert.That(story.WreckLogCount, Is.EqualTo(expected.Length));
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.That(story.WreckLog(i), Is.EqualTo(expected[i]));
            }
        }

        [Test]
        public void EveryWreckKind_HasItsOwnSentence_WordForWord()
        {
            StoryDefinition story = Load();
            Assert.That(story.NoteFor(DerelictRevealOutcome.SurvivingPassengers), Is.EqualTo("Kurtarılan yolculardan biri: 'Bu notu size vermemi istediler.'"));
            Assert.That(story.NoteFor(DerelictRevealOutcome.IntactBioCargo), Is.EqualTo("Biyolojik kapsüllerin üstüne yapıştırılmış bir not bulundu."));
            Assert.That(story.NoteFor(DerelictRevealOutcome.SpoiledBioCargo), Is.EqualTo("Bozulan kapsüllerin arasında ıslanmış bir not var."));
            Assert.That(story.NoteFor(DerelictRevealOutcome.SparePartsFreight), Is.EqualTo("Parça sandığının kapağına bir not sıkıştırılmış."));
            Assert.That(story.NoteFor(DerelictRevealOutcome.None), Is.EqualTo("Vagon boştu; duvarında yalnızca bir not asılıydı."));
            Assert.That(story.NoteFor((DerelictRevealOutcome)99), Is.EqualTo("Yüklerin arasında bir not bulundu."));
        }

        [Test]
        public void NoteScreen_ShowsSourceAndLog_InOrder()
        {
            StoryDefinition story = Load();
            var log = new StoryLog(story.WreckLogCount);
            var screen = new StoryNoteScreen(new MenuWindow(), story, log);
            Assert.That(screen.NoteText, Is.Empty);
            Assert.That(screen.LogText, Is.Empty);

            log.Deliver(DerelictRevealOutcome.IntactBioCargo);
            log.Deliver(DerelictRevealOutcome.None);
            Assert.That(screen.NoteText, Is.EqualTo(story.NoteFor(DerelictRevealOutcome.IntactBioCargo)));
            Assert.That(screen.LogText, Is.EqualTo(story.WreckLog(0)));
            log.Close();
            Assert.That(screen.NoteText, Is.EqualTo(story.NoteFor(DerelictRevealOutcome.None)));
            Assert.That(screen.LogText, Is.EqualTo(story.WreckLog(1)));
        }

        [Test]
        public void Mission_AsksForAsManyWrecks_AsThereAreLogs()
        {
            GameRulesDefinition rules = AssetDatabase.LoadAssetAtPath<GameRulesDefinition>(RulesPath);
            Assert.That(rules.GoalWrecks, Is.EqualTo(Load().WreckLogCount));
        }
    }
}
