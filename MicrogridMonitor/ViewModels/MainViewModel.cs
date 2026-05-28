using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using MicrogridMonitor.Interop;
using MicrogridMonitor.Models;
using MicrogridMonitor.Services;
using MicrogridMonitor.Views;

namespace MicrogridMonitor.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly PhasorCalculator _phasorCalculator;
        private readonly DispatcherTimer _updateTimer;
        private readonly DispatcherTimer _controlTimer;
        private readonly FrequencyController _frequencyController;
        private readonly object _updateLock = new object();

        private int _sampleRate = 10000;
        private int _samplesPerFrame = 1024;
        private double _systemFrequency = 50.0;
        private double _loadPercentage = 50.0;
        private bool _isSimulationRunning = true;
        private double _lastUpdateTime;
        private int _consecutiveErrorCount = 0;
        private const int MaxConsecutiveErrors = 10;

        public ObservableCollection<ChannelPhasor> VoltagePhasors { get; }
        public ObservableCollection<ChannelPhasor> CurrentPhasors { get; }
        public ObservableCollection<VirtualGenerator> Generators { get; }
        public FrequencyController FrequencyController => _frequencyController;

        private bool _isInIslandMode;
        public bool IsInIslandMode
        {
            get => _isInIslandMode;
            set
            {
                if (_isInIslandMode != value)
                {
                    _isInIslandMode = value;
                    OnPropertyChanged(nameof(IsInIslandMode));
                    HandleModeTransition();
                }
            }
        }

        private bool _isSSOWarningActive;
        public bool IsSSOWarningActive
        {
            get => _isSSOWarningActive;
            private set
            {
                _isSSOWarningActive = value;
                OnPropertyChanged(nameof(IsSSOWarningActive));
            }
        }

        private double _currentDampingRatio = 1.0;
        public double CurrentDampingRatio
        {
            get => _currentDampingRatio;
            private set
            {
                _currentDampingRatio = value;
                OnPropertyChanged(nameof(CurrentDampingRatio));
            }
        }

        private double _currentSSOFrequency = 0.0;
        public double CurrentSSOFrequency
        {
            get => _currentSSOFrequency;
            private set
            {
                _currentSSOFrequency = value;
                OnPropertyChanged(nameof(CurrentSSOFrequency));
            }
        }

        private int _currentSSORiskLevel = 0;
        public int CurrentSSORiskLevel
        {
            get => _currentSSORiskLevel;
            private set
            {
                _currentSSORiskLevel = value;
                OnPropertyChanged(nameof(CurrentSSORiskLevel));
                OnPropertyChanged(nameof(SSORiskLevelText));
            }
        }

        public string SSORiskLevelText => GetRiskLevelText(_currentSSORiskLevel);

        private string _statusMessage = "系统运行正常";
        public string StatusMessage
        {
            get => _statusMessage;
            set { _statusMessage = value; OnPropertyChanged(nameof(StatusMessage)); }
        }

        private System.Windows.Media.Brush _statusColor = System.Windows.Media.Brushes.Green;
        public System.Windows.Media.Brush StatusColor
        {
            get => _statusColor;
            set { _statusColor = value; OnPropertyChanged(nameof(StatusColor)); }
        }

        public int SampleRate
        {
            get => _sampleRate;
            set { _sampleRate = value; OnPropertyChanged(nameof(SampleRate)); }
        }

        public int SamplesPerFrame
        {
            get => _samplesPerFrame;
            set { _samplesPerFrame = value; OnPropertyChanged(nameof(SamplesPerFrame)); }
        }

        public double SystemFrequency
        {
            get => _systemFrequency;
            set
            {
                double safeValue = DataValidator.ClampValue(value, 47.0, 52.0, 50.0);
                _systemFrequency = safeValue;
                OnPropertyChanged(nameof(SystemFrequency));
            }
        }

        public double LoadPercentage
        {
            get => _loadPercentage;
            set
            {
                _loadPercentage = Math.Clamp(value, 0, 100);
                OnPropertyChanged(nameof(LoadPercentage));
            }
        }

        public bool IsSimulationRunning
        {
            get => _isSimulationRunning;
            set { _isSimulationRunning = value; OnPropertyChanged(nameof(IsSimulationRunning)); }
        }

        private double _totalPower;
        public double TotalPower
        {
            get => _totalPower;
            set { _totalPower = value; OnPropertyChanged(nameof(TotalPower)); }
        }

        private double _averageFrequency;
        public double AverageFrequency
        {
            get => _averageFrequency;
            set { _averageFrequency = value; OnPropertyChanged(nameof(AverageFrequency)); }
        }

        public MainViewModel()
        {
            int totalChannels = 16;
            _phasorCalculator = new PhasorCalculator(SampleRate, SystemFrequency, totalChannels);
            _frequencyController = new FrequencyController();

            VoltagePhasors = new ObservableCollection<ChannelPhasor>
            {
                new() { Name = "Va", Color = System.Windows.Media.Brushes.Red },
                new() { Name = "Vb", Color = System.Windows.Media.Brushes.Green },
                new() { Name = "Vc", Color = System.Windows.Media.Brushes.Blue },
                new() { Name = "Gen1", Color = System.Windows.Media.Brushes.Orange },
                new() { Name = "Gen2", Color = System.Windows.Media.Brushes.Purple },
                new() { Name = "Gen3", Color = System.Windows.Media.Brushes.Cyan }
            };

            CurrentPhasors = new ObservableCollection<ChannelPhasor>
            {
                new() { Name = "Ia", Color = System.Windows.Media.Brushes.LightPink },
                new() { Name = "Ib", Color = System.Windows.Media.Brushes.LightGreen },
                new() { Name = "Ic", Color = System.Windows.Media.Brushes.LightBlue }
            };

            Generators = new ObservableCollection<VirtualGenerator>
            {
                new() { Name = "发电机 #1", RatedPower = 100, CurrentPower = 40 },
                new() { Name = "发电机 #2", RatedPower = 150, CurrentPower = 60 },
                new() { Name = "发电机 #3", RatedPower = 100, CurrentPower = 50 }
            };

            _lastUpdateTime = DateTime.Now.TimeOfDay.TotalSeconds;

            _updateTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(50)
            };
            _updateTimer.Tick += UpdateTimer_Tick;

            _controlTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(100)
            };
            _controlTimer.Tick += ControlTimer_Tick;

            _updateTimer.Start();
            _controlTimer.Start();
        }

        private void HandleModeTransition()
        {
            try
            {
                StatusMessage = IsInIslandMode ? "切换到孤岛模式..." : "切换到并网模式...";
                StatusColor = System.Windows.Media.Brushes.Yellow;

                _phasorCalculator.ResetAll();

                System.Threading.Tasks.Task.Delay(500).ContinueWith(t =>
                {
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        StatusMessage = IsInIslandMode ? "孤岛模式运行中" : "并网模式运行中";
                        StatusColor = System.Windows.Media.Brushes.Green;
                        _consecutiveErrorCount = 0;
                    });
                });
            }
            catch (Exception ex)
            {
                StatusMessage = $"模式切换失败: {ex.Message}";
                StatusColor = System.Windows.Media.Brushes.Red;
            }
        }

        private void UpdateTimer_Tick(object? sender, EventArgs e)
        {
            if (!IsSimulationRunning) return;

            lock (_updateLock)
            {
                try
                {
                    double currentTime = DateTime.Now.TimeOfDay.TotalSeconds;
                    double dt = currentTime - _lastUpdateTime;
                    _lastUpdateTime = currentTime;

                    dt = Math.Clamp(dt, 0.001, 0.1);

                    UpdateSystemFrequency(dt);
                    ProcessSignals();
                    UpdateGeneratorStates(dt);
                    CalculateTotalPower();
                    UpdateAverageFrequency();

                    _consecutiveErrorCount = 0;
                }
                catch (Exception ex)
                {
                    _consecutiveErrorCount++;
                    HandleUpdateError(ex);
                }
            }
        }

        private void HandleUpdateError(Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Update error: {ex.Message}");

            if (_consecutiveErrorCount >= MaxConsecutiveErrors)
            {
                StatusMessage = $"检测到连续错误，执行恢复...";
                StatusColor = System.Windows.Media.Brushes.Orange;

                try
                {
                    _phasorCalculator.ResetAll();
                    _consecutiveErrorCount = 0;

                    System.Threading.Tasks.Task.Delay(1000).ContinueWith(t =>
                    {
                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            StatusMessage = "系统已恢复正常";
                            StatusColor = System.Windows.Media.Brushes.Green;
                        });
                    });
                }
                catch
                {
                    StatusMessage = "系统严重错误，请重启应用";
                    StatusColor = System.Windows.Media.Brushes.Red;
                }
            }
        }

        private void ControlTimer_Tick(object? sender, EventArgs e)
        {
            if (!IsSimulationRunning || !_frequencyController.ControlEnabled) return;

            try
            {
                double dt = 0.1;
                double safeFrequency = DataValidator.ClampValue(SystemFrequency, 47.5, 51.5, 50.0);
                double controlOutput = _frequencyController.ComputeControlOutput(safeFrequency, dt);

                if (DataValidator.IsValidValue(controlOutput))
                {
                    _frequencyController.DistributePowerToGenerators(controlOutput, Generators);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Control error: {ex.Message}");
            }
        }

        private void UpdateSystemFrequency(double dt)
        {
            try
            {
                double loadEffect = (LoadPercentage - 50) * 0.002;
                double generatorEffect = Generators.Where(g => g.IsOnline)
                    .Sum(g => (g.CurrentPower - g.RatedPower * 0.5) * 0.0005);

                double targetFrequency = 50.0 - loadEffect + generatorEffect;

                if (IsInIslandMode)
                {
                    targetFrequency += (System.Random.Shared.NextDouble() - 0.5) * 0.1;
                }

                double newFreq = SystemFrequency + (targetFrequency - SystemFrequency) * 2.0 * dt;
                SystemFrequency = newFreq;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Frequency update error: {ex.Message}");
            }
        }

        private void ProcessSignals()
        {
            try
            {
                int voltageChannelCount = VoltagePhasors.Count;
                int currentChannelCount = CurrentPhasors.Count;
                int totalChannelCount = voltageChannelCount + currentChannelCount;

                double[][] allSignals = SignalGenerator.GenerateMultiChannelSignals(
                    totalChannelCount, 220, SystemFrequency, SamplesPerFrame, SampleRate, 0.02);

                double[][] voltageSignals = allSignals.Take(voltageChannelCount).ToArray();
                double[][] currentSignals = allSignals.Skip(voltageChannelCount).ToArray();

                ChannelPhasorData[] voltageResults = _phasorCalculator.ProcessMultipleChannels(voltageSignals);
                ChannelPhasorData[] currentResults = _phasorCalculator.ProcessMultipleChannels(currentSignals);

                double phaseOffset = 0.52;

                for (int i = 0; i < voltageResults.Length && i < VoltagePhasors.Count; i++)
                {
                    var result = voltageResults[i];
                    if (result.IsValid != 0)
                    {
                        VoltagePhasors[i].Amplitude = DataValidator.ClampValue(result.Amplitude, 0.1, 1000.0, 220.0);
                        VoltagePhasors[i].Phase = DataValidator.SafePhase(result.Phase);
                        VoltagePhasors[i].Frequency = DataValidator.ClampValue(result.Frequency, 47.0, 52.0, 50.0);
                        VoltagePhasors[i].THD = DataValidator.ClampValue(result.THD, 0.0, 50.0, 2.0);
                    }
                }

                for (int i = 0; i < currentResults.Length && i < CurrentPhasors.Count; i++)
                {
                    var result = currentResults[i];
                    if (result.IsValid != 0)
                    {
                        double safeAmplitude = DataValidator.ClampValue(result.Amplitude * 0.45, 0.01, 500.0, 100.0);
                        double safePhase = DataValidator.SafePhase(result.Phase - phaseOffset);

                        CurrentPhasors[i].Amplitude = safeAmplitude;
                        CurrentPhasors[i].Phase = safePhase;
                        CurrentPhasors[i].Frequency = DataValidator.ClampValue(result.Frequency, 47.0, 52.0, 50.0);
                        CurrentPhasors[i].THD = DataValidator.ClampValue(result.THD + 1.5, 0.0, 50.0, 3.0);
                    }
                }

                if (allSignals.Length > 0)
                {
                    ProcessSSO(allSignals[0]);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Signal processing error: {ex.Message}");
                throw;
            }
        }

        private void UpdateGeneratorStates(double dt)
        {
            try
            {
                foreach (var generator in Generators)
                {
                    generator.UpdateState(SystemFrequency, dt);

                    if (!DataValidator.IsValidValue(generator.Frequency))
                    {
                        generator.Frequency = 50.0;
                    }
                    if (!DataValidator.IsValidValue(generator.CurrentPower))
                    {
                        generator.CurrentPower = generator.RatedPower * 0.5;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Generator update error: {ex.Message}");
            }
        }

        private void CalculateTotalPower()
        {
            try
            {
                double total = Generators.Where(g => g.IsOnline).Sum(g => g.CurrentPower);
                TotalPower = DataValidator.IsValidValue(total) ? total : 0.0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Power calculation error: {ex.Message}");
                TotalPower = 0.0;
            }
        }

        private void UpdateAverageFrequency()
        {
            try
            {
                var onlineGenerators = Generators.Where(g => g.IsOnline).ToList();
                if (onlineGenerators.Count > 0)
                {
                    double avg = onlineGenerators.Average(g => g.Frequency);
                    AverageFrequency = DataValidator.ClampValue(avg, 47.0, 52.0, 50.0);
                }
                else
                {
                    AverageFrequency = SystemFrequency;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Frequency average error: {ex.Message}");
                AverageFrequency = 50.0;
            }
        }

        public void ToggleSimulation()
        {
            IsSimulationRunning = !IsSimulationRunning;
        }

        public void SetIslandMode(bool isIslandMode)
        {
            IsInIslandMode = isIslandMode;
        }

        public void ResetSimulation()
        {
            try
            {
                SystemFrequency = 50.0;
                LoadPercentage = 50.0;
                _frequencyController.ResetIntegrator();
                _phasorCalculator.ResetAll();
                _consecutiveErrorCount = 0;

                double initialPower = 50.0;
                foreach (var generator in Generators)
                {
                    generator.CurrentPower = initialPower;
                    generator.Frequency = 50.0;
                    generator.Voltage = 220.0;
                    generator.IsOnline = true;
                }

                IsSSOWarningActive = false;
                CurrentDampingRatio = 1.0;
                CurrentSSOFrequency = 0.0;
                CurrentSSORiskLevel = 0;

                StatusMessage = "系统已重置";
                StatusColor = System.Windows.Media.Brushes.Green;
            }
            catch (Exception ex)
            {
                StatusMessage = $"重置失败: {ex.Message}";
                StatusColor = System.Windows.Media.Brushes.Red;
            }
        }

        private void ProcessSSO(double[] signal)
        {
            try
            {
                if (signal == null || signal.Length < 64)
                {
                    return;
                }

                SSODetectionData result = _phasorCalculator.AnalyzeSSO(signal);

                if (result.IsValid != 0)
                {
                    CurrentDampingRatio = result.DampingRatio;
                    CurrentSSOFrequency = result.OscillationFrequency;
                    CurrentSSORiskLevel = result.RiskLevel;

                    if (result.IsSSEOccurring != 0 && !IsSSOWarningActive)
                    {
                        if (result.RiskLevel >= (int)SSORiskLevel.High)
                        {
                            IsSSOWarningActive = true;
                            ShowSSOWarning(result);
                        }
                    }
                    else if (result.IsSSEOccurring == 0 && IsSSOWarningActive)
                    {
                        if (result.RiskLevel <= (int)SSORiskLevel.Low)
                        {
                            IsSSOWarningActive = false;
                        }
                    }

                    if (result.RiskLevel >= (int)SSORiskLevel.Medium)
                    {
                        StatusMessage = $"SSO 预警: 阻尼比={result.DampingRatio:F3}, 频率={result.OscillationFrequency:F1}Hz, 风险等级={GetRiskLevelText(result.RiskLevel)}";
                        StatusColor = result.RiskLevel >= (int)SSORiskLevel.High
                            ? System.Windows.Media.Brushes.Red
                            : System.Windows.Media.Brushes.Orange;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SSO processing error: {ex.Message}");
            }
        }

        private void ShowSSOWarning(SSODetectionData detectionData)
        {
            try
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    var dialog = new SSOWarningDialog(detectionData);
                    bool? dialogResult = dialog.ShowDialog();

                    if (dialogResult == true)
                    {
                        HandleSSODialogResult(dialog.DialogResultSSO);
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SSO warning dialog error: {ex.Message}");
            }
        }

        private void HandleSSODialogResult(SSODialogResult result)
        {
            switch (result)
            {
                case SSODialogResult.Acknowledged:
                    StatusMessage = "操作员已确认 SSO 预警，正在采取措施...";
                    StatusColor = System.Windows.Media.Brushes.Orange;
                    _phasorCalculator.ResetSSODetector();
                    break;

                case SSODialogResult.EmergencyStop:
                    StatusMessage = "执行紧急停机！";
                    StatusColor = System.Windows.Media.Brushes.Red;
                    EmergencyStop();
                    break;
            }
        }

        private void EmergencyStop()
        {
            try
            {
                IsSimulationRunning = false;

                foreach (var generator in Generators)
                {
                    generator.IsOnline = false;
                    generator.CurrentPower = 0;
                }

                _phasorCalculator.ResetAll();

                MessageBox.Show(
                    "系统已执行紧急停机！请检查设备状态后手动恢复。",
                    "紧急停机完成",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Emergency stop error: {ex.Message}");
            }
        }

        private string GetRiskLevelText(int riskLevel)
        {
            return riskLevel switch
            {
                (int)SSORiskLevel.None => "正常",
                (int)SSORiskLevel.Low => "低风险",
                (int)SSORiskLevel.Medium => "中等",
                (int)SSORiskLevel.High => "高风险",
                (int)SSORiskLevel.Critical => "严重",
                _ => "未知"
            };
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public void Dispose()
        {
            try
            {
                _updateTimer.Stop();
                _controlTimer.Stop();
                _phasorCalculator.Dispose();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Dispose error: {ex.Message}");
            }
        }
    }
}
