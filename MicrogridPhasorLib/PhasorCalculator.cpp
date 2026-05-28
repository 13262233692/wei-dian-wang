#include "PhasorCalculator.h"
#include <cmath>
#include <stdexcept>

#ifndef M_PI
#define M_PI 3.14159265358979323846
#endif

namespace PhasorMath
{
    bool DataValidator::IsValidValue(double value)
    {
        return !std::isnan(value) && !std::isinf(value);
    }

    bool DataValidator::IsValidPhase(double phase)
    {
        if (!IsValidValue(phase)) return false;
        return phase >= -M_PI * 2 && phase <= M_PI * 2;
    }

    bool DataValidator::IsValidAmplitude(double amplitude)
    {
        if (!IsValidValue(amplitude)) return false;
        return amplitude >= 0.0 && amplitude < 10000.0;
    }

    bool DataValidator::IsValidFrequency(double freq, double nominalFreq, double band)
    {
        if (!IsValidValue(freq)) return false;
        return freq >= nominalFreq - band && freq <= nominalFreq + band;
    }

    double DataValidator::ClampValue(double value, double min, double max)
    {
        if (!IsValidValue(value)) return (min + max) / 2.0;
        return std::max(min, std::min(max, value));
    }

    double DataValidator::SafePhase(double phase)
    {
        if (!IsValidValue(phase)) return 0.0;
        while (phase > M_PI) phase -= 2 * M_PI;
        while (phase < -M_PI) phase += 2 * M_PI;
        return phase;
    }

    PhaseSmoother::PhaseSmoother(int windowSize)
        : m_windowSize(windowSize)
        , m_lastSmoothedPhase(0.0)
        , m_firstSample(true)
    {
    }

    double PhaseSmoother::Unwrap(double newPhase, double prevPhase)
    {
        double diff = newPhase - prevPhase;
        while (diff > M_PI) diff -= 2 * M_PI;
        while (diff < -M_PI) diff += 2 * M_PI;
        return prevPhase + diff;
    }

    double PhaseSmoother::Smooth(double newPhase)
    {
        if (!DataValidator::IsValidPhase(newPhase))
        {
            return m_lastSmoothedPhase;
        }

        double unwrapped = Unwrap(newPhase, m_lastSmoothedPhase);

        if (m_firstSample)
        {
            m_firstSample = false;
            m_lastSmoothedPhase = unwrapped;
            m_phaseHistory.push_back(unwrapped);
            return unwrapped;
        }

        double jump = std::abs(unwrapped - m_lastSmoothedPhase);
        if (jump > M_PI / 2)
        {
            double alpha = 0.05;
            unwrapped = m_lastSmoothedPhase + alpha * (unwrapped - m_lastSmoothedPhase);
        }

        m_phaseHistory.push_back(unwrapped);
        while (m_phaseHistory.size() > m_windowSize)
        {
            m_phaseHistory.pop_front();
        }

        double sum = 0.0;
        for (double p : m_phaseHistory)
        {
            sum += p;
        }
        m_lastSmoothedPhase = sum / m_phaseHistory.size();

        return m_lastSmoothedPhase;
    }

    void PhaseSmoother::Reset()
    {
        m_phaseHistory.clear();
        m_lastSmoothedPhase = 0.0;
        m_firstSample = true;
    }

    double PhaseSmoother::DetectJump(double newPhase)
    {
        if (m_firstSample || m_phaseHistory.empty()) return 0.0;
        return std::abs(Unwrap(newPhase, m_lastSmoothedPhase) - m_lastSmoothedPhase);
    }

    PhasorCalculator::PhasorCalculator(int sampleRate, double fundamentalFreq, int channelCount)
        : m_sampleRate(sampleRate)
        , m_fundamentalFreq(fundamentalFreq)
        , m_channelCount(channelCount)
    {
        m_ssoDetector = std::make_unique<SSODetector>(sampleRate, fundamentalFreq, 512);
        m_lastSSOResult.IsValid = false;
        m_lastSSOResult.IsSSEOccurring = false;
        m_lastSSOResult.DampingRatio = 1.0;
        m_lastSSOResult.OscillationFrequency = 0.0;
        m_lastSSOResult.OscillationAmplitude = 0.0;
        m_lastSSOResult.RiskLevel = SSO_RISK_NONE;
        SetChannelCount(channelCount);
    }

    void PhasorCalculator::SetChannelCount(int count)
    {
        m_channelCount = count;
        m_plls.resize(count);
        m_phaseSmoothers.resize(count);
        m_lastValidPhasors.resize(count);

        for (int i = 0; i < count; i++)
        {
            if (!m_plls[i])
            {
                m_plls[i] = std::make_unique<PhaseLockedLoop>(m_sampleRate, m_fundamentalFreq);
            }
            if (!m_phaseSmoothers[i])
            {
                m_phaseSmoothers[i] = std::make_unique<PhaseSmoother>(8);
            }
            m_lastValidPhasors[i] = CreateFallbackPhasor(i);
        }
    }

