// Copyright (c) 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyout.Classes.Settings;
using FluentFlyout.Classes.Utils;
using Microsoft.Win32;
using NAudio.CoreAudioApi;
using NAudio.Dsp;
using NAudio.Wave;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FluentFlyoutWPF.Classes
{
    public class Visualizer : IDisposable
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

        public static int BarCount = 10;

        // Keep at 2: only an exact 2:1 minification turns WPF's default Linear
        // filter into a true box average. Other factors discard the supersampling.
        private const int Supersample = 2;
        private readonly int ImageWidth = 76 * Supersample;
        private readonly int ImageHeight = 32 * Supersample;
        private readonly int BarSpacing = 2 * Supersample;

        private WasapiLoopbackCapture? _capture;
        private MMDevice? _renderDevice;
        private static float[]? _barValues;
        private WriteableBitmap? _bitmap;
        private bool _isRunning;
        private readonly object _lock = new();

        private readonly int _fftLength = 4096;
        private int _fftPos = 0;
        private readonly Complex[] _fftBuffer;

        private readonly int _targetFps = 30;
        private DateTime _lastUpdateTime = DateTime.MinValue;

        private System.Timers.Timer? _captureWatchdog;
        private System.Timers.Timer? _autoChannelSwitchTimer;
        private DateTime _lastDataAvailableUtc = DateTime.MinValue;
        private DateTime _lastAudibleSignalUtc = DateTime.MinValue;
        private static long _lastGlobalAudibleTicks;
        private int _restartInProgress; // 0=false, 1=true (Interlocked)
        private string? _deviceId; // track current device ID for restart logic

        public static bool IsAudioAudible =>
            (DateTime.UtcNow.Ticks - Interlocked.Read(ref _lastGlobalAudibleTicks)) < TimeSpan.FromMilliseconds(200).Ticks;

        private readonly struct BarGeometry
        {
            public readonly float Left, Right, Top, Bottom;
            public readonly float InnerLeft, InnerRight, InnerTop, InnerBottom;

            public BarGeometry(int x, int width, int y, int endY, float radius)
            {
                Left = x;
                Right = x + width;
                Top = y;
                Bottom = endY;

                InnerLeft = Left + radius;
                InnerRight = Right - radius;
                InnerTop = Top + radius;
                InnerBottom = Bottom - radius;
            }
        }

        public WriteableBitmap? Bitmap
        {
            get
            {
                lock (_lock)
                {
                    return _bitmap;
                }
            }
        }

        public Visualizer()
        {
            InitializeBitmap();

            _fftBuffer = new Complex[_fftLength];

            ResizeBarList(SettingsManager.Current.TaskbarVisualizerBarCount);
            AudioDeviceMonitor.Instance.DefaultDeviceChanged += OnDefaultDeviceChanged;
            TryRegisterSystemEvents();
        }

        private void TryRegisterSystemEvents()
        {
            try
            {
                SystemEvents.SessionSwitch += OnSessionSwitch;
                SystemEvents.PowerModeChanged += OnPowerModeChanged;
            }
            catch (Exception ex)
            {
                // On some environments (e.g. non-interactive sessions), SystemEvents may not be available.
                Logger.Warn(ex, "Failed to register SystemEvents handlers for visualizer auto-restart");
            }
        }

        private void TryUnregisterSystemEvents()
        {
            try
            {
                SystemEvents.SessionSwitch -= OnSessionSwitch;
                SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Failed to unregister SystemEvents handlers for visualizer auto-restart");
            }
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (!SettingsManager.Current.TaskbarVisualizerEnabled)
                return;

            // When unlocking after device disconnect (e.g. Bluetooth earbuds), WASAPI loopback can get stuck.
            // Restart capture on unlock / logon to recover without user action.
            if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.SessionLogon)
            {
                RequestRestart($"session switch: {e.Reason}");
            }
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (!SettingsManager.Current.TaskbarVisualizerEnabled)
                return;

            if (e.Mode == PowerModes.Resume)
            {
                RequestRestart("power resume");
            }
        }

        private void InitializeBitmap()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                lock (_lock)
                {
                    _bitmap = new WriteableBitmap(ImageWidth, ImageHeight, 96, 96, PixelFormats.Bgra32, null);
                }
            });
        }

        private void OnDefaultDeviceChanged(object? sender, DefaultDeviceChangedEventArgs e)
        {
            _deviceId = e.DeviceId;

            // Even if capture isn't currently running (e.g. restart attempt failed while the device was reconfiguring),
            // we still want to try restarting as soon as Windows reports a usable default endpoint again.
            if (!SettingsManager.Current.TaskbarVisualizerEnabled)
                return;
            RequestRestart("default audio output device changed");
        }

        private void RequestRestart(string reason)
        {
            if (!SettingsManager.Current.TaskbarVisualizerEnabled)
                return;

            if (Interlocked.Exchange(ref _restartInProgress, 1) == 1)
                return;

            Logger.Info($"Restarting visualizer ({reason})");

            Task.Run(async () =>
            {
                try
                {
                    Stop();

                    for (int attempt = 0; attempt < 5; attempt++)
                    {
                        await Task.Delay(500);
                        Start();
                        if (_isRunning)
                            return;
                        Logger.Warn($"Visualizer restart attempt {attempt + 1} failed, retrying...");
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Visualizer restart failed");
                }
                finally
                {
                    Interlocked.Exchange(ref _restartInProgress, 0);
                }
            });
        }

        public static void ResizeBarList(int newBarCount)
        {
            BarCount = newBarCount;
            _barValues = new float[BarCount];
        }

        private static bool IsVirtualAudioDevice(string? friendlyName) =>
            !string.IsNullOrWhiteSpace(friendlyName) &&
            (friendlyName.Contains("SteelSeries Sonar", StringComparison.OrdinalIgnoreCase) ||
             friendlyName.Contains("VB-Audio", StringComparison.OrdinalIgnoreCase) ||
             friendlyName.Contains("VoiceMeeter", StringComparison.OrdinalIgnoreCase) ||
             friendlyName.Contains("Wave Link", StringComparison.OrdinalIgnoreCase) ||
             friendlyName.Contains("Virtual Audio", StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Computes an activity score for an audio render endpoint combining both master peak
        /// and active unmuted per-session meters. This detects low-volume playback (e.g. 10-15%)
        /// on secondary channels such as SteelSeries Sonar AUX/Chat/Game when the default channel is paused.
        /// </summary>
        private static float GetEndpointActivityScore(MMDevice? dev)
        {
            if (dev == null)
                return 0f;

            float score = 0f;
            try
            {
                if (dev.AudioEndpointVolume.Mute)
                    return 0f;
            }
            catch { }

            try
            {
                score = dev.AudioMeterInformation.MasterPeakValue;
            }
            catch { }

            try
            {
                var sessions = dev.AudioSessionManager?.Sessions;
                if (sessions != null)
                {
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        if (s.State != NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive)
                            continue;

                        try
                        {
                            if (s.SimpleAudioVolume?.Mute == true || (s.SimpleAudioVolume?.Volume ?? 1f) <= 0.001f)
                                continue;
                        }
                        catch { }

                        float sp = 0f;
                        try { sp = s.AudioMeterInformation.MasterPeakValue; } catch { }

                        // Active unmuted session with any meter signal (even at low volume) gets a clear floor above silence
                        if (sp > 0.0002f)
                            score = Math.Max(score, Math.Max(sp, 0.003f));
                    }
                }
            }
            catch { }

            return score;
        }

        private MMDevice? GetBestActiveRenderDevice()
        {
            var preferredDevice = string.IsNullOrWhiteSpace(_deviceId)
                ? AudioDeviceMonitor.Instance.GetDefaultRenderDevice()
                : AudioDeviceMonitor.Instance.GetDeviceById(_deviceId) ?? AudioDeviceMonitor.Instance.GetDefaultRenderDevice();

            try
            {
                float preferredScore = GetEndpointActivityScore(preferredDevice);
                bool preferredIsVirtual = IsVirtualAudioDevice(preferredDevice?.FriendlyName);

                // If our explicitly tracked / default device is currently playing audio, keep it
                // unless it's virtual and a physical master output is also actively playing.
                if (preferredDevice != null && !preferredIsVirtual && preferredScore > 0.0005f)
                    return preferredDevice;

                using var enumerator = new MMDeviceEnumerator();
                MMDevice? bestPhysical = null;
                float bestPhysicalScore = 0.0005f;
                MMDevice? bestAny = null;
                float bestAnyScore = 0.0005f;

                foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                {
                    try
                    {
                        float score = GetEndpointActivityScore(dev);
                        bool isVirtual = IsVirtualAudioDevice(dev.FriendlyName);
                        bool used = false;

                        if (!isVirtual && score > bestPhysicalScore)
                        {
                            bestPhysical?.Dispose();
                            bestPhysical = dev;
                            bestPhysicalScore = score;
                            used = true;
                        }
                        else if (score > bestAnyScore)
                        {
                            bestAny?.Dispose();
                            bestAny = dev;
                            bestAnyScore = score;
                            used = true;
                        }

                        if (!used)
                            dev.Dispose();
                    }
                    catch
                    {
                        dev.Dispose();
                    }
                }

                if (bestPhysical != null)
                {
                    bestAny?.Dispose();
                    Logger.Info($"Visualizer bound to physical master output: {bestPhysical.FriendlyName}");
                    preferredDevice?.Dispose();
                    return bestPhysical;
                }

                if (preferredDevice != null && preferredScore > 0.0005f)
                {
                    bestAny?.Dispose();
                    return preferredDevice;
                }

                if (bestAny != null)
                {
                    Logger.Info($"Visualizer auto-switched to active audio device: {bestAny.FriendlyName}");
                    preferredDevice?.Dispose();
                    return bestAny;
                }
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Failed to scan active audio endpoints; falling back to default device.");
            }

            return preferredDevice;
        }

        public void Start()
        {
            if (_isRunning)
                return;

            float barCount = BarCount >= 0 ? BarCount : 8;
            _barValues = new float[(int)barCount];

            try
            {
                // Explicitly bind to the active render endpoint (prefers physical master output
                // on SteelSeries Sonar systems so Media, Gaming, Aux & Chat all animate seamlessly).
                _renderDevice?.Dispose();
                _renderDevice = GetBestActiveRenderDevice();

                if (_renderDevice == null)
                {
                    return;
                }

                _capture = new WasapiLoopbackCapture(_renderDevice);
                _capture.DataAvailable += OnDataAvailable;
                _capture.RecordingStopped += OnRecordingStopped;

                _lastDataAvailableUtc = DateTime.UtcNow;
                _lastAudibleSignalUtc = DateTime.UtcNow;

                // Initialize timers BEFORE StartRecording so initial DataAvailable callbacks never hit null fields
                _autoChannelSwitchTimer?.Stop();
                _autoChannelSwitchTimer?.Dispose();
                _autoChannelSwitchTimer = new(750) { AutoReset = true };
                _autoChannelSwitchTimer.Elapsed += (_, _) => CheckAndAutoSwitchActiveChannel();

                _captureWatchdog?.Stop();
                _captureWatchdog?.Dispose();
                _captureWatchdog = new(500)
                {
                    AutoReset = false
                };
                _captureWatchdog.Elapsed += (_, _) =>
                {
                    if (_isRunning)
                    {
                        for (int i = 0; i < _barValues.Length; i++)
                        {
                            _barValues[i] = 0;
                        }
                        UpdateBitmap();

                        if (!SettingsManager.Current.TaskbarVisualizerBaseline || SettingsManager.Current.TaskbarVisualizerBaselineAutoHide)
                            SettingsManager.Current.TaskbarVisualizerHasContent = false;

                        Interlocked.Exchange(ref _lastGlobalAudibleTicks, 0);

                        var silenceFor = DateTime.UtcNow - _lastDataAvailableUtc;
                        if (silenceFor > TimeSpan.FromSeconds(2))
                        {
                            RequestRestart($"no audio callbacks for {silenceFor.TotalSeconds:0.0}s");
                        }
                    }
                };

                _isRunning = true;
                _capture.StartRecording();
                _autoChannelSwitchTimer.Start();
            }
            catch (Exception ex)
            {
                _isRunning = false;
                if (_capture != null)
                {
                    _capture.DataAvailable -= OnDataAvailable;
                    _capture.RecordingStopped -= OnRecordingStopped;
                    _capture.Dispose();
                    _capture = null;
                }
                _renderDevice?.Dispose();
                _renderDevice = null;
                _captureWatchdog?.Stop();
                _captureWatchdog?.Dispose();
                _captureWatchdog = null;
                _autoChannelSwitchTimer?.Stop();
                _autoChannelSwitchTimer?.Dispose();
                _autoChannelSwitchTimer = null;
                Logger.Error(ex, "Failed to start visualizer");
            }
        }

        public void Stop()
        {
            if (!_isRunning)
                return;

            _isRunning = false;

            _capture?.DataAvailable -= OnDataAvailable;
            _capture?.RecordingStopped -= OnRecordingStopped;
            _capture?.StopRecording();
            _capture?.Dispose();
            _capture = null;

            _renderDevice?.Dispose();
            _renderDevice = null;

            _captureWatchdog?.Stop();
            _captureWatchdog?.Dispose();
            _captureWatchdog = null;

            _autoChannelSwitchTimer?.Stop();
            _autoChannelSwitchTimer?.Dispose();
            _autoChannelSwitchTimer = null;

            Interlocked.Exchange(ref _lastGlobalAudibleTicks, 0);
        }

        private void CheckAndAutoSwitchActiveChannel()
        {
            if (!_isRunning || _restartInProgress == 1)
                return;

            try
            {
                string currentId = _renderDevice?.ID ?? string.Empty;
                bool currentIsVirtual = IsVirtualAudioDevice(_renderDevice?.FriendlyName);
                float currentScore = GetEndpointActivityScore(_renderDevice);

                if (currentScore > 0.0005f)
                {
                    _lastAudibleSignalUtc = DateTime.UtcNow;
                    Interlocked.Exchange(ref _lastGlobalAudibleTicks, DateTime.UtcNow.Ticks);
                }

                // Self-heal if WASAPI stopped delivering callbacks while audio is actually active
                bool callbacksStalled = (DateTime.UtcNow - _lastDataAvailableUtc).TotalSeconds > 2.0;
                if (callbacksStalled && currentScore > 0.0005f)
                {
                    RequestRestart("callbacks stalled during active playback");
                    return;
                }

                // Keep current endpoint while it is actively playing (unless we're on a virtual sub-channel and want to check physical master)
                bool currentSilent = currentScore <= 0.0005f && (DateTime.UtcNow - _lastAudibleSignalUtc).TotalSeconds >= 0.9;
                if (!currentIsVirtual && !callbacksStalled && !currentSilent)
                    return;

                using var enumerator = new MMDeviceEnumerator();
                string? activePhysicalId = null;
                string? activePhysicalName = null;
                float bestPhysicalScore = 0.0005f;

                string? activeAnyId = null;
                string? activeAnyName = null;
                float bestAnyScore = currentSilent ? 0.0005f : Math.Max(0.002f, currentScore * 2.5f);

                foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                {
                    try
                    {
                        float score = GetEndpointActivityScore(dev);
                        if (score > 0.0005f)
                            Interlocked.Exchange(ref _lastGlobalAudibleTicks, DateTime.UtcNow.Ticks);

                        if (dev.ID != currentId)
                        {
                            if (!IsVirtualAudioDevice(dev.FriendlyName) && score > bestPhysicalScore)
                            {
                                bestPhysicalScore = score;
                                activePhysicalId = dev.ID;
                                activePhysicalName = dev.FriendlyName;
                            }
                            else if (score > bestAnyScore)
                            {
                                bestAnyScore = score;
                                activeAnyId = dev.ID;
                                activeAnyName = dev.FriendlyName;
                            }
                        }
                    }
                    catch { }
                    finally
                    {
                        dev.Dispose();
                    }
                }

                string? targetId = activePhysicalId ?? (currentSilent || callbacksStalled ? activeAnyId : null);
                string? targetName = activePhysicalId != null ? activePhysicalName : activeAnyName;
                if (!string.IsNullOrEmpty(targetId))
                {
                    _deviceId = targetId;
                    RequestRestart($"auto-switch to active channel: {targetName}");
                }
                else if (callbacksStalled && bestAnyScore > 0.0005f)
                {
                    RequestRestart("callbacks stalled with active audio endpoint");
                }
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Auto-channel check skipped due to transient audio enumeration error.");
            }
        }

        private void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            var capture = _capture;
            var bars = _barValues;
            if (!_isRunning || capture == null || bars == null || e.BytesRecorded == 0)
                return;

            _lastDataAvailableUtc = DateTime.UtcNow;

            _captureWatchdog?.Stop();
            _captureWatchdog?.Start();

            int bytesPerSample = capture.WaveFormat.BitsPerSample / 8;
            if (bytesPerSample <= 0)
                return;
            int samplesRecorded = e.BytesRecorded / bytesPerSample;
            float maxAbsSample = 0f;

            for (int i = 0; i < samplesRecorded; i++)
            {
                float sampleValue = 0;
                if (bytesPerSample == 4)
                {
                    sampleValue = BitConverter.ToSingle(e.Buffer, i * 4);
                }
                else if (bytesPerSample == 2)
                {
                    sampleValue = BitConverter.ToInt16(e.Buffer, i * 2) / 32768f;
                }

                float absVal = Math.Abs(sampleValue);
                if (absVal > maxAbsSample) maxAbsSample = absVal;

                _fftBuffer[_fftPos].X = (float)(sampleValue * FastFourierTransform.HammingWindow(_fftPos, _fftLength));
                _fftBuffer[_fftPos].Y = 0;
                _fftPos++;

                // When buffer isn't full, skip processing and continue filling
                if (_fftPos < _fftLength)
                    continue;

                // perform FFT
                _fftPos = 0;
                ProcessFftData();

                // Update UI with frame rate limiting
                DateTime now = DateTime.UtcNow;
                double minFrameTime = 1000.0 / _targetFps;
                double timeSinceLastUpdate = (now - _lastUpdateTime).TotalMilliseconds;

                if (timeSinceLastUpdate < minFrameTime)
                    continue;

                _lastUpdateTime = now;
                SettingsManager.Current.TaskbarVisualizerHasContent = true;

                if (SettingsManager.Current.TaskbarVisualizerBaseline && !SettingsManager.Current.TaskbarVisualizerBaselineAutoHide)
                {
                    // if baseline is enabled and autohide is off, we want to keep showing the bars even when they are all zero
                    UpdateBitmap();
                    break;
                }

                // check if bars are all zero, if so set has content to false to disable hover effect
                bool allZero = true;
                int barLen = Math.Min(BarCount, bars.Length);
                for (int j = 0; j < barLen; j++)
                {
                    if (bars[j] > 0.01f)
                    {
                        allZero = false;
                        break;
                    }
                }

                // update bars if they have content
                if (!allZero)
                    UpdateBitmap();
                else
                    SettingsManager.Current.TaskbarVisualizerHasContent = false;
            }

            if (maxAbsSample > 0.0012f)
            {
                _lastAudibleSignalUtc = DateTime.UtcNow;
                Interlocked.Exchange(ref _lastGlobalAudibleTicks, DateTime.UtcNow.Ticks);
            }
        }

        private void ProcessFftData()
        {
            var capture = _capture;
            var bars = _barValues;
            if (capture == null || bars == null)
                return;

            int count = Math.Min(BarCount, bars.Length);
            if (count <= 0)
                return;

            FastFourierTransform.FFT(true, (int)Math.Log(_fftLength, 2.0), _fftBuffer);

            int sampleRate = capture.WaveFormat.SampleRate;
            double frequencyPerBin = (double)sampleRate / _fftLength;

            double minFreq = 40;   // Hz
            double maxFreq = 8000; // Hz
            //double minFreq = 40;  // Hz // could be a setting to be bass only
            //double maxFreq = 120; // Hz
            float minDb = (SettingsManager.Current.TaskbarVisualizerAudioSensitivity * -10f) - 30f;
            float maxDb = (SettingsManager.Current.TaskbarVisualizerAudioPeakLevel * 10f) - 30f;

            float[] currentBars = new float[count];

            for (int i = 0; i < count; i++)
            {
                double startFreq = minFreq * Math.Pow(maxFreq / minFreq, (double)i / count);
                double endFreq = minFreq * Math.Pow(maxFreq / minFreq, (double)(i + 1) / count);

                int startBin = (int)(startFreq / frequencyPerBin);
                int endBin = (int)(endFreq / frequencyPerBin);

                if (endBin <= startBin) endBin = startBin + 1;
                if (endBin >= _fftBuffer.Length / 2) endBin = _fftBuffer.Length / 2 - 1;

                float maxAmplitude = 0;

                // Find max amplitude
                for (int j = startBin; j < endBin; j++)
                {
                    float amplitude = (float)Math.Sqrt(_fftBuffer[j].X * _fftBuffer[j].X + _fftBuffer[j].Y * _fftBuffer[j].Y);
                    if (amplitude > maxAmplitude)
                        maxAmplitude = amplitude;
                }

                float progress = (float)i / count;
                float linearBoost = 1.0f + (progress * 75.0f);
                maxAmplitude *= linearBoost;

                if (maxAmplitude < 0.001f) maxAmplitude = 0.001f;

                float db = 20f * (float)Math.Log10(maxAmplitude);

                float intensity = (db - minDb) / (maxDb - minDb);
                intensity = Math.Clamp(intensity, 0f, 1f);

                currentBars[i] = intensity;
            }

            for (int i = 0; i < count; i++)
            {
                if (currentBars[i] > bars[i])
                {
                    // Jump up quickly
                    bars[i] = currentBars[i];
                }
                else
                {
                    // Fall down slowly
                    //bars[i] = (bars[i] * 0.9f) + (currentBars[i] * 0.1f);
                    bars[i] = (bars[i] * 0.8f) + (currentBars[i] * 0.2f);
                    //bars[i] = (bars[i] * 0.7f) + (currentBars[i] * 0.3f); // could be options for smoothening
                    //bars[i] = (bars[i] * 0.6f) + (currentBars[i] * 0.4f);
                }
            }
        }

        private void UpdateBitmap()
        {
            if (_bitmap == null)
                return;

            Application.Current.Dispatcher.InvokeAsync(() =>
            {
                lock (_lock)
                {
                    if (_bitmap == null)
                        return;

                    _bitmap.Lock();

                    try
                    {
                        unsafe
                        {
                            IntPtr pBackBuffer = _bitmap.BackBuffer;
                            int stride = _bitmap.BackBufferStride;
                            int bufferSize = stride * ImageHeight;

                            Span<byte> buffer = new Span<byte>(pBackBuffer.ToPointer(), bufferSize);

                            buffer.Clear();

                            DrawBars(stride, buffer);
                        }

                        _bitmap.AddDirtyRect(new Int32Rect(0, 0, ImageWidth, ImageHeight));
                    }
                    finally
                    {
                        _bitmap.Unlock();
                    }
                }
            }, System.Windows.Threading.DispatcherPriority.Render);
        }

        private unsafe void DrawBars(int stride, Span<byte> buffer)
        {
            // Resolve bar color: Album Art dominant color if enabled, otherwise Lumi Accent Color preset
            Color barColor;
            if (SettingsManager.Current.UseAlbumArtAsAccentColor && BitmapHelper.SavedDominantColors.Count > 0)
            {
                barColor = BitmapHelper.SavedDominantColors.Last().Color;
            }
            else
            {
                barColor = LumiAccentPalette.CurrentColor;
            }

            byte b = barColor.B;
            byte g = barColor.G;
            byte r = barColor.R;

            bool centeredBars = SettingsManager.Current.TaskbarVisualizerCenteredBars;
            int barBaseline = SettingsManager.Current.TaskbarVisualizerBaseline ? Supersample * 2 : 0;

            int centerY = ImageHeight / 2;

            // Horizontal layout 
            ComputeLayout(ImageWidth, BarCount, BarSpacing,
                out int barWidth,
                out int offsetX);

            // Radius 
            float baseRadius = GetCornerRadius();

            // AA constants 
            const float aa = 1.25f;
            float invAA = 1f / aa;

            var bars = _barValues;
            if (bars == null)
                return;
            int count = Math.Min(BarCount, bars.Length);

            for (int i = 0; i < count; i++)
            {
                int barX = offsetX + i * (barWidth + BarSpacing);

                int barHeight = GetBarHeight(bars[i], barBaseline);

                if (barHeight <= 0)
                    continue;

                ComputeVertical(centeredBars, centerY, barHeight, out int barY, out int barEndY);

                // Clamp radius per bar
                float radius = ClampRadius(baseRadius, barWidth, barHeight);
                float radiusSq = radius * radius;

                RasterizeBar(
                    buffer, stride,
                    barX, barWidth,
                    barY, barEndY,
                    centeredBars,
                    radius, radiusSq, invAA,
                    b, g, r);
            }
        }

        private static void ComputeLayout(
            int imageWidth,
            int barCount,
            int spacing,
            out int barWidth,
            out int offsetX)
        {
            int totalSpacing = (barCount - 1) * spacing;

            int availableWidth = imageWidth - totalSpacing - 1;

            barWidth = availableWidth / barCount;

            int usedWidth = barWidth * barCount + totalSpacing;

            // Center safely
            offsetX = (imageWidth - usedWidth) >> 1;
        }

        private void ComputeVertical(bool centered, int centerY, int height, out int y, out int endY)
        {
            if (centered)
            {
                int half = height >> 1; // faster than /2
                y = centerY - half;
                endY = centerY + half;
            }
            else
            {
                y = ImageHeight - height;
                endY = ImageHeight;
            }
        }

        private int GetBarHeight(float value, int baseline)
        {
            return Math.Max((int)(Math.Clamp(value, 0f, 1f) * ImageHeight), baseline);
        }
        private static float GetCornerRadius()
        {
            return (2f * Supersample) / MathF.Max(1f, SettingsManager.Current.TaskbarVisualizerBarCount / 10f);
        }

        private static float ClampRadius(float r, int width, int height)
        {
            float max = MathF.Min(width, height) * 0.5f;
            return r > max ? max : r;
        }

        private unsafe void RasterizeBar(
            Span<byte> buffer,
            int stride,
            int barX,
            int barWidth,
            int barY,
            int barEndY,
            bool centeredBars,
            float radius,
            float radiusSq,
            float invAA,
            byte b, byte g, byte r)
        {
            float left = barX;
            float right = barX + barWidth;
            float top = barY;
            float bottom = barEndY;

            float innerLeft = left + radius;
            float innerRight = right - radius;
            float innerTop = top + radius;
            float innerBottom = bottom - radius;

            for (int y = barY; y < barEndY && y < ImageHeight && y >= 0; y++)
            {
                int row = y * stride;
                float py = y + 0.5f;

                for (int x = barX; x < barX + barWidth && x < ImageWidth; x++)
                {
                    int index = row + (x << 2); // x * 4 (bitshift faster)
                    if (index + 3 >= buffer.Length)
                        continue;

                    float px = x + 0.5f;

                    // CENTER
                    if (px >= innerLeft && px <= innerRight)
                    {
                        WritePixel(buffer, index, b, g, r, 255);
                        continue;
                    }

                    // SIDES
                    if (py >= innerTop && py <= innerBottom)
                    {
                        WritePixel(buffer, index, b, g, r, 255);
                        continue;
                    }

                    // FLAT BOTTOM
                    if (!centeredBars && py >= innerBottom)
                    {
                        WritePixel(buffer, index, b, g, r, 255);
                        continue;
                    }

                    // CORNERS
                    float cx = px < innerLeft ? innerLeft : (px > innerRight ? innerRight : px);
                    float cy = py < innerTop ? innerTop : (py > innerBottom ? innerBottom : py);

                    float dx = px - cx;
                    float dy = py - cy;

                    float distSq = dx * dx + dy * dy;
                    float sdf = (distSq - radiusSq) / (2f * radius);

                    float alpha = 0.5f - sdf * invAA;

                    if (alpha <= 0f)
                        continue;

                    if (alpha > 1f) alpha = 1f;

                    WritePixel(buffer, index, b, g, r, (byte)(255 * alpha));
                }
            }
        }

        private static void WritePixel(Span<byte> buffer, int index, byte b, byte g, byte r, byte a)
        {
            buffer[index] = b;
            buffer[index + 1] = g;
            buffer[index + 2] = r;
            buffer[index + 3] = a;
        }

        private void OnRecordingStopped(object? sender, StoppedEventArgs e)
        {
            if (e.Exception != null)
            {
                Logger.Error(e.Exception, "Visualizer recording stopped due to an error");
            }
        }

        public void Dispose()
        {
            Stop();

            AudioDeviceMonitor.Instance.DefaultDeviceChanged -= OnDefaultDeviceChanged;
            TryUnregisterSystemEvents();

            if (_capture != null)
            {
                _capture.DataAvailable -= OnDataAvailable;
                _capture.RecordingStopped -= OnRecordingStopped;
                _capture.Dispose();
                _capture = null;
            }

            GC.SuppressFinalize(this);
        }
    }
}