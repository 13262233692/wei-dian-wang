#pragma once
#include <cmath>
#include <deque>
#include <algorithm>

namespace PhasorMath
{
    class PhaseLockedLoop
    {
    public:
        PhaseLockedLoop(double sampleRate, double nominalFreq = 50.0);

        void Reset();
        double Update(double measuredPhase);

        double GetPhase() const { return m_estimatedPhase; }
        double GetFrequency() const { return m_estimatedFrequency; }
        bool IsStable() const { return m_isStable; }
        double GetPhaseError() const { return m_phaseError; }

        void SetGains(double kp, double ki, double kd);
        void SetThresholds(double maxPhaseJump, double minAmplitude);
        void SetNominalFrequency(double freq);

    private:
        double m_sampleRate;
        double m_nominalFreq;
        double m_dt;

        double m_kp;
        double m_ki;
        double m_kd;

        double m_estimatedPhase;
        double m_estimatedFrequency;
        double m_phaseError;
        double m_integral;
        double m_prevError;

        double m_maxPhaseJump;
        double m_minAmplitude;
        double m_frequencyBand;

        bool m_isStable;
        int m_stableCount;
        int m_unstableCount;
        int m_stableThreshold;
        int m_unstableThreshold;

        std::deque<double> m_phaseHistory;
        std::deque<double> m_freqHistory;
        static const int HISTORY_SIZE = 10;

        double UnwrapPhase(double newPhase, double prevPhase);
        double MedianFilter(std::deque<double>& history, double newValue);
        void CheckStability();
        double LimitFrequency(double freq);
    };
}
