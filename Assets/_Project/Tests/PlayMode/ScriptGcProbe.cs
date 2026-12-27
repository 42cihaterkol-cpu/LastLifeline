using System;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.LowLevel;
using Loop = UnityEngine.PlayerLoop;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// Scriptlerin <c>FixedUpdate</c>, <c>Update</c> ve <c>LateUpdate</c> çağrılarında yapılan bellek ayırmalarını sayar.
    /// Oyun döngüsünde bu üç aşamanın hemen önüne ve arkasına girer; editörün ve test aracının ayırmaları karışmaz.
    /// <c>OnGUI</c> bu sayının dışındadır.
    /// <para>Sayaç, Unity'nin <c>Is.Not.AllocatingGCMemory()</c> denetimiyle aynıdır (<c>GC.Alloc</c>).</para>
    /// </summary>
    internal sealed class ScriptGcProbe : IDisposable
    {
        private const ProfilerRecorderOptions Options =
            ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.CollectOnlyOnCurrentThread;

        private struct ProbeBegin { }
        private struct ProbeEnd { }

        private readonly PlayerLoopSystem _original;
        private ProfilerRecorder _recorder;
        private ProfilerRecorder _wholeFrame;
        private bool _logged;
        private bool _disposed;
        private int _frameFixed;
        private int _frameUpdate;
        private long _wholeFrameBytes;

        public int Frames { get; private set; }

        /// <summary><c>Debug.Log</c> yazılan ve sayıma alınmayan kareler.</summary>
        public int SkippedLogFrames { get; private set; }
        public int InFixedUpdate { get; private set; }
        public int InUpdate { get; private set; }
        public int InLateUpdate { get; private set; }
        public int Total => InFixedUpdate + InUpdate + InLateUpdate;

        public ScriptGcProbe()
        {
            _original = PlayerLoop.GetCurrentPlayerLoop();
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            Wrap(ref loop, typeof(Loop.FixedUpdate), typeof(Loop.FixedUpdate.ScriptRunBehaviourFixedUpdate), EndFixedUpdate);
            Wrap(ref loop, typeof(Loop.Update), typeof(Loop.Update.ScriptRunBehaviourUpdate), EndUpdate);
            Wrap(ref loop, typeof(Loop.PreLateUpdate), typeof(Loop.PreLateUpdate.ScriptRunBehaviourLateUpdate), EndLateUpdate);
            Application.logMessageReceived += HandleLog;
            _wholeFrame = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            PlayerLoop.SetPlayerLoop(loop);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            // Döngü ancak sonraki karede eskiye döner; bu karenin kalan çağrıları kapalı sayaca dokunmamalı
            _disposed = true;
            PlayerLoop.SetPlayerLoop(_original);
            Application.logMessageReceived -= HandleLog;
            _recorder.Dispose();
            _wholeFrame.Dispose();
        }

        public string Report()
        {
            long average = Frames > 0 ? _wholeFrameBytes / Frames : 0;
            return Frames + " karede bellek ayırma sayısı: FixedUpdate " + InFixedUpdate + ", Update " + InUpdate
                + ", LateUpdate " + InLateUpdate + ". Log yazıldığı için atlanan kare: " + SkippedLogFrames
                + ". Bilgi: tüm kare (OnGUI, editör ve test aracı dahil) ortalama " + average + " bayt.";
        }

        private void Begin()
        {
            if (_disposed)
            {
                return;
            }

            _recorder = new ProfilerRecorder("GC.Alloc", 1, Options);
            _recorder.Start();
        }

        private int End()
        {
            if (_disposed)
            {
                return 0;
            }

            _recorder.Stop();
            int count = _recorder.Valid && _recorder.Count == 1 ? (int)_recorder.GetSample(0).Count : 0;
            _recorder.Dispose();
            return count;
        }

        private void EndFixedUpdate() => _frameFixed += End();

        private void EndUpdate() => _frameUpdate += End();

        private void EndLateUpdate()
        {
            if (_disposed)
            {
                return;
            }

            int late = End();
            if (_logged)
            {
                SkippedLogFrames++;
            }
            else
            {
                Frames++;
                InFixedUpdate += _frameFixed;
                InUpdate += _frameUpdate;
                InLateUpdate += late;
                _wholeFrameBytes += _wholeFrame.LastValue;
            }

            _logged = false;
            _frameFixed = 0;
            _frameUpdate = 0;
        }

        private void HandleLog(string message, string stackTrace, LogType type) => _logged = true;

        private void Wrap(ref PlayerLoopSystem loop, Type phase, Type scripts, PlayerLoopSystem.UpdateFunction end)
        {
            for (int p = 0; p < loop.subSystemList.Length; p++)
            {
                if (loop.subSystemList[p].type != phase)
                {
                    continue;
                }

                PlayerLoopSystem[] old = loop.subSystemList[p].subSystemList;
                int at = Array.FindIndex(old, s => s.type == scripts);
                if (at < 0)
                {
                    break;
                }

                var wrapped = new PlayerLoopSystem[old.Length + 2];
                Array.Copy(old, 0, wrapped, 0, at);
                wrapped[at] = new PlayerLoopSystem { type = typeof(ProbeBegin), updateDelegate = Begin };
                wrapped[at + 1] = old[at];
                wrapped[at + 2] = new PlayerLoopSystem { type = typeof(ProbeEnd), updateDelegate = end };
                Array.Copy(old, at + 1, wrapped, at + 3, old.Length - at - 1);
                loop.subSystemList[p].subSystemList = wrapped;
                return;
            }

            throw new InvalidOperationException("Oyun döngüsünde aşama bulunamadı: " + scripts.FullName);
        }
    }
}
