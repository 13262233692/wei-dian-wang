#pragma once

#ifdef PHASORLIB_EXPORTS
#define PHASORLIB_API __declspec(dllexport)
#else
#define PHASORLIB_API __declspec(dllimport)
#endif

struct ChannelPhasorData
{
    double Amplitude;
    double Phase;
    double Frequency;
    double THD;
    int IsValid;
    int IsStable;
};

struct PhaseDifferenceData
{
    double Channel1Phase;
    double Channel2Phase;
    double Difference;
    int IsValid;
};

struct SSODetectionData
{
    int IsSSEOccurring;
    double DampingRatio;
    double OscillationFrequency;
    double OscillationAmplitude;
    int RiskLevel;
    int IsValid;
};

extern "C"
{
    PHASORLIB_API void* CreatePhasorCalculator(int sampleRate, double fundamentalFreq, int channelCount);
    PHASORLIB_API void DestroyPhasorCalculator(void* calculator);

    PHASORLIB_API void SetSampleRate(void* calculator, int sampleRate);
    PHASORLIB_API void SetFundamentalFrequency(void* calculator, double frequency);
    PHASORLIB_API void SetChannelCount(void* calculator, int count);
    PHASORLIB_API void ResetPLL(void* calculator, int channelIndex);
    PHASORLIB_API void ResetAll(void* calculator);

    PHASORLIB_API ChannelPhasorData ProcessChannel(void* calculator, double* input, int length, int channelIndex);
    PHASORLIB_API PhaseDifferenceData CalculatePhaseDifference(void* calculator, double* input1, int length1, double* input2, int length2);

    PHASORLIB_API int ProcessMultipleChannels(void* calculator, double** inputs, int* lengths, int channelCount, ChannelPhasorData* results);
    PHASORLIB_API int CalculateAllPhaseDifferences(void* calculator, double** inputs, int* lengths, int channelCount, PhaseDifferenceData* results);

    PHASORLIB_API int IsChannelStable(void* calculator, int channelIndex);
    PHASORLIB_API double GetChannelFrequency(void* calculator, int channelIndex);

    PHASORLIB_API SSODetectionData AnalyzeSSO(void* calculator, double* input, int length);
    PHASORLIB_API SSODetectionData GetLastSSOResult(void* calculator);
    PHASORLIB_API void ResetSSODetector(void* calculator);
}
