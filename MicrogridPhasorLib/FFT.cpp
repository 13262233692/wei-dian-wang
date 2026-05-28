#include "FFT.h"
#include <algorithm>

namespace PhasorMath
{
    void FFT::Transform(std::vector<Complex>& data, bool invert)
    {
        int n = data.size();
        if (n <= 1) return;

        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; j & bit; bit >>= 1)
                j ^= bit;
            j ^= bit;

            if (i < j)
                std::swap(data[i], data[j]);
        }

        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = 2 * M_PI / len * (invert ? -1 : 1);
            Complex wlen(cos(ang), sin(ang));
            for (int i = 0; i < n; i += len)
            {
                Complex w(1);
                for (int j = 0; j < len / 2; j++)
                {
                    Complex u = data[i + j];
                    Complex v = data[i + j + len / 2] * w;
                    data[i + j] = u + v;
                    data[i + j + len / 2] = u - v;
                    w *= wlen;
                }
            }
        }

        if (invert)
        {
            for (Complex& x : data)
                x /= n;
        }
    }

    std::vector<Complex> FFT::ComputeFFT(const std::vector<double>& input)
    {
        std::vector<Complex> data(input.begin(), input.end());
        Transform(data, false);
        return data;
    }

    double FFT::ExtractFundamentalPhase(const std::vector<Complex>& fftResult, double sampleRate, double fundamentalFreq)
    {
        int n = fftResult.size();
        int binIndex = static_cast<int>(std::round(fundamentalFreq * n / sampleRate));
        if (binIndex < 0 || binIndex >= n / 2)
            return 0.0;

        Complex value = fftResult[binIndex];
        return std::arg(value);
    }

    double FFT::ExtractFundamentalAmplitude(const std::vector<Complex>& fftResult, double sampleRate, double fundamentalFreq)
    {
        int n = fftResult.size();
        int binIndex = static_cast<int>(std::round(fundamentalFreq * n / sampleRate));
        if (binIndex < 0 || binIndex >= n / 2)
            return 0.0;

        Complex value = fftResult[binIndex];
        return 2.0 * std::abs(value) / n;
    }
}
