#define PHASORLIB_EXPORTS
#include "PhasorLibExports.h"
#include "PhasorCalculator.h"
#include <vector>
#include <new>

using namespace PhasorMath;

static ChannelPhasorData ConvertToData(const ChannelPhasor& phasor)
{
    ChannelPhasorData data;
    data.Amplitude = phasor.Amplitude;
    data.Phase = phasor.Phase;
    data.Frequency = phasor.Frequency;
    data.THD = phasor.THD;
    data.IsValid = phasor.IsValid ? 1 : 0;
    data.IsStable = phasor.IsStable ? 1 : 0;
    return data;
}

static PhaseDifferenceData ConvertToData(const PhaseDifference& diff)
{
    PhaseDifferenceData data;
    data.Channel1Phase = diff.Channel1;
    data.Channel2Phase = diff.Channel2;
    data.Difference = diff.Difference;
    data.IsValid = diff.IsValid ? 1 : 0;
    return data;
}

static SSODetectionData ConvertToData(const SSODetectionResult& result)
{
    SSODetectionData data;
    data.IsSSEOccurring = result.IsSSEOccurring ? 1 : 0;
    data.DampingRatio = result.DampingRatio;
    data.OscillationFrequency = result.OscillationFrequency;
    data.OscillationAmplitude = result.OscillationAmplitude;
    data.RiskLevel = result.RiskLevel;
    data.IsValid = result.IsValid ? 1 : 0;
    return data;
}

