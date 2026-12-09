// Copyright (c) 2026 Alan Vázquez Cruz (ISaicargI)
// SPDX-License-Identifier: GPL-3.0-or-later
using FluentFlyout.Classes.Settings;
using FluentFlyoutWPF.Classes;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FluentFlyout.Controls;

public readonly record struct AmongUsColorPreset(string Id, string DisplayName, Color Body, Color Shadow);

public sealed class AmongUsWalkerControl : UserControl
{
    public static readonly IReadOnlyList<AmongUsColorPreset> ColorPresets =
    [
        new("Cyan", "Cian", Color.FromRgb(0x38, 0xFE, 0xDC), Color.FromRgb(0x24, 0xA8, 0xBE)),
        new("Red", "Rojo", Color.FromRgb(0xEF, 0x44, 0x44), Color.FromRgb(0x99, 0x1B, 0x1B)),
        new("Blue", "Azul", Color.FromRgb(0x3B, 0x82, 0xF6), Color.FromRgb(0x1D, 0x4E, 0xD8)),
        new("Lime", "Lima", Color.FromRgb(0x4A, 0xDE, 0x80), Color.FromRgb(0x16, 0xA3, 0x4A)),
        new("Pink", "Rosa", Color.FromRgb(0xF4, 0x72, 0xB6), Color.FromRgb(0xBE, 0x18, 0x5D)),
        new("Orange", "Naranja", Color.FromRgb(0xFB, 0x92, 0x3C), Color.FromRgb(0xC2, 0x41, 0x0C)),
        new("Yellow", "Amarillo", Color.FromRgb(0xFA, 0xCC, 0x15), Color.FromRgb(0xCA, 0x8A, 0x04)),
        new("Purple", "Morado", Color.FromRgb(0xA8, 0x55, 0xF7), Color.FromRgb(0x6B, 0x21, 0xA8)),
        new("Green", "Verde", Color.FromRgb(0x22, 0xC5, 0x5E), Color.FromRgb(0x15, 0x80, 0x3D)),
        new("White", "Blanco", Color.FromRgb(0xE2, 0xE8, 0xF0), Color.FromRgb(0x94, 0xA3, 0xB8)),
        new("Black", "Obsidiana", Color.FromRgb(0x47, 0x55, 0x69), Color.FromRgb(0x1E, 0x29, 0x3B)),
        new("Coral", "Coral", Color.FromRgb(0xFB, 0x71, 0x85), Color.FromRgb(0xBE, 0x12, 0x3C)),
    ];

    // Walk cycle frames: 1=LeftStep, 3=Contact, 2=RightStep, 4=Pass
    private static readonly int[] RunSequence = [1, 3, 2, 4];

    private static readonly Color OutlineColor = Color.FromRgb(0x0D, 0x12, 0x1A);
    private static readonly Color HeadbandDarkColor = Color.FromRgb(0x1E, 0x29, 0x3B);
    private static readonly Color HeadbandSheenColor = Color.FromRgb(0x94, 0xA3, 0xB8);
    private static readonly Color EarcupFillColor = Color.FromRgb(0x0F, 0x17, 0x2A);

    public static event Action<string>? GlobalColorChanged;
    public static event Action<bool>? GlobalHeadphonesChanged;

    public static AmongUsColorPreset ResolvePreset(string? colorId)
    {
        if (!string.IsNullOrWhiteSpace(colorId))
        {
            foreach (var preset in ColorPresets)
            {
                if (string.Equals(preset.Id, colorId, StringComparison.OrdinalIgnoreCase))
                    return preset;
            }
        }
        return ColorPresets[0];
    }

    public static string CurrentColorId
    {
        get
        {
            try { return ResolvePreset(SettingsManager.Current?.AmongUsColorId).Id; }
            catch { return ColorPresets[0].Id; }
        }
    }

    public static bool CurrentHeadphonesEnabled
    {
        get
        {
            try { return SettingsManager.Current?.AmongUsHeadphonesEnabled ?? false; }
            catch { return false; }
        }
    }

