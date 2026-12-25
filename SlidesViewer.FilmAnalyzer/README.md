# SlidesViewer.FilmAnalyzer

Библиотека для автоматического анализа отсканированных плёночных слайдов и негативов с помощью OpenCV. Вычисляет послойную деградацию цвета и физические дефекты, затем генерирует корректирующие пресеты в формате Capture One через итеративный конвейер оптимизации.

## Зависимости

| Пакет | Назначение |
|-------|-----------|
| `OpenCvSharp4` | Обработка изображений: каналы, гистограммы, морфология, пороги |
| `SixLabors.ImageSharp` | Дополнительная работа с пикселями |
| `Microsoft.Extensions.Logging.Abstractions` | Интерфейсы логирования |

## Структура проекта

```
SlidesViewer.FilmAnalyzer/
├── Analyzers/                    # Анализаторы изображений
│   ├── FilmScannerAnalyzer.cs    # Оркестратор (точка входа)
│   ├── ColorDegradationAnalyzer.cs
│   └── PhysicalDefectAnalyzer.cs
├── Dtos/
│   ├── Adjustments/              # DTO корректировок Capture One
│   │   ├── CaptureOneAdjustments.cs
│   │   ├── ExposureAdjustment.cs
│   │   ├── WhiteBalanceAdjustment.cs
│   │   ├── ToneCurveAdjustment.cs
│   │   ├── ColorCalibrationAdjustment.cs
│   │   ├── HdrToneMappingAdjustment.cs
│   │   ├── DetailAdjustment.cs
│   │   └── NoiseReductionAdjustment.cs
│   ├── Analysis/                 # DTO результатов анализа
│   │   ├── FilmAnalysisResult.cs
│   │   ├── ColorDegradationAnalysis.cs
│   │   ├── PhysicalDefectAnalysis.cs
│   │   └── QualityAssessment.cs
│   ├── Common/                   # Общие типы
│   │   ├── ColorCastType.cs
│   │   ├── FilmMediumType.cs
│   │   └── HistogramData.cs
│   └── Optimizations/
│       └── FrameMetrics.cs
├── Generators/
│   ├── ICaptureOneStyleGenerator.cs
│   └── CaptureOneStyleGenerator.cs
├── Optimization/                 # Итеративная оптимизация
│   ├── IIterativeCorrectionOptimizer.cs
│   ├── IterativeCorrectionOptimizer.cs
│   ├── OptimizationContext.cs
│   └── Chains/
│       ├── IOptimizationHandler.cs
│       ├── OptimizationHandlerBase.cs
│       ├── OptimizationChainFactory.cs
│       ├── ChannelLevelsHandler.cs
│       ├── ExposureGuardHandler.cs
│       ├── WhiteBalanceHandler.cs
│       └── ToneCurveHandler.cs
├── Services/
│   ├── Adjustments/
│   │   ├── IDetailAdjustmentService.cs
│   │   ├── DetailAdjustmentService.cs
│   │   ├── INoiseReductionAdjustmentService.cs
│   │   └── NoiseReductionAdjustmentService.cs
│   ├── QualityAssessment/
│   │   ├── IQualityAssessmentService.cs
│   │   └── QualityAssessmentService.cs
│   ├── Simulation/
│   │   ├── IPreviewSimulator.cs
│   │   └── PreviewSimulator.cs
│   └── Metrics/
│       ├── IFrameMetricsComputer.cs
│       └── FrameMetricsComputer.cs
└── Utilities/
    └── ImageNormalizationUtility.cs
```

---

## Последовательность вызовов

Ниже — диаграмма последовательности (sequence diagram) полного цикла анализа от вызова `Analyze(filePath)` до возврата результата.

