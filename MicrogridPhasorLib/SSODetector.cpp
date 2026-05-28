#include "SSODetector.h"
#include "FFT.h"
#include <cmath>
#include <algorithm>
#include <numeric>

namespace PhasorMath
{
    SSODetector::SSODetector(int sampleRate, double fundamentalFreq, int historySize)
        : m_sampleRate(sampleRate)
        , m_fundamentalFreq(fundamentalFreq)
        , m_historySize(historySize)
        , m_dampingThreshold(0.02)
        , m_currentDampingRatio(1.0)
        , m_oscillationFrequency(0.0)
        , m_oscillationAmplitude(0.0)
        , m_negativeDampingDetected(false)
        , m_consecutiveNegativeDampingCount(0)
    {
        m_oscillationFrequencies.reserve(50);
    }

    void SSODetector::Reset()
    {
        m_signalHistory.clear();
        m_envelopeHistory.clear();
        m_oscillationFrequencies.clear();
        m_currentDampingRatio = 1.0;
        m_oscillationFrequency = 0.0;
        m_oscillationAmplitude = 0.0;
        m_negativeDampingDetected = false;
        m_consecutiveNegativeDampingCount = 0;
    }

    void SSODetector::SetSampleRate(int rate)
    {
        m_sampleRate = rate;
        Reset();
    }

    void SSODetector::SetFundamentalFrequency(double freq)
    {
        m_fundamentalFreq = freq;
        Reset();
    }

    void SSODetector::SetDampingThreshold(double threshold)
    {
        m_dampingThreshold = std::max(0.001, std::min(0.1, threshold));
    }

    SSODetectionResult SSODetector::AnalyzeSignal(const std::vector<double>& signal)
    {
        SSODetectionResult result;
        result.IsValid = false;
        result.IsSSEOccurring = false;
        result.DampingRatio = 1.0;
        result.OscillationFrequency = 0.0;
        result.OscillationAmplitude = 0.0;
        result.RiskLevel = SSO_RISK_NONE;

        try
        {
            if (signal.size() < 64)
            {
                return result;
            }

            std::vector<double> subSyncComponent = ExtractSubsynchronousComponent(signal);

            double envelope = CalculateEnvelope(subSyncComponent);
            UpdateEnvelopeHistory(envelope);

            if (m_envelopeHistory.size() >= 50)
            {
                double dampingRatio = EstimateDampingRatio(m_envelopeHistory);
                double oscFreq = EstimateOscillationFrequency(subSyncComponent);
                double amplitude = envelope;

                m_currentDampingRatio = dampingRatio;
                m_oscillationFrequency = oscFreq;
                m_oscillationAmplitude = amplitude;

                bool isSSO = ValidateSSOConditions(dampingRatio, oscFreq, amplitude);

                if (dampingRatio < 0.0)
                {
                    m_consecutiveNegativeDampingCount++;
                    if (m_consecutiveNegativeDampingCount >= NEGATIVE_DAMPING_THRESHOLD_COUNT)
                    {
                        m_negativeDampingDetected = true;
                        isSSO = true;
                    }
                }
                else
                {
                    m_consecutiveNegativeDampingCount = std::max(0, m_consecutiveNegativeDampingCount - 1);
                    if (m_consecutiveNegativeDampingCount == 0)
                    {
                        m_negativeDampingDetected = false;
                    }
                }

                result.IsSSEOccurring = isSSO;
                result.DampingRatio = dampingRatio;
                result.OscillationFrequency = oscFreq;
                result.OscillationAmplitude = amplitude;
                result.RiskLevel = CalculateRiskLevel(dampingRatio, amplitude);
                result.IsValid = true;
            }
        }
        catch (...)
        {
            result.IsValid = false;
        }

        return result;
    }

    std::vector<double> SSODetector::ExtractSubsynchronousComponent(const std::vector<double>& signal)
    {
        int n = signal.size();
        std::vector<std::complex<double>> fftResult = ComputeFFT(signal);

        double freqResolution = static_cast<double>(m_sampleRate) / n;
        int startIdx = static_cast<int>(5.0 / freqResolution);
        int endIdx = static_cast<int>(m_fundamentalFreq / freqResolution);

        startIdx = std::max(1, startIdx);
        endIdx = std::min(n / 2 - 1, endIdx);

        std::vector<std::complex<double>> subSyncFFT(n, std::complex<double>(0, 0));
        for (int i = startIdx; i <= endIdx; ++i)
        {
            subSyncFFT[i] = fftResult[i];
            subSyncFFT[n - i] = fftResult[n - i];
        }

        std::vector<Complex> subSyncComplex(subSyncFFT.size());
        for (size_t i = 0; i < subSyncFFT.size(); ++i)
        {
            subSyncComplex[i] = Complex(subSyncFFT[i].real(), subSyncFFT[i].imag());
        }

        FFT::Transform(subSyncComplex, true);

        std::vector<double> subSyncSignal(subSyncComplex.size());
        for (size_t i = 0; i < subSyncComplex.size(); ++i)
        {
            subSyncSignal[i] = subSyncComplex[i].real() / subSyncComplex.size();
        }

        return subSyncSignal;
    }

