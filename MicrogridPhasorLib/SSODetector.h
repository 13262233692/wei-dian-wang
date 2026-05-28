#pragma once
#include <vector>
#include <deque>
#include <complex>

namespace PhasorMath
{
    struct SSODetectionResult
    {
        bool IsSSEOccurring;
        double DampingRatio;
        double OscillationFrequency;
        double OscillationAmplitude;
        int RiskLevel;
        bool IsValid;
    };

    enum SSORiskLevel
    {
        SSO_RISK_NONE = 0,
        SSO_RISK_LOW = 1,
        SSO_RISK_MEDIUM = 2,
        SSO_RISK_HIGH = 3,
        SSO_RISK_CRITICAL = 4
    };

    class SSODetector
    {
    public:
        SSODetector(int sampleRate = 10000, double fundamentalFreq = 50.0, int historySize = 512);

        SSODetectionResult AnalyzeSignal(const std::vector<double>& signal);
        void Reset();

        void SetSampleRate(int rate);
        void SetFundamentalFrequency(double freq);
        void SetDampingThreshold(double threshold);

        double GetCurrentDampingRatio() const { return m_currentDampingRatio; }
        double GetOscillationFrequency() const { return m_oscillationFrequency; }
        bool IsNegativeDampingDetected() const { return m_negativeDampingDetected; }

    private:
        int m_sampleRate;
        double m_fundamentalFreq;
        int m_historySize;
        double m_dampingThreshold;

        std::deque<double> m_signalHistory;
        std::deque<double> m_envelopeHistory;
        std::vector<double> m_oscillationFrequencies;

        double m_currentDampingRatio;
        double m_oscillationFrequency;
        double m_oscillationAmplitude;
        bool m_negativeDampingDetected;
        int m_consecutiveNegativeDampingCount;
        const int NEGATIVE_DAMPING_THRESHOLD_COUNT = 5;

        std::vector<double> ExtractSubsynchronousComponent(const std::vector<double>& signal);
        double CalculateEnvelope(const std::vector<double>& signal);
        double EstimateDampingRatio(const std::deque<double>& envelopeHistory);
        double EstimateOscillationFrequency(const std::vector<double>& signal);
        void UpdateEnvelopeHistory(double envelope);
        int CalculateRiskLevel(double dampingRatio, double amplitude);
        std::vector<std::complex<double>> ComputeFFT(const std::vector<double>& signal);
        std::vector<double> ComputeHilbertTransform(const std::vector<double>& signal);
        bool ValidateSSOConditions(double dampingRatio, double frequency, double amplitude);
    };
}
