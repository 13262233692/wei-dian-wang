# 微电网相量监测与频率补偿系统

基于 WPF (C#) 和 C++ 的混合项目，用于微电网多路高频电压电流的傅里叶变换、相位差计算、相量图绘制以及虚拟发电机频率补偿控制。

## 项目架构

```
wei-dian-wang/
├── MicrogridPhasorLib/      # C++ 动态库 - 核心算法层
│   ├── FFT.h/cpp           # 快速傅里叶变换实现
│   ├── PhasorCalculator.h/cpp  # 相量计算类
│   ├── PhasorLibExports.h/cpp  # DLL 导出接口
│   ├── dllmain.cpp         # DLL 入口
│   └── MicrogridPhasorLib.vcxproj
├── MicrogridMonitor/        # WPF 桌面端 - 应用层
│   ├── Interop/
│   │   └── PhasorLibWrapper.cs  # P/Invoke 封装
│   ├── Models/
│   │   ├── ChannelPhasor.cs     # 通道相量模型
│   │   ├── VirtualGenerator.cs  # 虚拟发电机模型
│   │   └── FrequencyController.cs  # PID 频率控制器
│   ├── Controls/
│   │   └── PhasorDiagram.cs     # 相量图自定义控件
│   ├── Services/
│   │   └── SignalGenerator.cs   # 模拟信号生成器
│   ├── ViewModels/
│   │   └── MainViewModel.cs     # 主窗口视图模型
│   ├── Themes/
│   │   └── DarkTheme.xaml       # 深色主题资源
│   ├── MainWindow.xaml/cs       # 主窗口
│   └── MicrogridMonitor.csproj
└── MicrogridMonitor.sln    # 解决方案文件
```

## 核心功能

### 1. C++ 动态库 (MicrogridPhasorLib)
- **FFT 算法**：基于 Cooley-Tukey 算法的快速傅里叶变换
- **相量提取**：从时域信号中提取基波幅值、相位、频率
- **相位差计算**：计算多通道信号之间的相位差
- **THD 计算**：总谐波失真度分析
- **多通道处理**：支持同时处理多路电压电流信号

### 2. P/Invoke 封装层
- 安全的 .NET 到 C++ 互操作
- 内存管理和资源释放
- 数组封送处理
- 类型安全的数据结构映射

### 3. 相量图控件 (PhasorDiagram)
- 自定义 WPF 绘图控件
- 实时相量箭头绘制
- 极坐标网格系统
- 幅值和角度标注
- 多通道不同颜色区分

### 4. 虚拟发电机模型
- 有功功率和频率响应
- 下垂控制特性
- 功率限制保护
- 在线/离线状态管理

### 5. PID 频率控制器
- 可配置的 PID 参数 (Kp, Ki, Kd)
- 积分抗饱和机制
- 功率分配算法
- 控制开关

## 技术栈

| 层级 | 技术 | 用途 |
|------|------|------|
| 核心算法 | C++17 | FFT、相量计算 |
| GUI 框架 | WPF (.NET 6) | 桌面客户端 |
| 互操作 | P/Invoke | C# ↔ C++ 通信 |
| 绘图 | WPF DrawingContext | 相量图绘制 |
| 架构 | MVVM | 视图-视图模型分离 |

## 编译和运行

### 环境要求
- Visual Studio 2022
- .NET 6.0 SDK
- C++ 桌面开发工具集
- Windows 10/11 x64

### 编译步骤
1. 打开 `MicrogridMonitor.sln`
2. 选择 `x64` 平台
3. 右键解决方案 → 生成解决方案
4. 运行 `MicrogridMonitor` 项目

### 输出位置
- DLL 和可执行文件: `bin/x64/{Debug|Release}/`
- 中间文件: `obj/x64/{Debug|Release}/`

## 使用说明

1. **实时监测**：启动后系统自动生成模拟信号，实时显示电压电流相量图
2. **负载模拟**：拖动"负载模拟"滑块改变系统负载，观察频率变化
3. **频率控制**：勾选"启用频率控制"，PID 控制器自动调节发电机功率
4. **参数调节**：修改 Kp、Ki、Kd 参数调整控制器响应特性
5. **发电机管理**：可单独开关各台发电机，模拟故障场景
6. **暂停/重置**：使用顶部按钮控制仿真流程

## 关键参数

| 参数 | 默认值 | 范围 | 说明 |
|------|--------|------|------|
| 采样率 | 10000 Hz | - | 信号采样频率 |
| 每帧样本 | 1024 | - | FFT 计算窗口大小 |
| 基波频率 | 50 Hz | - | 电力系统额定频率 |
| Kp | 1.0 | - | PID 比例系数 |
| Ki | 0.5 | - | PID 积分系数 |
| Kd | 0.1 | - | PID 微分系数 |
| 下垂系数 | 0.05 | - | 发电机调差系数 |

## 扩展方向

- 接入真实硬件数据采集卡
- 添加历史数据趋势曲线
- 实现更多控制算法（模糊控制、模型预测控制）
- 添加电网故障模拟模块
- 导出数据报告功能
- 支持 Modbus/DNP3 等工业协议
