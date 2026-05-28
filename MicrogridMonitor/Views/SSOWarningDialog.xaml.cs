using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using MicrogridMonitor.Interop;

namespace MicrogridMonitor.Views
{
    public enum SSODialogResult
    {
        Acknowledged,
        EmergencyStop
    }

    public partial class SSOWarningDialog : Window
    {
        public SSODialogResult DialogResultSSO { get; private set; }
        private readonly DispatcherTimer _flashTimer;
        private bool _isFlashing;

        public SSOWarningDialog(SSODetectionData detectionData)
        {
            InitializeComponent();
            UpdateData(detectionData);

            _flashTimer = new DispatcherTimer();
            _flashTimer.Interval = TimeSpan.FromMilliseconds(500);
            _flashTimer.Tick += FlashTimer_Tick;
            _flashTimer.Start();
        }

        private void FlashTimer_Tick(object? sender, EventArgs e)
        {
            _isFlashing = !_isFlashing;
            Background = _isFlashing ? new SolidColorBrush(Color.FromRgb(183, 28, 28)) : new SolidColorBrush(Color.FromRgb(211, 47, 47));
        }

        public void UpdateData(SSODetectionData detectionData)
        {
            DampingRatioText.Text = detectionData.DampingRatio.ToString("F3");
            FrequencyText.Text = $"{detectionData.OscillationFrequency:F1} Hz";
            AmplitudeText.Text = $"{detectionData.OscillationAmplitude:F2} p.u.";

            RiskLevelText.Text = GetRiskLevelText(detectionData.RiskLevel);
            RiskLevelText.Foreground = GetRiskLevelColor(detectionData.RiskLevel);
        }

        private string GetRiskLevelText(int riskLevel)
        {
            return riskLevel switch
            {
                0 => "正常",
                1 => "低风险",
                2 => "中等",
                3 => "高风险",
                4 => "严重",
                _ => "未知"
            };
        }

        private Brush GetRiskLevelColor(int riskLevel)
        {
            return riskLevel switch
            {
                0 => Brushes.LightGreen,
                1 => Brushes.Yellow,
                2 => Brushes.Orange,
                3 => Brushes.Red,
                4 => Brushes.Red,
                _ => Brushes.Gray
            };
        }

        private void AcknowledgeButton_Click(object sender, RoutedEventArgs e)
        {
            _flashTimer.Stop();
            DialogResultSSO = SSODialogResult.Acknowledged;
            DialogResult = true;
            Close();
        }

        private void EmergencyStopButton_Click(object sender, RoutedEventArgs e)
        {
            _flashTimer.Stop();
            var result = MessageBox.Show(
                "确定要执行紧急停机吗？这将切断所有发电机输出！",
                "确认紧急停机",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                DialogResultSSO = SSODialogResult.EmergencyStop;
                DialogResult = true;
                Close();
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _flashTimer.Stop();
            base.OnClosed(e);
        }
    }
}
