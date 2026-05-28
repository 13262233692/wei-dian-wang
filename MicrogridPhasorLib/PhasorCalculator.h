#pragma once
#include "FFT.h"
#include "PLL.h"
#include "SSODetector.h"
#include <vector>
#include <deque>
#include <memory>

namespace PhasorMath
{
    struct ChannelPhasor
    {
        double Amplitude;
        double Phase;
        double Frequency;
        double THD;
        bool IsValid;
        bool IsStable;
    };

    struct PhaseDifference
    {
        double Channel1;
        double Channel2;
        double Difference;
        bool IsValid;
    };

    class DataValidator
    {
    public:
        static bool IsValidValue(double value);
        static bool IsValidPhase(double phase);
        static bool IsValidAmplitude(double amplitude);
        static bool IsValidFrequency(double freq, double nominalFreq, double band = 10.0);
        static double ClampValue(double value, double min, double max);
        static double SafePhase(double phase);
    };

    class PhaseSmoother
    {
    public:
        PhaseSmoother(int windowSize = 8);
        double Smooth(double newPhase);
        void Reset();
        double DetectJump(double newPhase);

    private:
        int m_windowSize;
        std::deque<double> m_phaseHistory;
        double m_lastSmoothedPhase;
        bool m_firstSample;

        double Unwrap(double newPhase, double prevPhase);
    };

    class PhasorCalculator
    {
    public:
        PhasorCalculator(int sampleRate = 10000, double fundamentalFreq = 50.0, int channelCount = 8);

        ChannelPhasor ProcessChannel(const std::vector<double>& input, int channelIndex = 0);
        PhaseDifference CalculatePhaseDifference(const std::vector<double>& input1, const std::vector<double>& input2);
        std::vector<ChannelPhasor> ProcessMultipleChannels(const std::vector<std::vector<double>>& inputs);
        std::vector<PhaseDifference> CalculateAllPhaseDifferences(const std::vector<std::vector<double>>& inputs);

        void SetSampleRate(int rate);
        void SetFundamentalFrequency(double freq);
        void SetChannelCount(int count);
        void ResetPLL(int channelIndex = -1);
        void ResetAll();

        bool IsChannelStable(int channelIndex) const;
        double GetChannelFrequency(int channelIndex) const;

        SSODetectionResult AnalyzeSSO(const std::vector<double>& input);
        SSODetectionResult GetLastSSOResult() const;
        void ResetSSODetector();

    private:
        int m_sampleRate;
        double m_fundamentalFreq;
        int m_channelCount;

        std::vector<std::unique_ptr<PhaseLockedLoop>> m_plls;
        std::vector<std::unique_ptr<PhaseSmoother>> m_phaseSmoothers;
        std::vector<ChannelPhasor> m_lastValidPhasors;

        std::unique_ptr<SSODetector> m_ssoDetector;
        SSODetectionResult m_lastSSOResult;

        ChannelPhasor CreateFallbackPhasor(int channelIndex) const;
        void EnsureChannelCapacity(int channelIndex);
        double CalculateTHD(const std::vector<Complex>& fftResult);
        bool ValidateInput(const std::vector<double>& input);
        double SafeExtractAmplitude(const std::vector<Complex>& fftResult);
        double SafeExtractPhase(const std::vector<Complex>& fftResult);
    };
}
