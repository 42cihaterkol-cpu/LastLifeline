using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Oyunun hikâye metinleri: giriş yazısı, enkaz kayıtları, kaydın nereden çıktığını anlatan cümleler ve zafer cümlesi.
    /// Hangi kaydın sırada olduğu burada değil <see cref="StoryLog"/> içinde tutulur. Katman: <c>Game.Runtime</c>.
    /// Çalışma zamanında yalnızca okunur. O(1), 0 GC.
    /// </summary>
    [CreateAssetMenu(fileName = "Story", menuName = "Last Lifeline/Story")]
    public sealed class StoryDefinition : ScriptableObject
    {
        [Tooltip("Yeni oyunda bir kez çıkan giriş yazısı.")]
        [SerializeField, TextArea(4, 8)] private string introText = string.Empty;

        [Header("Enkaz Kayıtları")]
        [Tooltip("İstasyona ulaştırılan her enkazda sıradaki kayıt okunur; bitince tekrar etmez.")]
        [SerializeField, TextArea(2, 3)] private string[] wreckLogs = System.Array.Empty<string>();

        [Header("Kaydın üstündeki cümle (enkazın içeriğine göre)")]
        [Tooltip("Aşağıdakilere uymayan yük enkazı. Oyunda şu an böyle bir içerik çıkmaz.")]
        [SerializeField, TextArea(1, 2)] private string freightNote = string.Empty;
        [SerializeField, TextArea(1, 2)] private string passengerNote = string.Empty;
        [SerializeField, TextArea(1, 2)] private string intactBioNote = string.Empty;
        [SerializeField, TextArea(1, 2)] private string spoiledBioNote = string.Empty;
        [SerializeField, TextArea(1, 2)] private string sparePartsNote = string.Empty;
        [SerializeField, TextArea(1, 2)] private string emptyWagonNote = string.Empty;

        [Header("Zafer")]
        [SerializeField, TextArea(2, 3)] private string victoryText = string.Empty;

        public string IntroText => introText;
        public int WreckLogCount => wreckLogs.Length;
        public string VictoryText => victoryText;

        /// <summary>Kaydın yazısı; <paramref name="index"/> 0'dan başlar. O(1), 0 GC.</summary>
        public string WreckLog(int index) => wreckLogs[index];

        /// <summary>Kaydın nereden çıktığını anlatan cümle. O(1), 0 GC.</summary>
        public string NoteFor(DerelictRevealOutcome source) => source switch
        {
            DerelictRevealOutcome.SurvivingPassengers => passengerNote,
            DerelictRevealOutcome.IntactBioCargo => intactBioNote,
            DerelictRevealOutcome.SpoiledBioCargo => spoiledBioNote,
            DerelictRevealOutcome.SparePartsFreight => sparePartsNote,
            DerelictRevealOutcome.None => emptyWagonNote,
            _ => freightNote,
        };
    }
}