    public static string GetLocalizedColorName(string? colorId, bool isSpanish)
    {
        var preset = ResolvePreset(colorId);
        if (isSpanish) return preset.DisplayName;
        return preset.Id switch
        {
            "Black" => "Obsidian",
            _ => preset.Id
        };
    }

    public static void SetGlobalColor(string colorId)
    {
        var preset = ResolvePreset(colorId);
        try
        {
            if (SettingsManager.Current != null)
                SettingsManager.Current.AmongUsColorId = preset.Id;
        }
        catch { }

        GlobalColorChanged?.Invoke(preset.Id);
    }

    public static void SetGlobalHeadphones(bool enabled)
    {
        try
        {
            if (SettingsManager.Current != null)
                SettingsManager.Current.AmongUsHeadphonesEnabled = enabled;
        }
        catch { }

        GlobalHeadphonesChanged?.Invoke(enabled);
    }

    private readonly SolidColorBrush _accentBrush;
    private readonly SolidColorBrush _shadowBrush;
    private readonly SolidColorBrush _innerEarBrush;
    private readonly GradientStop _furStopTop;
    private readonly GradientStop _furStopBottom;
    private readonly TranslateTransform _bodyShift;
    private readonly ScaleTransform _bodySquash;
    private readonly RotateTransform _tailWag;
    private readonly TranslateTransform _leftFootShift;
    private readonly TranslateTransform _rightFootShift;
    private readonly ScaleTransform _groundShadowScale;
    private readonly Canvas _headphonesGroup;
    private readonly DispatcherTimer _animTimer;

    private int _seqIndex;
    private int _currentCell;

    /// <summary>
    /// When true (default), Lumi bounces, steps and wags tail while PC audio is audible and rests during silence.
    /// </summary>
    public bool ReactToAudio { get; set; } = true;

    /// <summary>
    /// Manual running toggle used when ReactToAudio is false.
    /// </summary>
    public bool IsWalking { get; set; } = true;