    void PhasorCalculator::EnsureChannelCapacity(int channelIndex)
    {
        if (channelIndex >= m_channelCount)
        {
            SetChannelCount(channelIndex + 1);
        }
    }

    ChannelPhasor PhasorCalculator::CreateFallbackPhasor(int channelIndex) const
    {
        ChannelPhasor fallback;
        fallback.Amplitude = 220.0;
        fallback.Phase = -2 * M_PI * (channelIndex % 3) / 3;
        fallback.Frequency = m_fundamentalFreq;
        fallback.THD = 2.0;
        fallback.IsValid = false;
        fallback.IsStable = false;
        return fallback;
    }

    bool PhasorCalculator::ValidateInput(const std::vector<double>& input)
    {
        if (input.empty()) return false;
        if (input.size() < 64) return false;

        for (double value : input)
        {
            if (!DataValidator::IsValidValue(value)) return false;
            if (std::abs(value) > 1e6) return false;
        }

        return true;
    }

    double PhasorCalculator::SafeExtractAmplitude(const std::vector<Complex>& fftResult)
    {
        try
        {
            double amp = FFT::ExtractFundamentalAmplitude(fftResult, m_sampleRate, m_fundamentalFreq);
            if (!DataValidator::IsValidAmplitude(amp))
            {
                return 220.0;
            }
            return amp;
        }
        catch (...)
        {
            return 220.0;
        }
    }

    double PhasorCalculator::SafeExtractPhase(const std::vector<Complex>& fftResult)
    {
        try
        {
            double phase = FFT::ExtractFundamentalPhase(fftResult, m_sampleRate, m_fundamentalFreq);
            return DataValidator::SafePhase(phase);
        }
        catch (...)
        {
            return 0.0;
        }
    }

    ChannelPhasor PhasorCalculator::ProcessChannel(const std::vector<double>& input, int channelIndex)
    {
        EnsureChannelCapacity(channelIndex);

        ChannelPhasor result = m_lastValidPhasors[channelIndex];

        if (!ValidateInput(input))
        {
            result.IsValid = false;
            result.IsStable = false;
            return result;
        }

        try
        {
            std::vector<Complex> fftResult = FFT::ComputeFFT(input);

            double rawAmplitude = SafeExtractAmplitude(fftResult);
            double rawPhase = SafeExtractPhase(fftResult);

            double smoothedPhase = m_phaseSmoothers[channelIndex]->Smooth(rawPhase);
            double pllPhase = m_plls[channelIndex]->Update(smoothedPhase);

            result.Amplitude = DataValidator::ClampValue(rawAmplitude, 0.1, 1000.0);
            result.Phase = DataValidator::SafePhase(pllPhase);
            result.Frequency = DataValidator::ClampValue(
                m_plls[channelIndex]->GetFrequency(),
                m_fundamentalFreq - 5.0,
                m_fundamentalFreq + 5.0
            );
            result.THD = DataValidator::ClampValue(CalculateTHD(fftResult), 0.0, 50.0);
            result.IsValid = true;
            result.IsStable = m_plls[channelIndex]->IsStable();

            if (result.IsValid && result.IsStable)
            {
                m_lastValidPhasors[channelIndex] = result;
            }
        }
        catch (const std::exception&)
        {
            result.IsValid = false;
            result.IsStable = false;
        }
        catch (...)
        {
            result.IsValid = false;
            result.IsStable = false;
        }

        return result;
    }

    PhaseDifference PhasorCalculator::CalculatePhaseDifference(const std::vector<double>& input1, const std::vector<double>& input2)
    {
        PhaseDifference result;
        result.Channel1 = 0.0;
        result.Channel2 = 0.0;
        result.Difference = 0.0;
        result.IsValid = false;

        try
        {
            ChannelPhasor phasor1 = ProcessChannel(input1, 0);
            ChannelPhasor phasor2 = ProcessChannel(input2, 1);

            if (!phasor1.IsValid || !phasor2.IsValid)
            {
                return result;
            }

            result.Channel1 = phasor1.Phase;
            result.Channel2 = phasor2.Phase;
            result.Difference = phasor1.Phase - phasor2.Phase;

            while (result.Difference > M_PI) result.Difference -= 2 * M_PI;
            while (result.Difference < -M_PI) result.Difference += 2 * M_PI;

            result.IsValid = DataValidator::IsValidValue(result.Difference) &&
                             std::abs(result.Difference) <= M_PI;
        }
        catch (...)
        {
            result.IsValid = false;
        }

        return result;
    }