```mermaid
sequenceDiagram
    participant Client as Клиент (DI / код)
    participant Analyzer as FilmScannerAnalyzer
    participant ColorAnal as ColorDegradationAnalyzer
    participant PhysAnal as PhysicalDefectAnalyzer
    participant Quality as QualityAssessmentService
    participant DetailSvc as DetailAdjustmentService
    participant NoiseSvc as NoiseReductionAdjustmentService
    participant Optimizer as IterativeCorrectionOptimizer
    participant Simulator as PreviewSimulator
    participant Metrics as FrameMetricsComputer
    participant Chain as Optimization Chain
    participant Gen as CaptureOneStyleGenerator
    participant Norm as ImageNormalizationUtility

    Note over Client, Norm: ЭТАП 0 — Загрузка изображения
    Client->>Analyzer: Analyze(filePath)
    Analyzer->>Analyzer: Cv2.ImRead(filePath) — загрузка Mat
    alt изображение не удалось прочитать
        Analyzer-->>Client: InvalidOperationException
    end

    Note over Client, Norm: ЭТАП 1 — Анализ деградации цвета
    Analyzer->>ColorAnal: Analyze(filePath)
    ColorAnal->>Norm: NormalizeTo16BitColor(rawImage)
    Norm-->>ColorAnal: Mat (16-bit BGR)
    ColorAnal->>ColorAnal: Обрезка 8% по краям
    ColorAnal->>ColorAnal: Разделение на B/G/R каналы
    loop Для каждого канала (B, G, R)
        ColorAnal->>ColorAnal: Вычисление mean, stddev, 256-bin гистограммы
    end
    ColorAnal->>ColorAnal: Grey-world оценка баланса белого
    ColorAnal->>ColorAnal: DetectColorCast — определение оттенка (Cyan/Magenta/Yellow)
    ColorAnal->>ColorAnal: CalculateFading — измерение выцветания по каналам
    ColorAnal->>ColorAnal: CalculateOverallSaturation
    ColorAnal->>ColorAnal: Percentiles P02, P25, P50, P75, P98
    ColorAnal->>ColorAnal: ComputeDensity — оптическая плотность
    ColorAnal->>ColorAnal: AutoDetectFilmType — Slide80s или ColorNegative90s
    ColorAnal-->>Analyzer: ColorDegradationAnalysis

    Note over Client, Norm: ЭТАП 2 — Анализ физических дефектов
    Analyzer->>PhysAnal: Analyze(filePath)
    PhysAnal->>Norm: NormalizeTo8BitColor(rawImage)
    Norm-->>PhysAnal: Mat (8-bit BGR)
    PhysAnal->>PhysAnal: BGR2GRAY — перевод в оттенки серого
    PhysAnal->>PhysAnal: DetectScratches — Gaussian→Canny→морфология по вертикали
    PhysAnal->>PhysAnal: DetectDust — Otsu→ConnectedComponents (площадь 2–100)
    PhysAnal->>PhysAnal: DetectHaze — BoxFilter (local min/max diff)
    PhysAnal->>Norm: NormalizeTo16BitColor(rawImage)
    Norm-->>PhysAnal: Mat (16-bit)
    PhysAnal->>PhysAnal: CalculateBaseFog — 1-й перцентиль по каналам
    PhysAnal->>PhysAnal: CalculateLocalContrast — Blur → abs diff → normalize
    PhysAnal->>PhysAnal: DetectBorders — яркость рамки vs центр
    PhysAnal-->>Analyzer: PhysicalDefectAnalysis

    Note over Client, Norm: ЭТАП 3 — Оценка качества
    Analyzer->>Quality: Assess(colorAnalysis, physicalAnalysis)
    Quality->>Quality: CalculateColorScore — cast + fading + saturation + imbalance
    Quality->>Quality: CalculateSharpnessScore — localContrast − haze
    Quality->>Quality: CalculateDefectScore — scratches + dust + baseFog
    Quality->>Quality: CalculateDynamicRangeScore — stddev от идеала 7500
    Quality->>Quality: Взвешенная сумма: Color(35%) + Sharpness(20%) + Defects(25%) + DR(20%)
    Quality-->>Analyzer: QualityAssessment

    Note over Client, Norm: ЭТАП 4 — Генерация начальных корректировок
    Analyzer->>DetailSvc: Apply(adjustments, result)
    DetailSvc->>DetailSvc: LocalContrast → Sharpness / EdgeEnhancement
    DetailSvc->>DetailSvc: HazeLevel → MicroContrast
    DetailSvc-->>Analyzer: adjustments обновлены
    Analyzer->>NoiseSvc: Apply(adjustments, result)
    NoiseSvc->>NoiseSvc: stddev каналов → Luminance / Color reduction
    NoiseSvc-->>Analyzer: adjustments обновлены
    Analyzer-->>Analyzer: CaptureOneAdjustments (базовые)

    Note over Client, Norm: ЭТАП 5 — Итеративная оптимизация (замкнутый контур)
    Analyzer->>Optimizer: Optimize(image, adjustments, isNegative, out log)
    Optimizer->>Norm: NormalizeTo16BitColor(image)
    Norm-->>Optimizer: Mat (16-bit)
    Optimizer->>Optimizer: ROI: центр 84%-8%, ресайз ~800px, CV_32FC3 (0..1)
    Optimizer->>Optimizer: _chainFactory.Create() — связывание handlers по Order:
        Note over Chain: ChannelLevels(1) → ExposureGuard(2) → WhiteBalance(3) → ToneCurve(4)

    loop до 5 итераций (пока есть изменения)
        Optimizer->>Simulator: Simulate(smallImage, adjustments)
        Simulator->>Simulator: Применяет exposure, WB, shadow/highlight, tone curve к пикселям
        Simulator-->>Optimizer: Mat (скорректированное)
        Optimizer->>Metrics: Compute(simImage, isNegative)
        Metrics->>Metrics: Гистограммы → clipHi/clipLo + P01-P99 по каналам
        Metrics-->>Optimizer: FrameMetrics
        Optimizer->>Chain: Handle(context)
        Chain->>Chain: ChannelLevelsHandler — ShadowR/G/B, HighlightR/G/B из P01/P99
        Chain->>Chain: ExposureGuardHandler — коррекция exposure ±0.10 EV
        Chain->>Chain: WhiteBalanceHandler — ColorTemperature/Tint из P50 drift
        Chain->>Chain: ToneCurveHandler — S-curve для негативов, контраст для слайдов
        Chain-->>Optimizer: контекст обновлён
        alt handlers не изменили настройки
            Optimizer->>Optimizer: break — сходимость достигнута
        end
    end

    Optimizer-->>Analyzer: Optimized CaptureOneAdjustments + log
    Analyzer->>Analyzer: result.OptimizationLog = log

    Note over Client, Norm: ЭТАП 6 — Генерация XML стиля Capture One
    Analyzer->>Gen: GenerateStyle(result)
    Gen->>Gen: Собирает все параметры из Corrections
    Gen->>Gen: Формирует XML <SL Engine="1300"> с exposure, WB, curves, HDR, Detail, Noise
    Gen-->>Analyzer: string (XML)
    Analyzer->>Analyzer: result.AnalyzedAt = DateTime.UtcNow
    Analyzer-->>Client: FilmAnalysisResult
```