    double SSODetector::CalculateEnvelope(const std::vector<double>& signal)
    {
        std::vector<double> hilbert = ComputeHilbertTransform(signal);

        double sumEnvelope = 0.0;
        int validCount = 0;

        for (size_t i = 0; i < signal.size() && i < hilbert.size(); ++i)
        {
            double env = std::sqrt(signal[i] * signal[i] + hilbert[i] * hilbert[i]);
            if (std::isfinite(env) && env >= 0)
            {
                sumEnvelope += env;
                validCount++;
            }
        }

        return validCount > 0 ? sumEnvelope / validCount : 0.0;
    }

    void SSODetector::UpdateEnvelopeHistory(double envelope)
    {
        m_envelopeHistory.push_back(envelope);
        while (m_envelopeHistory.size() > static_cast<size_t>(m_historySize))
        {
            m_envelopeHistory.pop_front();
        }
    }

    double SSODetector::EstimateDampingRatio(const std::deque<double>& envelopeHistory)
    {
        if (envelopeHistory.size() < 20)
        {
            return 1.0;
        }

        std::vector<double> logEnvelope;
        logEnvelope.reserve(envelopeHistory.size());

        for (double env : envelopeHistory)
        {
            if (env > 1e-10)
            {
                logEnvelope.push_back(std::log(env));
            }
            else
            {
                logEnvelope.push_back(-23.0);
            }
        }

        int n = logEnvelope.size();
        double sumX = 0.0, sumY = 0.0, sumXY = 0.0, sumX2 = 0.0;

        for (int i = 0; i < n; ++i)
        {
            double x = static_cast<double>(i);
            double y = logEnvelope[i];
            sumX += x;
            sumY += y;
            sumXY += x * y;
            sumX2 += x * x;
        }

        double slope = (n * sumXY - sumX * sumY) / (n * sumX2 - sumX * sumX + 1e-10);

        double dampingRatio = -slope * m_sampleRate / (2.0 * M_PI * m_fundamentalFreq);

        dampingRatio = std::max(-1.0, std::min(1.0, dampingRatio));

        return dampingRatio;
    }

    double SSODetector::EstimateOscillationFrequency(const std::vector<double>& signal)
    {
        std::vector<std::complex<double>> fftResult = ComputeFFT(signal);

        double freqResolution = static_cast<double>(m_sampleRate) / signal.size();
        double maxMagnitude = 0.0;
        int peakIndex = 0;

        int startIdx = static_cast<int>(5.0 / freqResolution);
        int endIdx = static_cast<int>(m_fundamentalFreq / freqResolution);

        startIdx = std::max(1, startIdx);
        endIdx = std::min(static_cast<int>(signal.size()) / 2 - 1, endIdx);

        for (int i = startIdx; i <= endIdx; ++i)
        {
            double magnitude = std::abs(fftResult[i]);
            if (magnitude > maxMagnitude)
            {
                maxMagnitude = magnitude;
                peakIndex = i;
            }
        }

        if (maxMagnitude < 1e-6)
        {
            return 0.0;
        }

        return peakIndex * freqResolution;
    }

    int SSODetector::CalculateRiskLevel(double dampingRatio, double amplitude)
    {
        if (dampingRatio < -0.05 && amplitude > 5.0)
        {
            return SSO_RISK_CRITICAL;
        }
        else if (dampingRatio < -0.02 && amplitude > 3.0)
        {
            return SSO_RISK_HIGH;
        }
        else if (dampingRatio < 0.0 && amplitude > 1.0)
        {
            return SSO_RISK_MEDIUM;
        }
        else if (dampingRatio < m_dampingThreshold)
        {
            return SSO_RISK_LOW;
        }
        return SSO_RISK_NONE;
    }

    std::vector<std::complex<double>> SSODetector::ComputeFFT(const std::vector<double>& signal)
    {
        int n = signal.size();
        std::vector<Complex> input(n);
        for (int i = 0; i < n; ++i)
        {
            input[i] = Complex(signal[i], 0.0);
        }

        FFT::Transform(input, false);

        std::vector<std::complex<double>> result(n);
        for (int i = 0; i < n; ++i)
        {
            result[i] = std::complex<double>(input[i].real(), input[i].imag());
        }

        return result;
    }

    std::vector<double> SSODetector::ComputeHilbertTransform(const std::vector<double>& signal)
    {
        int n = signal.size();
        std::vector<std::complex<double>> fftResult = ComputeFFT(signal);

        for (int i = 1; i < n / 2; ++i)
        {
            fftResult[i] *= std::complex<double>(0, -1);
            fftResult[n - i] *= std::complex<double>(0, 1);
        }
        if (n % 2 == 0)
        {
            fftResult[n / 2] = std::complex<double>(0, 0);
        }

        std::vector<Complex> invInput(n);
        for (int i = 0; i < n; ++i)
        {
            invInput[i] = Complex(fftResult[i].real(), fftResult[i].imag());
        }

        FFT::Transform(invInput, true);

        std::vector<double> hilbert(n);
        for (int i = 0; i < n; ++i)
        {
            hilbert[i] = invInput[i].real() / n;
        }

        return hilbert;
    }

    bool SSODetector::ValidateSSOConditions(double dampingRatio, double frequency, double amplitude)
    {
        bool hasNegativeDamping = dampingRatio < 0.0;
        bool hasValidFrequency = frequency >= 5.0 && frequency < m_fundamentalFreq;
        bool hasSignificantAmplitude = amplitude > 0.5;

        return hasNegativeDamping && hasValidFrequency && hasSignificantAmplitude;
    }
}
