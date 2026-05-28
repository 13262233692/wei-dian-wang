using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using MicrogridMonitor.ViewModels;

namespace MicrogridMonitor
{
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new MainViewModel();
            DataContext = _viewModel;
            Closed += MainWindow_Closed;
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            _viewModel.Dispose();
        }

        private void ToggleSimulation_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.ToggleSimulation();
        }

        private void ResetSimulation_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.ResetSimulation();
        }

        private void IslandMode_Checked(object sender, RoutedEventArgs e)
        {
            _viewModel.SetIslandMode(true);
        }

        private void IslandMode_Unchecked(object sender, RoutedEventArgs e)
        {
            _viewModel.SetIslandMode(false);
        }
    }

    public class BooleanToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isOnline)
            {
                return isOnline ? Brushes.Green : Brushes.Red;
            }
            return Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class PhaseToStringConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double phase)
            {
                double degrees = phase * 180.0 / Math.PI;
                return degrees.ToString("F1", culture);
            }
            return "0.0";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class FrequencyColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double freq)
            {
                double deviation = Math.Abs(freq - 50.0);
                if (deviation <= 0.2)
                    return Brushes.Green;
                if (deviation <= 0.5)
                    return Brushes.Yellow;
                return Brushes.Red;
            }
            return Brushes.White;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
