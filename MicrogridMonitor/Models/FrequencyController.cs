using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;

namespace MicrogridMonitor.Models
{
    public class FrequencyController : INotifyPropertyChanged
    {
        private double _kp = 1.0;
        private double _ki = 0.5;
        private double _kd = 0.1;
        private double _frequencySetpoint = 50.0;
        private double _integral = 0.0;
        private double _previousError = 0.0;
        private double _maxOutput = 100.0;
        private double _minOutput = -100.0;
        private bool _controlEnabled = true;

        public double Kp
        {
            get => _kp;
            set { _kp = value; OnPropertyChanged(nameof(Kp)); }
        }

        public double Ki
        {
            get => _ki;
            set { _ki = value; OnPropertyChanged(nameof(Ki)); }
        }

        public double Kd
        {
            get => _kd;
            set { _kd = value; OnPropertyChanged(nameof(Kd)); }
        }

        public double FrequencySetpoint
        {
            get => _frequencySetpoint;
            set { _frequencySetpoint = value; OnPropertyChanged(nameof(FrequencySetpoint)); }
        }

        public double MaxOutput
        {
            get => _maxOutput;
            set { _maxOutput = value; OnPropertyChanged(nameof(MaxOutput)); }
        }

        public double MinOutput
        {
            get => _minOutput;
            set { _minOutput = value; OnPropertyChanged(nameof(MinOutput)); }
        }

        public bool ControlEnabled
        {
            get => _controlEnabled;
            set { _controlEnabled = value; OnPropertyChanged(nameof(ControlEnabled)); }
        }

        public double ComputeControlOutput(double measuredFrequency, double dt)
        {
            if (!ControlEnabled) return 0.0;

            double error = FrequencySetpoint - measuredFrequency;

            _integral += error * dt;
            _integral = Math.Clamp(_integral, -10.0, 10.0);

            double derivative = (error - _previousError) / dt;
            _previousError = error;

            double output = Kp * error + Ki * _integral + Kd * derivative;

            return Math.Clamp(output, MinOutput, MaxOutput);
        }

        public void DistributePowerToGenerators(double controlOutput, ObservableCollection<VirtualGenerator> generators)
        {
            var onlineGenerators = generators.Where(g => g.IsOnline).ToList();
            if (onlineGenerators.Count == 0) return;

            double totalCapacity = onlineGenerators.Sum(g => g.RatedPower);
            double totalAdjustment = controlOutput;

            foreach (var generator in onlineGenerators)
            {
                double share = generator.RatedPower / totalCapacity;
                double adjustment = totalAdjustment * share;
                double newPower = generator.CurrentPower + adjustment;
                generator.CurrentPower = Math.Clamp(newPower, 0, generator.RatedPower);
            }
        }

        public void ResetIntegrator()
        {
            _integral = 0.0;
            _previousError = 0.0;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
