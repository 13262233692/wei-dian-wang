using System;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace MicrogridMonitor.Models
{
    public class VirtualGenerator : INotifyPropertyChanged
    {
        private double _ratedPower = 100.0;
        private double _currentPower = 50.0;
        private double _frequency = 50.0;
        private double _voltage = 220.0;
        private double _droopCoefficient = 0.05;
        private double _frequencySetpoint = 50.0;
        private double _voltageSetpoint = 220.0;
        private bool _isOnline = true;
        private string _name = string.Empty;

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        public double RatedPower
        {
            get => _ratedPower;
            set { _ratedPower = value; OnPropertyChanged(nameof(RatedPower)); }
        }

        public double CurrentPower
        {
            get => _currentPower;
            set { _currentPower = value; OnPropertyChanged(nameof(CurrentPower)); OnPropertyChanged(nameof(PowerPercentage)); }
        }

        public double PowerPercentage => (CurrentPower / RatedPower) * 100.0;

        public double Frequency
        {
            get => _frequency;
            set { _frequency = value; OnPropertyChanged(nameof(Frequency)); OnPropertyChanged(nameof(FrequencyDeviation)); }
        }

        public double FrequencyDeviation => Frequency - FrequencySetpoint;

        public double Voltage
        {
            get => _voltage;
            set { _voltage = value; OnPropertyChanged(nameof(Voltage)); OnPropertyChanged(nameof(VoltageDeviation)); }
        }

        public double VoltageDeviation => Voltage - VoltageSetpoint;

        public double DroopCoefficient
        {
            get => _droopCoefficient;
            set { _droopCoefficient = value; OnPropertyChanged(nameof(DroopCoefficient)); }
        }

        public double FrequencySetpoint
        {
            get => _frequencySetpoint;
            set { _frequencySetpoint = value; OnPropertyChanged(nameof(FrequencySetpoint)); OnPropertyChanged(nameof(FrequencyDeviation)); }
        }

        public double VoltageSetpoint
        {
            get => _voltageSetpoint;
            set { _voltageSetpoint = value; OnPropertyChanged(nameof(VoltageSetpoint)); OnPropertyChanged(nameof(VoltageDeviation)); }
        }

        public bool IsOnline
        {
            get => _isOnline;
            set { _isOnline = value; OnPropertyChanged(nameof(IsOnline)); }
        }

        public void ApplyFrequencyCompensation(double frequencyError)
        {
            double powerAdjustment = -frequencyError / DroopCoefficient * RatedPower / 100.0;
            double newPower = CurrentPower + powerAdjustment;
            CurrentPower = Math.Clamp(newPower, 0, RatedPower);
        }

        public void UpdateState(double systemFrequency, double dt)
        {
            if (!IsOnline) return;

            double frequencyError = frequencyError - FrequencySetpoint;
            double naturalResponse = -frequencyError * 2.0 * dt;

            Frequency += naturalResponse;
            Frequency = Math.Clamp(Frequency, 47.0, 52.0);
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