---

## Компоненты

### Анализаторы (`Analyzers/`)

| Компонент | Назначение |
|-----------|-----------|
| `FilmScannerAnalyzer` | Оркестратор: загружает изображение, координирует анализ, оптимизацию и генерацию стиля |
| `ColorDegradationAnalyzer` | Посимвольный (B/G/R) статистический анализ: mean, stddev, гистограммы, цветовой оттенок, выцветание, насыщенность, оптическая плотность, автоопределение типа плёнки |
| `PhysicalDefectAnalyzer` | Обнаружение царапин (Canny + морфология), пыли (Otsu + ConnectedComponents), завели (haze), базовой дымки (base fog), локального контраста, рамок |

### DTO (`Dtos/`)

| Папка | Содержимое |
|-------|-----------|
| `Adjustments/` | Параметры корректировок Capture One: экспозиция, баланс белого, тональные кривые (16-bit точки), калибровка цветов, HDR-тонирование, детализация (USM), шумоподавление |
| `Analysis/` | Результаты анализа: цветовая деградация, физические дефекты, оценка качества (0–100 по 5 метрикам) |
| `Common/` | Перечисления: тип оттенка (`ColorCastType`), тип плёнки (`FilmMediumType`), данные гистограммы |

### Оценка качества (`Services/QualityAssessment/`)