    std::vector<ChannelPhasor> PhasorCalculator::ProcessMultipleChannels(const std::vector<std::vector<double>>& inputs)
    {
        std::vector<ChannelPhasor> results;
        results.reserve(inputs.size());

        for (size_t i = 0; i < inputs.size(); i++)
        {
            results.push_back(ProcessChannel(inputs[i], static_cast<int>(i)));
        }

        return results;
    }

    std::vector<PhaseDifference> PhasorCalculator::CalculateAllPhaseDifferences(const std::vector<std::vector<double>>& inputs)
    {
        std::vector<PhaseDifference> results;

        if (inputs.size() < 2) return results;

        for (size_t i = 0; i < inputs.size(); i++)
        {
            for (size_t j = i + 1; j < inputs.size(); j++)
            {
                results.push_back(CalculatePhaseDifference(inputs[i], inputs[j]));
            }
        }

        return results;
    }

    void PhasorCalculator::SetSampleRate(int rate)
    {
        m_sampleRate = rate;
        ResetAll();
    }

    void PhasorCalculator::SetFundamentalFrequency(double freq)
    {
        m_fundamentalFreq = freq;
        for (auto& pll : m_plls)
        {
            if (pll)
            {
                pll->SetNominalFrequency(freq);
            }
        }
        ResetAll();
    }

    void PhasorCalculator::ResetPLL(int channelIndex)
    {
        if (channelIndex >= 0 && channelIndex < static_cast<int>(m_plls.size()))
        {
            if (m_plls[channelIndex])
            {
                m_plls[channelIndex]->Reset();
            }
            if (m_phaseSmoothers[channelIndex])
            {
                m_phaseSmoothers[channelIndex]->Reset();
            }
            m_lastValidPhasors[channelIndex] = CreateFallbackPhasor(channelIndex);
        }
    }

    void PhasorCalculator::ResetAll()
    {
        for (int i = 0; i < m_channelCount; i++)
        {
            ResetPLL(i);
        }
        ResetSSODetector();
    }

    bool PhasorCalculator::IsChannelStable(int channelIndex) const
    {
        if (channelIndex >= 0 && channelIndex < static_cast<int>(m_plls.size()))
        {
            if (m_plls[channelIndex])
            {
                return m_plls[channelIndex]->IsStable();
            }
        }
        return false;
    }

    double PhasorCalculator::GetChannelFrequency(int channelIndex) const
    {
        if (channelIndex >= 0 && channelIndex < static_cast<int>(m_plls.size()))
        {
            if (m_plls[channelIndex])
            {
                return m_plls[channelIndex]->GetFrequency();
            }
        }
        return m_fundamentalFreq;
    }

    double PhasorCalculator::CalculateTHD(const std::vector<Complex>& fftResult)
    {
        try
        {
            int n = fftResult.size();
            int fundamentalBin = static_cast<int>(std::round(m_fundamentalFreq * n / m_sampleRate));
            if (fundamentalBin < 1 || fundamentalBin >= n / 2)
                return 0.0;

            double fundamentalMag = std::abs(fftResult[fundamentalBin]);
            double fundamentalPower = fundamentalMag * fundamentalMag;
            if (fundamentalPower < 1e-20) return 0.0;

            double harmonicPower = 0.0;
            int maxHarmonic = std::min(50 * fundamentalBin, n / 2);

            for (int h = 2 * fundamentalBin; h < maxHarmonic; h += fundamentalBin)
            {
                if (h < n / 2)
                {
                    double mag = std::abs(fftResult[h]);
                    harmonicPower += mag * mag;
                }
            }

            double thd = std::sqrt(harmonicPower / fundamentalPower) * 100.0;
            return DataValidator::ClampValue(thd, 0.0, 100.0);
        }
        catch (...)
        {
            return 5.0;
        }
    }

    SSODetectionResult PhasorCalculator::AnalyzeSSO(const std::vector<double>& input)
    {
        try
        {
            if (!ValidateInput(input))
            {
                return m_lastSSOResult;
            }

            m_lastSSOResult = m_ssoDetector->AnalyzeSignal(input);
            return m_lastSSOResult;
        }
        catch (...)
        {
            return m_lastSSOResult;
        }
    }

    SSODetectionResult PhasorCalculator::GetLastSSOResult() const
    {
        return m_lastSSOResult;
    }

    void PhasorCalculator::ResetSSODetector()
    {
        try
        {
            if (m_ssoDetector)
            {
                m_ssoDetector->Reset();
            }
            m_lastSSOResult.IsValid = false;
            m_lastSSOResult.IsSSEOccurring = false;
            m_lastSSOResult.DampingRatio = 1.0;
            m_lastSSOResult.OscillationFrequency = 0.0;
            m_lastSSOResult.OscillationAmplitude = 0.0;
            m_lastSSOResult.RiskLevel = SSO_RISK_NONE;
        }
        catch (...)
        {
        }
    }
}
