#include "PLL.h"
#include <numeric>

#ifndef M_PI
#define M_PI 3.14159265358979323846
#endif

namespace PhasorMath
{
    PhaseLockedLoop::PhaseLockedLoop(double sampleRate, double nominalFreq)
        : m_sampleRate(sampleRate)
        , m_nominalFreq(nominalFreq)
        , m_dt(1.0 / sampleRate)
        , m_kp(100.0)
        , m_ki(500.0)
        , m_kd(5.0)
        , m_estimatedPhase(0.0)
        , m_estimatedFrequency(nominalFreq)
        , m_phaseError(0.0)
        , m_integral(0.0)
        , m_prevError(0.0)
        , m_maxPhaseJump(M_PI / 4)
        , m_minAmplitude(10.0)
        , m_frequencyBand(5.0)
        , m_isStable(true)
        , m_stableCount(0)
        , m_unstableCount(0)
        , m_stableThreshold(5)
        , m_unstableThreshold(3)
    {
    }

    void PhaseLockedLoop::Reset()
    {
        m_estimatedPhase = 0.0;
        m_estimatedFrequency = m_nominalFreq;
        m_phaseError = 0.0;
        m_integral = 0.0;
        m_prevError = 0.0;
        m_isStable = true;
        m_stableCount = 0;
        m_unstableCount = 0;
        m_phaseHistory.clear();
        m_freqHistory.clear();
    }

    double PhaseLockedLoop::UnwrapPhase(double newPhase, double prevPhase)
    {
        double diff = newPhase - prevPhase;
        while (diff > M_PI) diff -= 2 * M_PI;
        while (diff < -M_PI) diff += 2 * M_PI;
        return prevPhase + diff;
    }

    double PhaseLockedLoop::MedianFilter(std::deque<double>& history, double newValue)
    {
        history.push_back(newValue);
        if (history.size() > HISTORY_SIZE)
        {
            history.pop_front();
        }

        std::deque<double> sorted = history;
        std::sort(sorted.begin(), sorted.end());
        return sorted[sorted.size() / 2];
    }

    double PhaseLockedLoop::LimitFrequency(double freq)
    {
        double minFreq = m_nominalFreq - m_frequencyBand;
        double maxFreq = m_nominalFreq + m_frequencyBand;
        return std::max(minFreq, std::min(maxFreq, freq));
    }

    void PhaseLockedLoop::CheckStability()
    {
        double phaseJump = std::abs(m_phaseError);
        double freqDeviation = std::abs(m_estimatedFrequency - m_nominalFreq);

        bool currentlyUnstable = (phaseJump > m_maxPhaseJump * 2) ||
                                  (freqDeviation > m_frequencyBand * 0.8) ||
                                  std::isnan(m_estimatedPhase) ||
                                  std::isinf(m_estimatedPhase) ||
                                  std::isnan(m_estimatedFrequency) ||
                                  std::isinf(m_estimatedFrequency);

        if (currentlyUnstable)
        {
            m_unstableCount++;
            m_stableCount = 0;
            if (m_unstableCount >= m_unstableThreshold)
            {
                m_isStable = false;
            }
        }
        else
        {
            m_stableCount++;
            m_unstableCount = 0;
            if (m_stableCount >= m_stableThreshold)
            {
                m_isStable = true;
            }
        }
    }

    double PhaseLockedLoop::Update(double measuredPhase)
    {
        if (std::isnan(measuredPhase) || std::isinf(measuredPhase))
        {
            m_isStable = false;
            m_unstableCount++;
            return m_estimatedPhase;
        }

        double unwrappedMeasured = UnwrapPhase(measuredPhase, m_estimatedPhase);

        m_phaseError = unwrappedMeasured - m_estimatedPhase;

        double absError = std::abs(m_phaseError);
        if (absError > m_maxPhaseJump * 3)
        {
            m_estimatedPhase = unwrappedMeasured;
            m_integral *= 0.5;
            m_isStable = false;
            m_unstableCount++;
            return m_estimatedPhase;
        }

        double filteredError = MedianFilter(m_phaseHistory, m_phaseError);

        m_integral += filteredError * m_dt;
        m_integral = std::max(-10.0, std::min(10.0, m_integral));

        double derivative = (filteredError - m_prevError) / m_dt;
        m_prevError = filteredError;

        double freqCorrection = m_kp * filteredError + m_ki * m_integral + m_kd * derivative;
        double newFreq = m_nominalFreq + freqCorrection / (2 * M_PI);

        newFreq = LimitFrequency(newFreq);
        m_estimatedFrequency = MedianFilter(m_freqHistory, newFreq);

        m_estimatedPhase += 2 * M_PI * m_estimatedFrequency * m_dt;

        while (m_estimatedPhase > M_PI) m_estimatedPhase -= 2 * M_PI;
        while (m_estimatedPhase < -M_PI) m_estimatedPhase += 2 * M_PI;

        CheckStability();

        if (!m_isStable)
        {
            double alpha = 0.1;
            m_estimatedPhase = alpha * unwrappedMeasured + (1 - alpha) * m_estimatedPhase;
        }

        return m_estimatedPhase;
    }

    void PhaseLockedLoop::SetGains(double kp, double ki, double kd)
    {
        m_kp = kp;
        m_ki = ki;
        m_kd = kd;
    }

    void PhaseLockedLoop::SetThresholds(double maxPhaseJump, double minAmplitude)
    {
        m_maxPhaseJump = maxPhaseJump;
        m_minAmplitude = minAmplitude;
    }

    void PhaseLockedLoop::SetNominalFrequency(double freq)
    {
        m_nominalFreq = freq;
    }
}