Взвешенная система оценки (0–100):

| Метрика | Вес | Формула |
|---------|-----|---------|
| Цвет | 35% | интенсивность оттенка × 40 + выцветание × 30 + (1 − насыщенность) × 20 + дисбаланс × 30 |
| Резкость | 20% | локальный контраст × 100 − завель × 30 |
| Дефекты | 25% | 100 − царапины × 3 − пыль × 0.5 − дымка × 20 |
| Динамический диапазон | 20% | отклонение среднего stddev от идеала 7500 |

### Сервисы корректировок (`Services/Adjustments/`)

| Сервис | Входные данные | Выходные параметры |
|--------|---------------|-------------------|
| `DetailAdjustmentService` | `LocalContrast`, `HazeLevel` | Sharpness (40–90), EdgeEnhancement (0.3–3.0), MicroContrast (1.0–5.0) |
| `NoiseReductionAdjustmentService` | `R/G/B_StdDev` | Luminance (0–50), Color (0–50), LuminanceDetail, ColorDetail |

### Итеративная оптимизация (`Optimization/`)

**Конвейер ответственности (Chain of Responsibility):**

```
ChannelLevelsHandler (Order=1)
    ↓
ExposureGuardHandler (Order=2)
    ↓
WhiteBalanceHandler (Order=3)
    ↓
ToneCurveHandler (Order=4)
```

Каждый обработчик принимает `OptimizationContext`, корректирует `CaptureOneAdjustments` и передаёт контекст следующему. Если ни один обработчик не вносит изменений — цикл завершается (сходимость).

**Замкнутый контур оптимизации:**

1. **Симуляция** — `PreviewSimulator` применяет текущие корректировки к пикселям изображения
2. **Метрики** — `FrameMetricsComputer` вычисляет clipHi/clipLo и перцентили P01–P99 по каждому каналу
3. **Цепочка обработчиков** — корректирует параметры на основе метрик
4. **Повтор** — до 5 итераций или пока параметры не стабилизируются

### Генерация стиля (`Generators/`)

`CaptureOneStyleGenerator` преобразует `FilmAnalysisResult.Corrections` в XML-документ формата Capture One (`.style`), содержащий все параметры: экспозицию, баланс белого, тональные кривые (Red/Green/Blue/Luminance), калибровку цветов, HDR-тонирование, детализацию и шумоподавление.

### Утилиты (`Utilities/`)

`ImageNormalizationUtility` — приведение изображений к единому формату:
- `NormalizeTo16BitColor()` — для статистического анализа
- `NormalizeTo8BitColor()` — для обнаружения дефектов

Поддерживаемые входные форматы: `CV_16UC1/3/4`, `CV_8UC1/3/4`, `CV_32FC1/3`.

---

## Пример использования

```csharp
// Регистрация в DI (Program.cs)
builder.Services.AddSingleton<IColorDegradationAnalyzer, ColorDegradationAnalyzer>();
builder.Services.AddSingleton<IPhysicalDefectAnalyzer, PhysicalDefectAnalyzer>();
builder.Services.AddSingleton<IQualityAssessmentService, QualityAssessmentService>();
builder.Services.AddSingleton<ICaptureOneStyleGenerator, CaptureOneStyleGenerator>();
builder.Services.AddSingleton<IIterativeCorrectionOptimizer, IterativeCorrectionOptimizer>();
builder.Services.AddSingleton<IFilmScannerAnalyzer, FilmScannerAnalyzer>();

// Использование
var analyzer = serviceProvider.GetRequiredService<IFilmScannerAnalyzer>();
var result = analyzer.Analyze("scan.png");

Console.WriteLine($"Quality: {result.Quality.OverallScore}");
Console.WriteLine($"Film type: {result.Color.MediumType}");
Console.WriteLine($"Color cast: {result.Color.CastType}");
Console.WriteLine($"Style XML: {result.CaptureOneStyleXml}");
```
