using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace AgyPet
{
    // Pure signal-processing 40-140 Hz sub/bass onset detector (unit-testable, zero heap alloc per sample).
    public sealed class BassDropTracker
    {
        // Two cascaded 2nd-order Butterworth biquads (40 Hz HPF + 140 Hz LPF)
        struct Biquad
        {
            public double b0, b1, b2, a1, a2;
            public double z1, z2;

            public double Step(double x)
            {
                double y = b0 * x + z1;
                z1 = b1 * x - a1 * y + z2;
                z2 = b2 * x - a2 * y;
                return y;
            }

            public void Reset() { z1 = 0; z2 = 0; }
        }

        const int HistoryFrames = 84;   // ~4.2s at 50ms hops
        const int HopMs = 50;
        const double MinCooldownSec = 1.65;
        const double DropHoldSec = 0.95;

        Biquad hpf;
        Biquad lpf;
        int sampleRate;
        int hopSamples;
        int sampleCount;
        double sumSq;

        readonly double[] ring = new double[HistoryFrames];
        readonly double[] scratch = new double[HistoryFrames];
        int ringPos;
        int ringFilled;
        int sustainHits;

        double dropHoldUntilSec = -10.0;
        double lastDropSec = -10.0;
        double elapsedSec;

        public BassDropTracker(int sampleRate = 48000)
        {
            Configure(sampleRate);
        }

        public void Configure(int sr)
        {
            if (sr < 8000) sr = 48000;
            sampleRate = sr;
            hopSamples = Math.Max(64, (int)Math.Round(sr * (HopMs / 1000.0)));
            hpf = MakeButterworthHighPass(sr, 40.0);
            lpf = MakeButterworthLowPass(sr, 140.0);
            Reset();
        }

        public void Reset()
        {
            hpf.Reset();
            lpf.Reset();
            sampleCount = 0;
            sumSq = 0;
            ringPos = 0;
            ringFilled = 0;
            sustainHits = 0;
            dropHoldUntilSec = -10.0;
            lastDropSec = -10.0;
            elapsedSec = 0;
        }

        public bool IsDropActiveNow { get { return elapsedSec <= dropHoldUntilSec; } }

        // Feeds one mono sample normalized to [-1, 1]. Returns true on the exact frame a drop fires.
        public bool PushSample(double sample)
        {
            double bp = lpf.Step(hpf.Step(sample));
            sumSq += bp * bp;
            sampleCount++;
            if (sampleCount < hopSamples) return false;

            double rms = Math.Sqrt(sumSq / sampleCount);
            sumSq = 0;
            sampleCount = 0;
            elapsedSec += HopMs / 1000.0;

            return ProcessFrameRms(rms);
        }

        bool ProcessFrameRms(double rms)
        {
            bool fired = false;
            if (ringFilled >= 22)
            {
                // Pre-drop baseline: median of frames strictly older than 350ms (7 hops)
                int oldCount = 0;
                int skipRecent = 7;
                for (int k = skipRecent; k < ringFilled; k++)
                {
                    int idx = (ringPos - k + HistoryFrames) % HistoryFrames;
                    scratch[oldCount++] = ring[idx];
                }
                if (oldCount >= 10)
                {
                    Array.Sort(scratch, 0, oldCount);
                    double preMed = scratch[oldCount / 2];
                    double p85 = scratch[(int)(oldCount * 0.85)];

                    // Immediate prev 250ms average to reject flat sustained basslines
                    double immSum = 0;
                    for (int k = 1; k <= 5; k++)
                        immSum += ring[(ringPos - k + HistoryFrames) % HistoryFrames];
                    double immAvg = immSum / 5.0;

                    double minEnergy = Math.Max(0.018, p85 * 0.72);
                    double ratio = rms / Math.Max(preMed, 0.0025);
                    bool suddenJump = rms >= Math.Max(immAvg * 1.28, preMed * 1.65);

                    if (rms >= minEnergy && ratio >= 1.65 && suddenJump)
                        sustainHits++;
                    else if (rms >= minEnergy * 0.92 && ratio >= 1.50 && sustainHits > 0)
                        sustainHits++;
                    else
                        sustainHits = 0;

                    // Require 2 consecutive 50ms hops (~100ms) so single sharp clicks don't misfire
                    if (sustainHits >= 2 && (elapsedSec - lastDropSec) >= MinCooldownSec)
                    {
                        lastDropSec = elapsedSec;
                        dropHoldUntilSec = elapsedSec + DropHoldSec;
                        sustainHits = 0;
                        fired = true;
                    }
                }
            }

            ring[ringPos] = rms;
            ringPos = (ringPos + 1) % HistoryFrames;
            if (ringFilled < HistoryFrames) ringFilled++;
            return fired;
        }

        static Biquad MakeButterworthHighPass(double sr, double fc)
        {
            double w0 = 2.0 * Math.PI * fc / sr;
            double cos = Math.Cos(w0);
            double sin = Math.Sin(w0);
            double alpha = sin / Math.Sqrt(2.0);
            double a0 = 1.0 + alpha;
            return new Biquad
            {
                b0 = ((1.0 + cos) * 0.5) / a0,
                b1 = (-(1.0 + cos)) / a0,
                b2 = ((1.0 + cos) * 0.5) / a0,
                a1 = (-2.0 * cos) / a0,
                a2 = (1.0 - alpha) / a0,
            };
        }

        static Biquad MakeButterworthLowPass(double sr, double fc)
        {
            double w0 = 2.0 * Math.PI * fc / sr;
            double cos = Math.Cos(w0);
            double sin = Math.Sin(w0);
            double alpha = sin / Math.Sqrt(2.0);
            double a0 = 1.0 + alpha;
            return new Biquad
            {
                b0 = ((1.0 - cos) * 0.5) / a0,
                b1 = (1.0 - cos) / a0,
                b2 = ((1.0 - cos) * 0.5) / a0,
                a1 = (-2.0 * cos) / a0,
                a2 = (1.0 - alpha) / a0,
            };
        }
    }

    // Ultra-lightweight WASAPI Loopback live bass-drop monitor (~100 KB buffer, zero external DLLs).
    // Captures ONLY while LiveLyrics is enabled and media is actively playing.
    sealed class WasapiBassMonitor : IDisposable
    {
        static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        static readonly Guid IID_IAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
        static readonly Guid IID_IAudioCaptureClient = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
        static readonly Guid KSDATAFORMAT_SUBTYPE_IEEE_FLOAT = new Guid("00000003-0000-0010-8000-00aa00389b71");
        static readonly Guid KSDATAFORMAT_SUBTYPE_PCM = new Guid("00000001-0000-0010-8000-00aa00389b71");

        const int AUDCLNT_SHAREMODE_SHARED = 0;
        const int AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000;
        const int AUDCLNT_BUFFERFLAGS_SILENT = 0x2;

        volatile bool active;
        volatile bool disposed;
        long dropUntilTicksUtc;
        Thread worker;

        public void SetActive(bool shouldRun)
        {
            active = shouldRun;
        }

        public bool IsDropActive(DateTime utcNow)
        {
            return active && utcNow.Ticks <= Interlocked.Read(ref dropUntilTicksUtc);
        }

        public void Start()
        {
            if (worker != null) return;
            worker = new Thread(CaptureLoop)
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal,
                Name = "AgyPet.BassMonitor",
            };
            worker.Start();
        }

        public void Dispose()
        {
            disposed = true;
            active = false;
        }

        void CaptureLoop()
        {
            while (!disposed)
            {
                if (!active)
                {
                    Interlocked.Exchange(ref dropUntilTicksUtc, 0);
                    Thread.Sleep(450);
                    continue;
                }

                IMMDeviceEnumerator enumerator = null;
                IMMDevice device = null;
                object audioClientObj = null;
                IAudioClient audioClient = null;
                object captureObj = null;
                IAudioCaptureClient capture = null;
                IntPtr mixFmtPtr = IntPtr.Zero;

                try
                {
                    Type t = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                    if (t == null) { Thread.Sleep(4000); continue; }
                    enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(t);
                    if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) != 0 || device == null)
                    {
                        if (enumerator.GetDefaultAudioEndpoint(0, 0, out device) != 0 || device == null)
                        {
                            Thread.Sleep(2500);
                            continue;
                        }
                    }

                    Guid iidClient = IID_IAudioClient;
                    if (device.Activate(ref iidClient, 1, IntPtr.Zero, out audioClientObj) != 0 || audioClientObj == null)
                    {
                        Thread.Sleep(3000);
                        continue;
                    }
                    audioClient = (IAudioClient)audioClientObj;
                    if (audioClient.GetMixFormat(out mixFmtPtr) != 0 || mixFmtPtr == IntPtr.Zero)
                    {
                        Thread.Sleep(3000);
                        continue;
                    }

                    var wf = (WAVEFORMATEX)Marshal.PtrToStructure(mixFmtPtr, typeof(WAVEFORMATEX));
                    int sampleRate = (int)wf.nSamplesPerSec;
                    int channels = Math.Max(1, (int)wf.nChannels);
                    int bitsPerSample = wf.wBitsPerSample;
                    bool isFloat = wf.wFormatTag == 3;
                    if (wf.wFormatTag == 0xFFFE && wf.cbSize >= 22)
                    {
                        byte[] subBytes = new byte[16];
                        Marshal.Copy(IntPtr.Add(mixFmtPtr, 24), subBytes, 0, 16);
                        var sub = new Guid(subBytes);
                        isFloat = sub == KSDATAFORMAT_SUBTYPE_IEEE_FLOAT;
                        if (!isFloat && sub != KSDATAFORMAT_SUBTYPE_PCM)
                        {
                            Thread.Sleep(4000);
                            continue;
                        }
                    }
                    int bytesPerSample = Math.Max(1, bitsPerSample / 8);
                    int blockAlign = Math.Max(channels * bytesPerSample, (int)wf.nBlockAlign);

                    long hnsBuffer = 2000000; // 200 ms shared loopback buffer
                    if (audioClient.Initialize(AUDCLNT_SHAREMODE_SHARED, AUDCLNT_STREAMFLAGS_LOOPBACK, hnsBuffer, 0, mixFmtPtr, IntPtr.Zero) != 0)
                    {
                        Thread.Sleep(3000);
                        continue;
                    }

                    Guid iidCap = IID_IAudioCaptureClient;
                    if (audioClient.GetService(ref iidCap, out captureObj) != 0 || captureObj == null)
                    {
                        Thread.Sleep(3000);
                        continue;
                    }
                    capture = (IAudioCaptureClient)captureObj;

                    var tracker = new BassDropTracker(sampleRate);
                    if (audioClient.Start() != 0)
                    {
                        Thread.Sleep(3000);
                        continue;
                    }

                    // Reuse a tiny managed buffer to avoid GC pressure
                    byte[] buf = new byte[Math.Max(16384, sampleRate * blockAlign / 10)];

                    while (!disposed && active)
                    {
                        uint nextLen;
                        if (capture.GetNextPacketSize(out nextLen) != 0) break;

                        if (nextLen == 0)
                        {
                            Thread.Sleep(18);
                            continue;
                        }

                        while (nextLen > 0 && !disposed && active)
                        {
                            IntPtr dataPtr;
                            uint framesRead, flags;
                            ulong devPos, qpcPos;
                            if (capture.GetBuffer(out dataPtr, out framesRead, out flags, out devPos, out qpcPos) != 0)
                                break;

                            try
                            {
                                bool silent = (flags & AUDCLNT_BUFFERFLAGS_SILENT) != 0 || dataPtr == IntPtr.Zero;
                                int byteCount = (int)framesRead * blockAlign;
                                if (!silent && byteCount > 0)
                                {
                                    if (byteCount > buf.Length) buf = new byte[byteCount];
                                    Marshal.Copy(dataPtr, buf, 0, byteCount);

                                    for (int f = 0; f < framesRead; f++)
                                    {
                                        int fOff = f * blockAlign;
                                        double mono = 0.0;
                                        if (isFloat && bytesPerSample == 4)
                                        {
                                            for (int ch = 0; ch < channels; ch++)
                                                mono += BitConverter.ToSingle(buf, fOff + ch * 4);
                                            mono /= channels;
                                        }
                                        else if (!isFloat && bytesPerSample == 2)
                                        {
                                            for (int ch = 0; ch < channels; ch++)
                                                mono += BitConverter.ToInt16(buf, fOff + ch * 2) / 32768.0;
                                            mono /= channels;
                                        }
                                        else if (!isFloat && bytesPerSample == 4)
                                        {
                                            for (int ch = 0; ch < channels; ch++)
                                                mono += BitConverter.ToInt32(buf, fOff + ch * 4) / 2147483648.0;
                                            mono /= channels;
                                        }
                                        if (tracker.PushSample(mono))
                                        {
                                            long until = DateTime.UtcNow.AddMilliseconds(950).Ticks;
                                            Interlocked.Exchange(ref dropUntilTicksUtc, until);
                                        }
                                    }
                                }
                                else if (framesRead > 0)
                                {
                                    for (int f = 0; f < framesRead; f++)
                                        tracker.PushSample(0.0);
                                }
                            }
                            finally
                            {
                                capture.ReleaseBuffer(framesRead);
                            }

                            if (capture.GetNextPacketSize(out nextLen) != 0) break;
                        }
                    }

                    try { audioClient.Stop(); } catch { }
                }
                catch
                {
                    Thread.Sleep(2500);
                }
                finally
                {
                    if (mixFmtPtr != IntPtr.Zero) { try { Marshal.FreeCoTaskMem(mixFmtPtr); } catch { } }
                    ReleaseCom(capture);
                    ReleaseCom(audioClient);
                    ReleaseCom(device);
                    ReleaseCom(enumerator);
                }
            }
        }

        static void ReleaseCom(object obj)
        {
            if (obj == null) return;
            try
            {
                if (Marshal.IsComObject(obj))
                    Marshal.FinalReleaseComObject(obj);
            }
            catch { }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioClient
        {
            int Initialize(int ShareMode, int StreamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, IntPtr AudioSessionGuid);
            int GetBufferSize(out uint pNumBufferFrames);
            int GetStreamLatency(out long phnsLatency);
            int GetCurrentPadding(out uint pNumPaddingFrames);
            int IsFormatSupported(int ShareMode, IntPtr pFormat, out IntPtr ppClosestMatch);
            int GetMixFormat(out IntPtr ppDeviceFormat);
            int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
            int Start();
            int Stop();
            int Reset();
            int SetEventHandle(IntPtr eventHandle);
            int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        }

        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioCaptureClient
        {
            int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);
            int ReleaseBuffer(uint NumFramesRead);
            int GetNextPacketSize(out uint pNumFramesInNextPacket);
        }
    }
}