    public AmongUsWalkerControl()
    {
        var initial = ResolvePreset(CurrentColorId);
        _accentBrush = new SolidColorBrush(initial.Body);
        _shadowBrush = new SolidColorBrush(initial.Shadow);
        _innerEarBrush = new SolidColorBrush(BlendLight(initial.Body, 0.55));
        _furStopTop = new GradientStop(initial.Body, 0.0);
        _furStopBottom = new GradientStop(initial.Shadow, 1.0);

        var furGradient = new LinearGradientBrush
        {
            StartPoint = new Point(0.25, 0.0),
            EndPoint = new Point(0.85, 1.0)
        };
        furGradient.GradientStops.Add(_furStopTop);
        furGradient.GradientStops.Add(_furStopBottom);

        var outlineBrush = new SolidColorBrush(OutlineColor);
        outlineBrush.Freeze();
        var muzzleCream = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
        muzzleCream.Freeze();

        var rootCanvas = new Canvas
        {
            Width = 100,
            Height = 100,
            Background = Brushes.Transparent
        };

        // Soft ground shadow
        _groundShadowScale = new ScaleTransform(1.0, 1.0);
        var groundShadow = new Ellipse
        {
            Width = 48,
            Height = 9,
            Fill = new SolidColorBrush(Color.FromArgb(0x55, 0x00, 0x00, 0x00)),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = _groundShadowScale
        };
        Canvas.SetLeft(groundShadow, 26);
        Canvas.SetTop(groundShadow, 84);
        rootCanvas.Children.Add(groundShadow);

        // Chibi feet
        _leftFootShift = new TranslateTransform(0, 0);
        var leftFoot = new Ellipse
        {
            Width = 14,
            Height = 11,
            Fill = _shadowBrush,
            Stroke = outlineBrush,
            StrokeThickness = 2.4,
            RenderTransform = _leftFootShift
        };
        Canvas.SetLeft(leftFoot, 32);
        Canvas.SetTop(leftFoot, 76);
        rootCanvas.Children.Add(leftFoot);

        _rightFootShift = new TranslateTransform(0, 0);
        var rightFoot = new Ellipse
        {
            Width = 14,
            Height = 11,
            Fill = _shadowBrush,
            Stroke = outlineBrush,
            StrokeThickness = 2.4,
            RenderTransform = _rightFootShift
        };
        Canvas.SetLeft(rightFoot, 54);
        Canvas.SetTop(rightFoot, 76);
        rootCanvas.Children.Add(rightFoot);

        // Character bounce + squash group
        _bodyShift = new TranslateTransform(0, 0);
        _bodySquash = new ScaleTransform(1.0, 1.0);
        var bodyGroupTransform = new TransformGroup();
        bodyGroupTransform.Children.Add(_bodySquash);
        bodyGroupTransform.Children.Add(_bodyShift);

        var characterGroup = new Canvas
        {
            Width = 100,
            Height = 100,
            RenderTransformOrigin = new Point(0.5, 0.78),
            RenderTransform = bodyGroupTransform
        };

        // Fluffy Kitsune tail (behind body on the left/right)
        _tailWag = new RotateTransform(0, 34, 71);
        var tailGroup = new Canvas { Width = 100, Height = 100, RenderTransform = _tailWag };
        var tailBaseGeom = Geometry.Parse("M 35,70 C 16,66 10,49 18,40 C 24,33 34,42 36,57 Z");
        tailBaseGeom.Freeze();
        tailGroup.Children.Add(new Path
        {
            Data = tailBaseGeom,
            Fill = _shadowBrush,
            Stroke = outlineBrush,
            StrokeThickness = 2.4,
            StrokeLineJoin = PenLineJoin.Round
        });
        var tailTipGeom = Geometry.Parse("M 18,40 C 14,43 13,49 17,52 C 21,50 24,45 23,41 Z");
        tailTipGeom.Freeze();
        tailGroup.Children.Add(new Path
        {
            Data = tailTipGeom,
            Fill = muzzleCream
        });
        characterGroup.Children.Add(tailGroup);

        // Left & Right pointed anime Kitsune ears
        var leftEarOuter = Geometry.Parse("M 27,36 L 24,13 L 43,27 Z");
        leftEarOuter.Freeze();
        characterGroup.Children.Add(new Path
        {
            Data = leftEarOuter,
            Fill = furGradient,
            Stroke = outlineBrush,
            StrokeThickness = 2.5,
            StrokeLineJoin = PenLineJoin.Round
        });
        var leftEarInner = Geometry.Parse("M 28,33 L 27,19 L 38,28 Z");
        leftEarInner.Freeze();
        characterGroup.Children.Add(new Path { Data = leftEarInner, Fill = _innerEarBrush });

        var rightEarOuter = Geometry.Parse("M 73,36 L 76,13 L 57,27 Z");
        rightEarOuter.Freeze();
        characterGroup.Children.Add(new Path
        {
            Data = rightEarOuter,
            Fill = furGradient,
            Stroke = outlineBrush,
            StrokeThickness = 2.5,
            StrokeLineJoin = PenLineJoin.Round
        });
        var rightEarInner = Geometry.Parse("M 72,33 L 73,19 L 62,28 Z");
        rightEarInner.Freeze();
        characterGroup.Children.Add(new Path { Data = rightEarInner, Fill = _innerEarBrush });

        // Compact chibi torso
        var torso = new Rectangle
        {
            Width = 34,
            Height = 25,
            RadiusX = 14,
            RadiusY = 12,
            Fill = furGradient,
            Stroke = outlineBrush,
            StrokeThickness = 2.5
        };
        Canvas.SetLeft(torso, 33);
        Canvas.SetTop(torso, 57);
        characterGroup.Children.Add(torso);

        // Fluffy cream chest tuft
        var chestTuft = Geometry.Parse("M 42,60 Q 50,70 58,60 Q 54,75 50,77 Q 46,75 42,60 Z");
        chestTuft.Freeze();
        characterGroup.Children.Add(new Path { Data = chestTuft, Fill = muzzleCream });

        // Rounded anime chibi fox head with soft cheek tufts
        var headPath = Geometry.Parse("M 23,44 C 23,29 35,24 50,24 C 65,24 77,29 77,44 C 79,53 74,62 50,62 C 26,62 21,53 23,44 Z");
        headPath.Freeze();
        characterGroup.Children.Add(new Path
        {
            Data = headPath,
            Fill = furGradient,
            Stroke = outlineBrush,
            StrokeThickness = 2.6,
            StrokeLineJoin = PenLineJoin.Round
        });

        // Cream fox cheek mask
        var cheekMask = Geometry.Parse("M 25,49 C 31,45 41,47 50,51 C 59,47 69,45 75,49 C 72,58 62,61 50,61 C 38,61 28,58 25,49 Z");
        cheekMask.Freeze();
        characterGroup.Children.Add(new Path { Data = cheekMask, Fill = muzzleCream });

        // Anime blush & large expressive eyes
        var eyeBrush = new SolidColorBrush(Color.FromRgb(0x0B, 0x10, 0x18));
        eyeBrush.Freeze();
        var blushBrush = new SolidColorBrush(Color.FromArgb(0x55, 0xFB, 0x71, 0x85));
        blushBrush.Freeze();

        var leftBlush = new Ellipse { Width = 7.5, Height = 4.2, Fill = blushBrush };
        Canvas.SetLeft(leftBlush, 29);
        Canvas.SetTop(leftBlush, 50);
        characterGroup.Children.Add(leftBlush);

        var rightBlush = new Ellipse { Width = 7.5, Height = 4.2, Fill = blushBrush };
        Canvas.SetLeft(rightBlush, 63.5);
        Canvas.SetTop(rightBlush, 50);
        characterGroup.Children.Add(rightBlush);

        // Big shiny anime eyes
        var leftEye = new Ellipse { Width = 7.5, Height = 9.5, Fill = eyeBrush };
        Canvas.SetLeft(leftEye, 35.5);
        Canvas.SetTop(leftEye, 40);
        characterGroup.Children.Add(leftEye);

        var rightEye = new Ellipse { Width = 7.5, Height = 9.5, Fill = eyeBrush };
        Canvas.SetLeft(rightEye, 57);
        Canvas.SetTop(rightEye, 40);
        characterGroup.Children.Add(rightEye);

        var leftIris = new Ellipse { Width = 4.5, Height = 4.2, Fill = _accentBrush, Opacity = 0.75 };
        Canvas.SetLeft(leftIris, 37);
        Canvas.SetTop(leftIris, 44.5);
        characterGroup.Children.Add(leftIris);

        var rightIris = new Ellipse { Width = 4.5, Height = 4.2, Fill = _accentBrush, Opacity = 0.75 };
        Canvas.SetLeft(rightIris, 58.5);
        Canvas.SetTop(rightIris, 44.5);
        characterGroup.Children.Add(rightIris);

        var leftShine = new Ellipse { Width = 2.8, Height = 2.8, Fill = Brushes.White };
        Canvas.SetLeft(leftShine, 37);
        Canvas.SetTop(leftShine, 41.2);
        characterGroup.Children.Add(leftShine);

        var rightShine = new Ellipse { Width = 2.8, Height = 2.8, Fill = Brushes.White };
        Canvas.SetLeft(rightShine, 58.5);
        Canvas.SetTop(rightShine, 41.2);
        characterGroup.Children.Add(rightShine);

        // Tiny fox nose + anime "w" mouth
        var nose = new Ellipse { Width = 4.2, Height = 3.0, Fill = eyeBrush };
        Canvas.SetLeft(nose, 47.9);
        Canvas.SetTop(nose, 50.5);
        characterGroup.Children.Add(nose);

        var mouthGeom = Geometry.Parse("M 45.5,54.5 Q 47.8,57 50,54.5 Q 52.2,57 54.5,54.5");
        mouthGeom.Freeze();
        characterGroup.Children.Add(new Path
        {
            Data = mouthGeom,
            Stroke = eyeBrush,
            StrokeThickness = 1.6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });

        // Optional sleek studio headphones over the kitsune head
        _headphonesGroup = new Canvas
        {
            Width = 100,
            Height = 100,
            Visibility = CurrentHeadphonesEnabled ? Visibility.Visible : Visibility.Collapsed
        };

        var bandGeom = Geometry.Parse("M 21,46 C 21,16 79,16 79,46");
        bandGeom.Freeze();
        _headphonesGroup.Children.Add(new Path
        {
            Data = bandGeom,
            Stroke = outlineBrush,
            StrokeThickness = 5.2,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });
        _headphonesGroup.Children.Add(new Path
        {
            Data = bandGeom,
            Stroke = new SolidColorBrush(HeadbandDarkColor),
            StrokeThickness = 2.6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });
        var bandSheen = Geometry.Parse("M 29,26 C 38,19 62,19 71,26");
        bandSheen.Freeze();
        _headphonesGroup.Children.Add(new Path
        {
            Data = bandSheen,
            Stroke = new SolidColorBrush(HeadbandSheenColor),
            StrokeThickness = 1.0,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });

        Border BuildEarcup() => new()
        {
            Width = 9.0,
            Height = 15.0,
            CornerRadius = new CornerRadius(4.5),
            Background = new SolidColorBrush(EarcupFillColor),
            BorderBrush = outlineBrush,
            BorderThickness = new Thickness(2.0),
            Child = new Border
            {
                Width = 4.0,
                Height = 8.0,
                CornerRadius = new CornerRadius(2.0),
                BorderBrush = _accentBrush,
                BorderThickness = new Thickness(1.5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };

        var leftCup = BuildEarcup();
        Canvas.SetLeft(leftCup, 16.5);
        Canvas.SetTop(leftCup, 39);
        _headphonesGroup.Children.Add(leftCup);

        var rightCup = BuildEarcup();
        Canvas.SetLeft(rightCup, 74.5);
        Canvas.SetTop(rightCup, 39);
        _headphonesGroup.Children.Add(rightCup);

        characterGroup.Children.Add(_headphonesGroup);
        rootCanvas.Children.Add(characterGroup);

        Content = new Viewbox
        {
            Stretch = Stretch.Uniform,
            Child = rootCanvas
        };

        ApplyColor(initial.Id);
        SetCell(0);

        _animTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(135)
        };
        _animTimer.Tick += (_, _) => StepAnimation();

        IsVisibleChanged += (_, _) => SyncTimerState();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private static Color BlendLight(Color c, double amount) => Color.FromRgb(
        (byte)Math.Clamp(c.R + (255 - c.R) * amount, 0, 255),
        (byte)Math.Clamp(c.G + (255 - c.G) * amount, 0, 255),
        (byte)Math.Clamp(c.B + (255 - c.B) * amount, 0, 255));

    public void ApplyColor(string colorId)
    {
        var preset = ResolvePreset(colorId);
        _accentBrush.Color = preset.Body;
        _shadowBrush.Color = preset.Shadow;
        _innerEarBrush.Color = BlendLight(preset.Body, 0.55);
        _furStopTop.Color = preset.Body;
        _furStopBottom.Color = preset.Shadow;
    }

    public void ApplyHeadphones(bool enabled)
    {
        _headphonesGroup.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        GlobalColorChanged -= OnGlobalColorChanged;
        GlobalColorChanged += OnGlobalColorChanged;
        GlobalHeadphonesChanged -= OnGlobalHeadphonesChanged;
        GlobalHeadphonesChanged += OnGlobalHeadphonesChanged;

        ApplyColor(CurrentColorId);
        ApplyHeadphones(CurrentHeadphonesEnabled);
        SyncTimerState();
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        GlobalColorChanged -= OnGlobalColorChanged;
        GlobalHeadphonesChanged -= OnGlobalHeadphonesChanged;
        _animTimer.Stop();
    }

    private void OnGlobalColorChanged(string colorId)
    {
        if (Dispatcher.CheckAccess())
            ApplyColor(colorId);
        else
            Dispatcher.BeginInvoke(() => ApplyColor(colorId));
    }

    private void OnGlobalHeadphonesChanged(bool enabled)
    {
        if (Dispatcher.CheckAccess())
            ApplyHeadphones(enabled);
        else
            Dispatcher.BeginInvoke(() => ApplyHeadphones(enabled));
    }

    private void SyncTimerState()
    {
        if (IsVisible)
        {
            if (!_animTimer.IsEnabled)
                _animTimer.Start();
        }
        else
        {
            _animTimer.Stop();
        }
    }

    private void StepAnimation()
    {
        bool shouldRun = ReactToAudio ? Visualizer.IsAudioAudible : IsWalking;
        if (shouldRun)
        {
            if (_currentCell == 0)
                _seqIndex = 1;
            else
                _seqIndex = (_seqIndex + 1) % RunSequence.Length;

            SetCell(RunSequence[_seqIndex]);
        }
        else if (_currentCell != 0)
        {
            _seqIndex = 0;
            SetCell(0);
        }
    }

    private void SetCell(int cellIndex)
    {
        _currentCell = Math.Clamp(cellIndex, 0, 4);
        switch (_currentCell)
        {
            case 1:
                _bodyShift.X = -1.1;
                _bodyShift.Y = -4.2;
                _bodySquash.ScaleX = 0.97;
                _bodySquash.ScaleY = 1.04;
                _tailWag.Angle = -14;
                _leftFootShift.X = -2.2;
                _leftFootShift.Y = -4.5;
                _rightFootShift.X = 1.4;
                _rightFootShift.Y = 0.0;
                _groundShadowScale.ScaleX = 0.88;
                break;
            case 2:
                _bodyShift.X = 1.1;
                _bodyShift.Y = -4.2;
                _bodySquash.ScaleX = 0.97;
                _bodySquash.ScaleY = 1.04;
                _tailWag.Angle = 14;
                _leftFootShift.X = -1.4;
                _leftFootShift.Y = 0.0;
                _rightFootShift.X = 2.2;
                _rightFootShift.Y = -4.5;
                _groundShadowScale.ScaleX = 0.88;
                break;
            case 3:
                _bodyShift.X = 0.0;
                _bodyShift.Y = 2.0;
                _bodySquash.ScaleX = 1.05;
                _bodySquash.ScaleY = 0.94;
                _tailWag.Angle = 5;
                _leftFootShift.X = 0.0;
                _leftFootShift.Y = 0.0;
                _rightFootShift.X = 0.0;
                _rightFootShift.Y = 0.0;
                _groundShadowScale.ScaleX = 1.07;
                break;
            case 4:
                _bodyShift.X = 0.0;
                _bodyShift.Y = -1.6;
                _bodySquash.ScaleX = 1.0;
                _bodySquash.ScaleY = 1.0;
                _tailWag.Angle = -6;
                _leftFootShift.X = 1.0;
                _leftFootShift.Y = -1.4;
                _rightFootShift.X = -1.0;
                _rightFootShift.Y = -1.4;
                _groundShadowScale.ScaleX = 0.96;
                break;
            default:
                _bodyShift.X = 0.0;
                _bodyShift.Y = 0.0;
                _bodySquash.ScaleX = 1.0;
                _bodySquash.ScaleY = 1.0;
                _tailWag.Angle = 0;
                _leftFootShift.X = 0.0;
                _leftFootShift.Y = 0.0;
                _rightFootShift.X = 0.0;
                _rightFootShift.Y = 0.0;
                _groundShadowScale.ScaleX = 1.0;
                break;
        }
    }
}
