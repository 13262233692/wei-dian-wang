using System;

namespace MicrogridMonitor.Services
{
    public static class SignalGenerator
    {
        private static readonly Random _random = new Random();

        public static double[] GenerateSineWave(double amplitude, double frequency, double phase, int sampleCount, int sampleRate)
        {
            double[] result = new double[sampleCount];
            double dt = 1.0 / sampleRate;

            for (int i = 0; i < sampleCount; i++)
            {
                double t = i * dt;
                result[i] = amplitude * Math.Sin(2 * Math.PI * frequency * t + phase);
            }

            return result;
        }

        public static double[] GenerateNoisySineWave(double amplitude, double frequency, double phase, int sampleCount, int sampleRate, double noiseLevel = 0.01)
        {
            double[] result = GenerateSineWave(amplitude, frequency, phase, sampleCount, sampleRate);

            for (int i = 0; i < sampleCount; i++)
            {
                double noise = (_random.NextDouble() - 0.5) * 2 * noiseLevel * amplitude;
                result[i] += noise;
            }

            return result;
        }

        public static double[] GenerateThreePhaseVoltage(double amplitude, double frequency, int sampleCount, int sampleRate, double noiseLevel = 0.01, double unbalanceFactor = 0.0)
        {
            double[] result = new double[sampleCount * 3];
            double dt = 1.0 / sampleRate;

            double[] amplitudes = new double[3];
            amplitudes[0] = amplitude * (1 + unbalanceFactor * (_random.NextDouble() - 0.5));
            amplitudes[1] = amplitude * (1 + unbalanceFactor * (_random.NextDouble() - 0.5));
            amplitudes[2] = amplitude * (1 + unbalanceFactor * (_random.NextDouble() - 0.5));

            for (int i = 0; i < sampleCount; i++)
            {
                double t = i * dt;
                for (int ch = 0; ch < 3; ch++)
                {
                    double phase = -2 * Math.PI * ch / 3;
                    double harmonicContent = 0.0;
                    for (int h = 3; h <= 15; h += 2)
                    {
                        harmonicContent += 0.05 * amplitude * Math.Sin(2 * Math.PI * h * frequency * t + h * phase) / h;
                    }

                    double noise = (_random.NextDouble() - 0.5) * 2 * noiseLevel * amplitude;
                    result[i * 3 + ch] = amplitudes[ch] * Math.Sin(2 * Math.PI * frequency * t + phase) + harmonicContent + noise;
                }
            }

            return result;
        }

        public static double[][] GenerateMultiChannelSignals(int channelCount, double baseAmplitude, double frequency, int sampleCount, int sampleRate, double noiseLevel = 0.01)
        {
            double[][] result = new double[channelCount][];
            double phaseStep = 2 * Math.PI / channelCount;

            for (int ch = 0; ch < channelCount; ch++)
            {
                double amplitude = baseAmplitude * (0.95 + 0.1 * _random.NextDouble());
                double phase = ch * phaseStep + 0.1 * (_random.NextDouble() - 0.5);
                result[ch] = GenerateNoisySineWave(amplitude, frequency, phase, sampleCount, sampleRate, noiseLevel);
            }

            return result;
        }
    }
}
