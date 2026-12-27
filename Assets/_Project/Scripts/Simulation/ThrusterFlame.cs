using System;

namespace Game.Simulation
{
    /// <summary>İtici alevinin boyu, genişliği, parlaklığı ve titremesi. Yalnızca görüntüdür; hızı ve yakıtı etkilemez.</summary>
    [Serializable]
    public struct ThrusterTuning
    {
        /// <summary>Alevin boyu (m): dururken, giderken ve Shift ile.</summary>
        public float IdleLength;
        public float CruiseLength;
        public float BoostLength;

        /// <summary>Genişlik ve parlaklık; giderken ikisi de 1'dir.</summary>
        public float IdleWidth;
        public float BoostWidth;
        public float IdleBrightness;
        public float BoostBrightness;

        /// <summary>Tren bundan yavaşsa duruyor sayılır.</summary>
        public float MoveSpeed;

        /// <summary>Alevin boyu saniyede en çok bu kadar değişir (m).</summary>
        public float ChangePerSecond;

        /// <summary>Titremenin boya oranı ve hızı (radyan/sn).</summary>
        public float FlickerShare;
        public float FlickerSpeed;

        public static ThrusterTuning Default => new ThrusterTuning
        {
            IdleLength = 0.13f, CruiseLength = 0.42f, BoostLength = 0.78f,
            IdleWidth = 0.75f, BoostWidth = 1.3f, IdleBrightness = 0.6f, BoostBrightness = 1.6f,
            MoveSpeed = 0.5f, ChangePerSecond = 3f, FlickerShare = 0.08f, FlickerSpeed = 38f,
        };
    }

    /// <summary>
    /// Trenin bütün iticilerinde aynı olan alev: gidişin tersine çıkar, yön değişince söner ve öbür uçtan yanar.
    /// Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public sealed class ThrusterFlame
    {
        private const float FullTurn = 2f * MathF.PI;

        private ThrusterTuning _tuning;
        private float _reach;
        private float _side = 1f;
        private float _phase;

        /// <param name="tuning">Alev ayarları.</param>
        /// <exception cref="ArgumentOutOfRangeException">Ayar geçersizse.</exception>
        public ThrusterFlame(in ThrusterTuning tuning) => Configure(in tuning);

        /// <summary>Titreme dahil boy: artıysa alev trenin arkasına, eksiyse önüne uzanır.</summary>
        public float Length { get; private set; }
        public float Width { get; private set; }
        public float Brightness { get; private set; }

        /// <summary>Ayarları değiştirir ve alevi duruş hâline getirir. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Boylar artan sırada değilse veya hız ve oranlar geçersizse.</exception>
        public void Configure(in ThrusterTuning tuning)
        {
            if (!(tuning.IdleLength > 0f && tuning.CruiseLength > tuning.IdleLength && tuning.BoostLength > tuning.CruiseLength
                && tuning.IdleWidth > 0f && tuning.BoostWidth > 0f && tuning.IdleBrightness >= 0f && tuning.BoostBrightness >= 0f
                && tuning.MoveSpeed >= 0f && tuning.ChangePerSecond > 0f
                && tuning.FlickerShare >= 0f && tuning.FlickerShare < 1f && tuning.FlickerSpeed >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(tuning), "İtici alevi ayarları geçersiz.");
            }

            _tuning = tuning;
            _side = 1f;
            _reach = tuning.IdleLength;
            _phase = 0f;
            Refresh();
        }

        /// <summary>Alevi trenin o anki hareketine yaklaştırır. O(1), 0 GC.</summary>
        /// <param name="forwardSpeed">Öne doğru hız; geri giderken eksidir.</param>
        /// <param name="boosting">Shift ile hızlanıyor mu.</param>
        /// <param name="deltaTime">Zaman adımı; 0 veya eksiyse hiçbir şey değişmez.</param>
        public void Step(float forwardSpeed, bool boosting, float deltaTime)
        {
            if (!(deltaTime > 0f))
            {
                return;
            }

            float target = _tuning.IdleLength;
            if (MathF.Abs(forwardSpeed) > _tuning.MoveSpeed)
            {
                // Dururken alev son gidilen yönün ucunda kalır
                _side = forwardSpeed > 0f ? 1f : -1f;
                target = boosting ? _tuning.BoostLength : _tuning.CruiseLength;
            }

            float gap = (target * _side) - _reach;
            float step = _tuning.ChangePerSecond * deltaTime;
            _reach = MathF.Abs(gap) <= step ? target * _side : _reach + (MathF.Sign(gap) * step);
            _phase = (_phase + (_tuning.FlickerSpeed * deltaTime)) % FullTurn;
            Refresh();
        }

        private void Refresh()
        {
            float size = MathF.Abs(_reach);
            if (size <= _tuning.CruiseLength)
            {
                float share = Math.Clamp((size - _tuning.IdleLength) / (_tuning.CruiseLength - _tuning.IdleLength), 0f, 1f);
                Width = Blend(_tuning.IdleWidth, 1f, share);
                Brightness = Blend(_tuning.IdleBrightness, 1f, share);
            }
            else
            {
                float share = (size - _tuning.CruiseLength) / (_tuning.BoostLength - _tuning.CruiseLength);
                Width = Blend(1f, _tuning.BoostWidth, share);
                Brightness = Blend(1f, _tuning.BoostBrightness, share);
            }

            Length = _reach * (1f + (_tuning.FlickerShare * MathF.Sin(_phase)));
        }

        private static float Blend(float from, float to, float share) => from + ((to - from) * share);
    }
}
