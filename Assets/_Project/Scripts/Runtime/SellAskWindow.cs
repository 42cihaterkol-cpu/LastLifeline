using System.Text;
using UnityEngine;
using Game.Simulation;
using static Game.Runtime.UiPainter;

namespace Game.Runtime
{
    /// <summary>Yük kaleminin ekrandaki adı ve ikonu.</summary>
    public struct CargoLabel
    {
        public string Name;
        public Texture2D Icon;
    }

    /// <summary>Satış sorusuna verilen cevap.</summary>
    public enum SellAskAnswer
    {
        None = 0,
        Confirm,
        Cancel,
    }

    /// <summary>
    /// Yüklü vagon satılmadan veya hurdaya ayrılmadan önceki soru: YİNE DE SAT / YİNE DE AYIR ve VAZGEÇ. Yalnızca çizer ve
    /// cevabı bildirir. Katman: <c>Game.Runtime</c>. Çizim O(1), 0 GC; yazı yalnızca açılırken kurulur.
    /// </summary>
    public sealed class SellAskWindow
    {
        private const float Width = 720f;
        private const float Height = 260f;
        private const string LabelSell = "YİNE DE SAT";
        private const string LabelScrap = "YİNE DE AYIR";
        private const string LabelCancel = "VAZGEÇ";
        private const int NoModule = -1;
        private const int MaxNames = 2;
        private static readonly Color Shade = new Color(0f, 0f, 0f, 0.6f);

        private readonly StringBuilder _builder = new StringBuilder(160);
        private GUIStyle _titleStyle;
        private GUIStyle _textStyle;
        private GUIStyle _buttonStyle;

        public bool IsOpen => ModuleId != NoModule;

        /// <summary>Sorulan vagonun kimliği; pencere kapalıysa -1.</summary>
        public int ModuleId { get; private set; } = NoModule;

        /// <summary>Soru hurda içinse <c>true</c>, satış içinse <c>false</c>.</summary>
        public bool IsScrap { get; private set; }
        public string TitleText { get; private set; } = string.Empty;
        public string QuestionText { get; private set; } = string.Empty;
        public string ConfirmText => IsScrap ? LabelScrap : LabelSell;

        /// <summary>Yazı stillerini verir; ilk çizimden önce bir kez çağrılır.</summary>
        public void SetStyles(GUIStyle title, GUIStyle text, GUIStyle button)
        {
            _titleStyle = title;
            _textStyle = text;
            _buttonStyle = button;
        }

        /// <summary>Vagondaki yüklerin adını yazıp soruyu açar. O(k²), k = vagondaki yük kalemi; yalnızca tıklamada çağrılır.</summary>
        /// <param name="title">Vagonun listedeki adı.</param>
        /// <param name="wagon">Satılmak istenen vagon.</param>
        /// <param name="cargo">Trendeki yük kalemlerinin adları.</param>
        /// <param name="scrap">Hurda için <c>true</c>, satış için <c>false</c>.</param>
        public void Open(string title, in ShipModuleState wagon, CargoManifest<CargoLabel> cargo, bool scrap)
        {
            ModuleId = wagon.ModuleId;
            IsScrap = scrap;
            TitleText = title;
            _builder.Clear();
            _builder.Append("Bu vagonda ");
            AppendCargoNames(in wagon, cargo);
            _builder.Append(scrap ? " var. Hurdaya ayırırsan yük de gider." : " var. Satarsan yük de gider.");
            QuestionText = _builder.ToString();
        }

        public void Close() => ModuleId = NoModule;

        /// <summary>Arkayı karartıp soruyu panelin ortasına çizer.</summary>
        public SellAskAnswer Draw(float screenWidth, float screenHeight, Rect panel)
        {
            Fill(new Rect(0f, 0f, screenWidth, screenHeight), Shade);
            var box = new Rect(panel.center.x - (Width * 0.5f), panel.center.y - (Height * 0.5f), Width, Height);
            Fill(new Rect(box.x - 2f, box.y - 2f, box.width + 4f, box.height + 4f), Turquoise);
            Fill(box, Navy);

            float x = box.x + 28f;
            float width = box.width - 56f;
            Text(new Rect(x, box.y + 18f, width, 40f), TitleText, _titleStyle, Turquoise);
            Text(new Rect(x, box.y + 66f, width, 96f), QuestionText, _textStyle, OffWhite);

            float buttonWidth = (width - 14f) * 0.5f;
            float buttonY = box.yMax - 76f;
            if (Button(new Rect(x, buttonY, buttonWidth, 52f), ConfirmText, true, WagonPanel.Danger, _buttonStyle))
            {
                return SellAskAnswer.Confirm;
            }

            return Button(new Rect(x + buttonWidth + 14f, buttonY, buttonWidth, 52f), LabelCancel, true, Slate, _buttonStyle)
                ? SellAskAnswer.Cancel
                : SellAskAnswer.None;
        }

        /// <summary>Vagondaki farklı yüklerin adını ekler; ikiden fazlaysa kalanını sayıyla yazar.</summary>
        private void AppendCargoNames(in ShipModuleState wagon, CargoManifest<CargoLabel> cargo)
        {
            int names = 0;
            int restUnits = wagon.CurrentLoad;
            for (int i = 0; i < cargo.Count; i++)
            {
                if (cargo[i].ModuleId != wagon.ModuleId)
                {
                    continue;
                }

                restUnits -= cargo[i].Volume;
                if (!IsRepeated(cargo, i))
                {
                    AppendName(++names, cargo[i].Label.Name);
                }
            }

            if (restUnits > 0)
            {
                AppendName(++names, GenericCargoName(wagon.Kind));
            }

            if (names > MaxNames)
            {
                _builder.Append(" ve ").Append(names - MaxNames).Append(" yük daha");
            }
        }

        private void AppendName(int order, string name)
        {
            if (order <= MaxNames)
            {
                _builder.Append(order > 1 ? ", " : string.Empty).Append(name);
            }
        }

        private static bool IsRepeated(CargoManifest<CargoLabel> cargo, int index)
        {
            for (int i = 0; i < index; i++)
            {
                if (cargo[i].ModuleId == cargo[index].ModuleId && cargo[i].Label.Name == cargo[index].Label.Name)
                {
                    return true;
                }
            }

            return false;
        }

        private static string GenericCargoName(ModuleKind kind) =>
            kind == ModuleKind.Passenger ? "yolcular" : kind == ModuleKind.BioCargo ? "biyo yük" : "karışık yük";
    }
}