extern "C"
{
    PHASORLIB_API void* CreatePhasorCalculator(int sampleRate, double fundamentalFreq, int channelCount)
    {
        try
        {
            return new(std::nothrow) PhasorCalculator(sampleRate, fundamentalFreq, channelCount);
        }
        catch (...)
        {
            return nullptr;
        }
    }

    PHASORLIB_API void DestroyPhasorCalculator(void* calculator)
    {
        try
        {
            delete static_cast<PhasorCalculator*>(calculator);
        }
        catch (...)
        {
        }
    }

    PHASORLIB_API void SetSampleRate(void* calculator, int sampleRate)
    {
        try
        {
            if (calculator)
            {
                static_cast<PhasorCalculator*>(calculator)->SetSampleRate(sampleRate);
            }
        }
        catch (...)
        {
        }
    }

    PHASORLIB_API void SetFundamentalFrequency(void* calculator, double frequency)
    {
        try
        {
            if (calculator)
            {
                static_cast<PhasorCalculator*>(calculator)->SetFundamentalFrequency(frequency);
            }
        }
        catch (...)
        {
        }
    }

    PHASORLIB_API void SetChannelCount(void* calculator, int count)
    {
        try
        {
            if (calculator)
            {
                static_cast<PhasorCalculator*>(calculator)->SetChannelCount(count);
            }
        }
        catch (...)
        {
        }
    }

    PHASORLIB_API void ResetPLL(void* calculator, int channelIndex)
    {
        try
        {
            if (calculator)
            {
                static_cast<PhasorCalculator*>(calculator)->ResetPLL(channelIndex);
            }
        }
        catch (...)
        {
        }
    }

    PHASORLIB_API void ResetAll(void* calculator)
    {
        try
        {
            if (calculator)
            {
                static_cast<PhasorCalculator*>(calculator)->ResetAll();
            }
        }
        catch (...)
        {
        }
    }

    PHASORLIB_API ChannelPhasorData ProcessChannel(void* calculator, double* input, int length, int channelIndex)
    {
        ChannelPhasorData result;
        result.Amplitude = 220.0;
        result.Phase = 0.0;
        result.Frequency = 50.0;
        result.THD = 2.0;
        result.IsValid = 0;
        result.IsStable = 0;

        try
        {
            if (calculator && input && length > 0)
            {
                std::vector<double> inputVec(input, input + length);
                ChannelPhasor phasor = static_cast<PhasorCalculator*>(calculator)->ProcessChannel(inputVec, channelIndex);
                result = ConvertToData(phasor);
            }
        }
        catch (...)
        {
            result.IsValid = 0;
            result.IsStable = 0;
        }

        return result;
    }

    PHASORLIB_API PhaseDifferenceData CalculatePhaseDifference(void* calculator, double* input1, int length1, double* input2, int length2)
    {
        PhaseDifferenceData result;
        result.Channel1Phase = 0.0;
        result.Channel2Phase = 0.0;
        result.Difference = 0.0;
        result.IsValid = 0;

        try
        {
            if (calculator && input1 && input2 && length1 > 0 && length2 > 0)
            {
                std::vector<double> inputVec1(input1, input1 + length1);
                std::vector<double> inputVec2(input2, input2 + length2);
                PhaseDifference diff = static_cast<PhasorCalculator*>(calculator)->CalculatePhaseDifference(inputVec1, inputVec2);
                result = ConvertToData(diff);
            }
        }
        catch (...)
        {
            result.IsValid = 0;
        }

        return result;
    }

    PHASORLIB_API int ProcessMultipleChannels(void* calculator, double** inputs, int* lengths, int channelCount, ChannelPhasorData* results)
    {
        if (!calculator || !inputs || !lengths || !results || channelCount <= 0)
        {
            return 0;
        }

        try
        {
            std::vector<std::vector<double>> inputVecs;
            inputVecs.reserve(channelCount);

            for (int i = 0; i < channelCount; i++)
            {
                if (inputs[i] && lengths[i] > 0)
                {
                    inputVecs.emplace_back(inputs[i], inputs[i] + lengths[i]);
                }
                else
                {
                    inputVecs.emplace_back();
                }
            }

            std::vector<ChannelPhasor> phasors = static_cast<PhasorCalculator*>(calculator)->ProcessMultipleChannels(inputVecs);

            for (size_t i = 0; i < phasors.size() && i < static_cast<size_t>(channelCount); i++)
            {
                results[i] = ConvertToData(phasors[i]);
            }

            return static_cast<int>(phasors.size());
        }
        catch (...)
        {
            return 0;
        }
    }

    PHASORLIB_API int CalculateAllPhaseDifferences(void* calculator, double** inputs, int* lengths, int channelCount, PhaseDifferenceData* results)
    {
        if (!calculator || !inputs || !lengths || !results || channelCount <= 0)
        {
            return 0;
        }

        try
        {
            std::vector<std::vector<double>> inputVecs;
            inputVecs.reserve(channelCount);

            for (int i = 0; i < channelCount; i++)
            {
                if (inputs[i] && lengths[i] > 0)
                {
                    inputVecs.emplace_back(inputs[i], inputs[i] + lengths[i]);
                }
                else
                {
                    inputVecs.emplace_back();
                }
            }

            std::vector<PhaseDifference> differences = static_cast<PhasorCalculator*>(calculator)->CalculateAllPhaseDifferences(inputVecs);

            int maxResults = channelCount * (channelCount - 1) / 2;
            for (size_t i = 0; i < differences.size() && i < static_cast<size_t>(maxResults); i++)
            {
                results[i] = ConvertToData(differences[i]);
            }

            return static_cast<int>(differences.size());
        }
        catch (...)
        {
            return 0;
        }
    }

    PHASORLIB_API int IsChannelStable(void* calculator, int channelIndex)
    {
        try
        {
            if (calculator)
            {
                return static_cast<PhasorCalculator*>(calculator)->IsChannelStable(channelIndex) ? 1 : 0;
            }
        }
        catch (...)
        {
        }
        return 0;
    }

    PHASORLIB_API double GetChannelFrequency(void* calculator, int channelIndex)
    {
        try
        {
            if (calculator)
            {
                return static_cast<PhasorCalculator*>(calculator)->GetChannelFrequency(channelIndex);
            }
        }
        catch (...)
        {
        }
        return 50.0;
    }

    PHASORLIB_API SSODetectionData AnalyzeSSO(void* calculator, double* input, int length)
    {
        SSODetectionData result;
        result.IsSSEOccurring = 0;
        result.DampingRatio = 1.0;
        result.OscillationFrequency = 0.0;
        result.OscillationAmplitude = 0.0;
        result.RiskLevel = 0;
        result.IsValid = 0;

        try
        {
            if (calculator && input && length > 0)
            {
                std::vector<double> inputVec(input, input + length);
                SSODetectionResult ssoResult = static_cast<PhasorCalculator*>(calculator)->AnalyzeSSO(inputVec);
                result = ConvertToData(ssoResult);
            }
        }
        catch (...)
        {
            result.IsValid = 0;
        }

        return result;
    }

    PHASORLIB_API SSODetectionData GetLastSSOResult(void* calculator)
    {
        SSODetectionData result;
        result.IsSSEOccurring = 0;
        result.DampingRatio = 1.0;
        result.OscillationFrequency = 0.0;
        result.OscillationAmplitude = 0.0;
        result.RiskLevel = 0;
        result.IsValid = 0;

        try
        {
            if (calculator)
            {
                SSODetectionResult ssoResult = static_cast<PhasorCalculator*>(calculator)->GetLastSSOResult();
                result = ConvertToData(ssoResult);
            }
        }
        catch (...)
        {
            result.IsValid = 0;
        }

        return result;
    }

    PHASORLIB_API void ResetSSODetector(void* calculator)
    {
        try
        {
            if (calculator)
            {
                static_cast<PhasorCalculator*>(calculator)->ResetSSODetector();
            }
        }
        catch (...)
        {
        }
    }
}
