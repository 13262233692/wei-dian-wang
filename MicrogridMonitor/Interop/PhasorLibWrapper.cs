using System;
using System.Runtime.InteropServices;

namespace MicrogridMonitor.Interop
{
    [StructLayout(LayoutKind.Sequential)]
    public struct ChannelPhasorData
    {
        public double Amplitude;
        public double Phase;
        public double Frequency;
        public double THD;
        public int IsValid;
        public int IsStable;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PhaseDifferenceData
    {
        public double Channel1Phase;
        public double Channel2Phase;
        public double Difference;
        public int IsValid;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SSODetectionData
    {
        public int IsSSEOccurring;
        public double DampingRatio;
        public double OscillationFrequency;
        public double OscillationAmplitude;
        public int RiskLevel;
        public int IsValid;
    }

    public enum SSORiskLevel
    {
        None = 0,
        Low = 1,
        Medium = 2,
        High = 3,
        Critical = 4
    }

    public static class DataValidator
    {
        public static bool IsValidValue(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        public static bool IsValidPhase(double phase)
        {
            return IsValidValue(phase) && phase >= -Math.PI * 2 && phase <= Math.PI * 2;
        }

        public static bool IsValidAmplitude(double amplitude)
        {
            return IsValidValue(amplitude) && amplitude >= 0.0 && amplitude < 10000.0;
        }

        public static bool IsValidFrequency(double freq, double nominalFreq, double band = 10.0)
        {
            return IsValidValue(freq) && freq >= nominalFreq - band && freq <= nominalFreq + band;
        }

        public static double ClampValue(double value, double min, double max, double defaultValue)
        {
            if (!IsValidValue(value)) return defaultValue;
            return Math.Max(min, Math.Min(max, value));
        }

        public static double SafePhase(double phase, double defaultValue = 0.0)
        {
            if (!IsValidValue(phase)) return defaultValue;
            while (phase > Math.PI) phase -= 2 * Math.PI;
            while (phase < -Math.PI) phase += 2 * Math.PI;
            return phase;
        }

        public static ChannelPhasorData SanitizePhasor(ChannelPhasorData data, double nominalFreq = 50.0)
        {
            ChannelPhasorData result = data;

            result.Amplitude = ClampValue(data.Amplitude, 0.1, 1000.0, 220.0);
            result.Phase = SafePhase(data.Phase, 0.0);
            result.Frequency = ClampValue(data.Frequency, nominalFreq - 5.0, nominalFreq + 5.0, nominalFreq);
            result.THD = ClampValue(data.THD, 0.0, 50.0, 2.0);

            result.IsValid = IsValidAmplitude(data.Amplitude) &&
                             IsValidPhase(data.Phase) &&
                             IsValidFrequency(data.Frequency, nominalFreq, 5.0) ? 1 : 0;

            return result;
        }
    }

    public static class PhasorLibWrapper
    {
        private const string DllName = "MicrogridPhasorLib.dll";

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr CreatePhasorCalculator(int sampleRate, double fundamentalFreq, int channelCount);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void DestroyPhasorCalculator(IntPtr calculator);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetSampleRate(IntPtr calculator, int sampleRate);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetFundamentalFrequency(IntPtr calculator, double frequency);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetChannelCount(IntPtr calculator, int count);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void ResetPLL(IntPtr calculator, int channelIndex);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void ResetAll(IntPtr calculator);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern ChannelPhasorData ProcessChannel(IntPtr calculator, double[] input, int length, int channelIndex);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern PhaseDifferenceData CalculatePhaseDifference(
            IntPtr calculator,
            double[] input1, int length1,
            double[] input2, int length2);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int ProcessMultipleChannels(
            IntPtr calculator,
            IntPtr[] inputs, int[] lengths, int channelCount,
            [Out] ChannelPhasorData[] results);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int CalculateAllPhaseDifferences(
            IntPtr calculator,
            IntPtr[] inputs, int[] lengths, int channelCount,
            [Out] PhaseDifferenceData[] results);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int IsChannelStable(IntPtr calculator, int channelIndex);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern double GetChannelFrequency(IntPtr calculator, int channelIndex);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern SSODetectionData AnalyzeSSO(IntPtr calculator, double[] input, int length);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern SSODetectionData GetLastSSOResult(IntPtr calculator);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void ResetSSODetector(IntPtr calculator);
    }

    public class PhasorCalculator : IDisposable
    {
        private IntPtr _nativeHandle;
        private bool _disposed = false;
        private readonly int _sampleRate;
        private double _fundamentalFreq;
        private readonly ChannelPhasorData[] _lastValidPhasors;
        private readonly object _lock = new object();

        public int ChannelCount { get; private set; }
        public double FundamentalFrequency => _fundamentalFreq;
        public int SampleRate => _sampleRate;

        public PhasorCalculator(int sampleRate = 10000, double fundamentalFreq = 50.0, int channelCount = 16)
        {
            _sampleRate = sampleRate;
            _fundamentalFreq = fundamentalFreq;
            ChannelCount = channelCount;
            _lastValidPhasors = new ChannelPhasorData[channelCount];

            for (int i = 0; i < channelCount; i++)
            {
                _lastValidPhasors[i] = CreateFallbackPhasor(i, fundamentalFreq);
            }

            try
            {
                _nativeHandle = PhasorLibWrapper.CreatePhasorCalculator(sampleRate, fundamentalFreq, channelCount);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to create PhasorCalculator: {ex.Message}");
                _nativeHandle = IntPtr.Zero;
            }
        }

        private static ChannelPhasorData CreateFallbackPhasor(int channelIndex, double fundamentalFreq)
        {
            return new ChannelPhasorData
            {
                Amplitude = 220.0,
                Phase = -2 * Math.PI * (channelIndex % 3) / 3,
                Frequency = fundamentalFreq,
                THD = 2.0,
                IsValid = 0,
                IsStable = 0
            };
        }

        public void SetFundamentalFrequency(double frequency)
        {
            if (frequency <= 0) return;
            _fundamentalFreq = frequency;
            lock (_lock)
            {
                try
                {
                    if (_nativeHandle != IntPtr.Zero)
                    {
                        PhasorLibWrapper.SetFundamentalFrequency(_nativeHandle, frequency);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"SetFundamentalFrequency error: {ex.Message}");
                }
            }
        }

        public void SetChannelCount(int count)
        {
            if (count <= 0) return;
            ChannelCount = count;
            lock (_lock)
            {
                try
                {
                    if (_nativeHandle != IntPtr.Zero)
                    {
                        PhasorLibWrapper.SetChannelCount(_nativeHandle, count);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"SetChannelCount error: {ex.Message}");
                }
            }
        }

        public void ResetPLL(int channelIndex)
        {
            lock (_lock)
            {
                try
                {
                    if (_nativeHandle != IntPtr.Zero)
                    {
                        PhasorLibWrapper.ResetPLL(_nativeHandle, channelIndex);
                    }
                    if (channelIndex >= 0 && channelIndex < _lastValidPhasors.Length)
                    {
                        _lastValidPhasors[channelIndex] = CreateFallbackPhasor(channelIndex, _fundamentalFreq);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"ResetPLL error: {ex.Message}");
                }
            }
        }

        public void ResetAll()
        {
            lock (_lock)
            {
                try
                {
                    if (_nativeHandle != IntPtr.Zero)
                    {
                        PhasorLibWrapper.ResetAll(_nativeHandle);
                    }
                    for (int i = 0; i < _lastValidPhasors.Length; i++)
                    {
                        _lastValidPhasors[i] = CreateFallbackPhasor(i, _fundamentalFreq);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"ResetAll error: {ex.Message}");
                }
            }
        }

        public ChannelPhasorData ProcessChannel(double[] input, int channelIndex)
        {
            if (input == null || input.Length == 0)
            {
                return GetFallbackPhasor(channelIndex);
            }

            lock (_lock)
            {
                try
                {
                    ThrowIfDisposed();

                    if (_nativeHandle == IntPtr.Zero)
                    {
                        return GetFallbackPhasor(channelIndex);
                    }

                    ChannelPhasorData result = PhasorLibWrapper.ProcessChannel(
                        _nativeHandle, input, input.Length, channelIndex);

                    result = DataValidator.SanitizePhasor(result, _fundamentalFreq);

                    if (result.IsValid != 0 && result.IsStable != 0)
                    {
                        if (channelIndex >= 0 && channelIndex < _lastValidPhasors.Length)
                        {
                            _lastValidPhasors[channelIndex] = result;
                        }
                    }
                    else
                    {
                        if (channelIndex >= 0 && channelIndex < _lastValidPhasors.Length)
                        {
                            ChannelPhasorData fallback = _lastValidPhasors[channelIndex];
                            result.Amplitude = 0.1 * result.Amplitude + 0.9 * fallback.Amplitude;
                            result.Phase = 0.1 * result.Phase + 0.9 * fallback.Phase;
                            result.Frequency = 0.1 * result.Frequency + 0.9 * fallback.Frequency;
                            result.THD = 0.1 * result.THD + 0.9 * fallback.THD;
                            result = DataValidator.SanitizePhasor(result, _fundamentalFreq);
                        }
                    }

                    return result;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"ProcessChannel error: {ex.Message}");
                    return GetFallbackPhasor(channelIndex);
                }
            }
        }

        private ChannelPhasorData GetFallbackPhasor(int channelIndex)
        {
            if (channelIndex >= 0 && channelIndex < _lastValidPhasors.Length)
            {
                return _lastValidPhasors[channelIndex];
            }
            return CreateFallbackPhasor(channelIndex, _fundamentalFreq);
        }

        public ChannelPhasorData[] ProcessMultipleChannels(double[][] inputs)
        {
            if (inputs == null || inputs.Length == 0)
            {
                return Array.Empty<ChannelPhasorData>();
            }

            int channelCount = inputs.Length;
            var results = new ChannelPhasorData[channelCount];

            try
            {
                for (int i = 0; i < channelCount; i++)
                {
                    results[i] = ProcessChannel(inputs[i], i);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ProcessMultipleChannels error: {ex.Message}");
                for (int i = 0; i < channelCount; i++)
                {
                    results[i] = GetFallbackPhasor(i);
                }
            }

            return results;
        }

        public bool IsChannelStable(int channelIndex)
        {
            try
            {
                if (_nativeHandle == IntPtr.Zero) return false;
                return PhasorLibWrapper.IsChannelStable(_nativeHandle, channelIndex) != 0;
            }
            catch
            {
                return false;
            }
        }

        public double GetChannelFrequency(int channelIndex)
        {
            try
            {
                if (_nativeHandle == IntPtr.Zero) return _fundamentalFreq;
                double freq = PhasorLibWrapper.GetChannelFrequency(_nativeHandle, channelIndex);
                return DataValidator.ClampValue(freq, _fundamentalFreq - 5.0, _fundamentalFreq + 5.0, _fundamentalFreq);
            }
            catch
            {
                return _fundamentalFreq;
            }
        }

        public SSODetectionData AnalyzeSSO(double[] input)
        {
            SSODetectionData result = new SSODetectionData();
            result.IsSSEOccurring = 0;
            result.DampingRatio = 1.0;
            result.OscillationFrequency = 0.0;
            result.OscillationAmplitude = 0.0;
            result.RiskLevel = 0;
            result.IsValid = 0;

            if (input == null || input.Length == 0)
            {
                return result;
            }

            lock (_lock)
            {
                try
                {
                    ThrowIfDisposed();

                    if (_nativeHandle == IntPtr.Zero)
                    {
                        return result;
                    }

                    result = PhasorLibWrapper.AnalyzeSSO(_nativeHandle, input, input.Length);
                    result = SanitizeSSOData(result);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"AnalyzeSSO error: {ex.Message}");
                    result.IsValid = 0;
                }
            }

            return result;
        }

        public SSODetectionData GetLastSSOResult()
        {
            SSODetectionData result = new SSODetectionData();
            result.IsSSEOccurring = 0;
            result.DampingRatio = 1.0;
            result.OscillationFrequency = 0.0;
            result.OscillationAmplitude = 0.0;
            result.RiskLevel = 0;
            result.IsValid = 0;

            lock (_lock)
            {
                try
                {
                    if (_nativeHandle != IntPtr.Zero)
                    {
                        result = PhasorLibWrapper.GetLastSSOResult(_nativeHandle);
                        result = SanitizeSSOData(result);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"GetLastSSOResult error: {ex.Message}");
                    result.IsValid = 0;
                }
            }

            return result;
        }

        public void ResetSSODetector()
        {
            lock (_lock)
            {
                try
                {
                    if (_nativeHandle != IntPtr.Zero)
                    {
                        PhasorLibWrapper.ResetSSODetector(_nativeHandle);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"ResetSSODetector error: {ex.Message}");
                }
            }
        }

        private SSODetectionData SanitizeSSOData(SSODetectionData data)
        {
            SSODetectionData result = data;

            result.DampingRatio = DataValidator.ClampValue(data.DampingRatio, -1.0, 1.0, 1.0);
            result.OscillationFrequency = DataValidator.ClampValue(data.OscillationFrequency, 0.0, _fundamentalFreq, 0.0);
            result.OscillationAmplitude = DataValidator.ClampValue(data.OscillationAmplitude, 0.0, 100.0, 0.0);
            result.RiskLevel = Math.Clamp(data.RiskLevel, 0, 4);

            result.IsValid = DataValidator.IsValidValue(data.DampingRatio) &&
                             DataValidator.IsValidValue(data.OscillationFrequency) &&
                             DataValidator.IsValidValue(data.OscillationAmplitude) ? data.IsValid : 0;

            return result;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(PhasorCalculator));
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                lock (_lock)
                {
                    if (_nativeHandle != IntPtr.Zero)
                    {
                        try
                        {
                            PhasorLibWrapper.DestroyPhasorCalculator(_nativeHandle);
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"DestroyPhasorCalculator error: {ex.Message}");
                        }
                        _nativeHandle = IntPtr.Zero;
                    }
                }
                _disposed = true;
            }
        }

        ~PhasorCalculator()
        {
            Dispose(false);
        }
    }
}
