#pragma once
#include <complex>
#include <vector>

#ifndef M_PI
#define M_PI 3.14159265358979323846
#endif

namespace PhasorMath
{
    using Complex = std::complex<double>;

    class FFT
    {
    public:
        static void Transform(std::vector<Complex>& data, bool invert);
        static std::vector<Complex> ComputeFFT(const std::vector<double>& input);
        static double ExtractFundamentalPhase(const std::vector<Complex>& fftResult, double sampleRate, double fundamentalFreq);
        static double ExtractFundamentalAmplitude(const std::vector<Complex>& fftResult, double sampleRate, double fundamentalFreq);
    };
}
