using System.ComponentModel;
using System.Windows.Media;

namespace MicrogridMonitor.Models
{
    public class ChannelPhasor : INotifyPropertyChanged
    {
        private double _amplitude;
        private double _phase;
        private double _frequency;
        private double _thd;
        private string _name = string.Empty;
        private Brush _color = Brushes.White;

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        public double Amplitude
        {
            get => _amplitude;
            set { _amplitude = value; OnPropertyChanged(nameof(Amplitude)); }
        }

        public double Phase
        {
            get => _phase;
            set { _phase = value; OnPropertyChanged(nameof(Phase)); }
        }

        public double Frequency
        {
            get => _frequency;
            set { _frequency = value; OnPropertyChanged(nameof(Frequency)); }
        }

        public double THD
        {
            get => _thd;
            set { _thd = value; OnPropertyChanged(nameof(THD)); }
        }

        public Brush Color
        {
            get => _color;
            set { _color = value; OnPropertyChanged(nameof(Color)); }
        }

        public double PhaseDegrees => Phase * 180.0 / Math.PI;

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
