using System.Globalization;
using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>
    /// Seferde sağ altta duran Görevler paneli: her görevin adı, ilerlemesi ve bitince işaretlenen kutusu. Kuralı
    /// <see cref="VictoryRules"/> bilir; burası yalnızca yazar ve çizer. Katman: <c>Game.Runtime</c>.
    /// <para>Yazılar <see cref="Refresh"/> içinde, yalnızca değişen görev için kurulur; çizim O(görev), 0 GC.</para>
    /// </summary>
    public sealed class MissionPanel
    {
        private const float BoxSize = 14f;
        private const float RowHeight = 21f;
        private const float ProgressWidth = 92f;
        private const float RowsTop = 33f;

        /// <summary>Başlığın ve bütün görev satırlarının yüksekliği; panele sığmalıdır.</summary>
        public const float ContentHeight = RowsTop + (VictoryRules.MissionCount * RowHeight);

        // Binlik ayırıcı bilgisayarın diline göre değişmesin
        private static readonly NumberFormatInfo Thousands = new NumberFormatInfo
        {
            NumberGroupSeparator = ".", NumberDecimalDigits = 0,
        };

        // Kutudaki onay işaretinin noktaları (kutunun sol üstünden)
        private static readonly Vector2[] Tick =
        {
            new Vector2(2f, 6f), new Vector2(3f, 7f), new Vector2(4f, 8f), new Vector2(5f, 7f), new Vector2(6f, 6f),
            new Vector2(7f, 5f), new Vector2(8f, 4f), new Vector2(9f, 3f),
        };

        private readonly string[] _titles = new string[VictoryRules.MissionCount];
        private readonly string[] _progress = new string[VictoryRules.MissionCount];
        private readonly int[] _shown = new int[VictoryRules.MissionCount];
        private readonly bool[] _done = new bool[VictoryRules.MissionCount];
        private GUIStyle _titleStyle;
        private GUIStyle _textStyle;
        private GUIStyle _numberStyle;

        /// <param name="rules">Görevlerin hedefleri; adlar buna göre bir kez kurulur.</param>
        public MissionPanel(VictoryRules rules)
        {
            for (int i = 0; i < _titles.Length; i++)
            {
                _titles[i] = Title((Mission)i, rules.TargetOf((Mission)i));
                _shown[i] = -1;
            }

            Refresh(rules);
        }

        /// <summary>Görevin adı.</summary>
        public string TitleOf(Mission mission) => _titles[(int)mission];

        /// <summary>İlerleme yazısı (ör. <c>2/6</c>); hedefi aşan değer hedefte durur.</summary>
        public string ProgressOf(Mission mission) => _progress[(int)mission];

        public bool IsDone(Mission mission) => _done[(int)mission];

        /// <summary>İlerlemeyi yazıya çevirir; istasyona varınca çağrılır. Değişmeyen görevin yazısı aynı kalır.</summary>
        public void Refresh(VictoryRules rules)
        {
            for (int i = 0; i < _progress.Length; i++)
            {
                var mission = (Mission)i;
                int target = rules.TargetOf(mission);
                int value = Mathf.Min(rules.ProgressOf(mission), target);
                _done[i] = rules.IsDone(mission);
                if (value != _shown[i])
                {
                    _shown[i] = value;
                    _progress[i] = Number(value) + "/" + Number(target);
                }
            }
        }

        /// <summary>Yazı stillerini verir; ilk çizimden önce bir kez çağrılır.</summary>
        public void SetStyles(GUIStyle title, GUIStyle text)
        {
            _titleStyle = title;
            _textStyle = text;
            _numberStyle = new GUIStyle(text) { alignment = TextAnchor.MiddleRight };
        }

        public void Draw(Rect panel)
        {
            Panel(panel);
            float x = panel.x + 18f;
            float w = panel.width - 28f;
            Text(new Rect(x, panel.y + 7f, w, 22f), "GÖREVLER", _titleStyle, Turquoise);

            for (int i = 0; i < _titles.Length; i++)
            {
                float y = panel.y + RowsTop + (i * RowHeight);
                DrawBox(new Rect(x, y + ((RowHeight - BoxSize) * 0.5f), BoxSize, BoxSize), _done[i]);
                Text(new Rect(x + BoxSize + 8f, y, w - BoxSize - 8f - ProgressWidth, RowHeight), _titles[i], _textStyle,
                    _done[i] ? Muted : OffWhite);
                Text(new Rect(x + w - ProgressWidth, y, ProgressWidth, RowHeight), _progress[i], _numberStyle, Turquoise);
            }
        }

        private static void DrawBox(Rect box, bool done)
        {
            Fill(box, Turquoise);
            if (!done)
            {
                Fill(new Rect(box.x + 2f, box.y + 2f, box.width - 4f, box.height - 4f), Navy);
                return;
            }

            for (int i = 0; i < Tick.Length; i++)
            {
                Fill(new Rect(box.x + Tick[i].x, box.y + Tick[i].y, 3f, 3f), Navy);
            }
        }

        private static string Number(int value) => value.ToString("N", Thousands);

        private static string Title(Mission mission, int target) => mission switch
        {
            Mission.OpenStations => "Kilitli istasyonları aç",
            Mission.ServeStations => "Her istasyona yük teslim et",
            Mission.DeliverWrecks => Number(target) + " enkaz bul ve istasyona ulaştır",
            _ => "Teslimatlardan toplam " + Number(target) + " kr kazan",
        };
    }
}
