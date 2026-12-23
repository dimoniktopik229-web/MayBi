using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace MayBi;

internal sealed class CornerStartSpark : FrameworkElement
{
    private static readonly DependencyProperty TurnProperty = DependencyProperty.Register(
        "Turn", typeof(double), typeof(CornerStartSpark),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly DependencyProperty FootPhaseProperty = DependencyProperty.Register(
        "FootPhase", typeof(double), typeof(CornerStartSpark),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly ImageSource Faceplate = LoadPart("faceplate");
    private static readonly ImageSource Body = LoadPart("body");
    private static readonly ImageSource Antenna = LoadPart("antenna");
    private static readonly ImageSource Arm = LoadPart("arm-broad");
    private static readonly ImageSource LeftFoot = LoadPart("left-foot");
    private static readonly ImageSource RightFoot = LoadPart("right-foot");
    private static readonly Brush Screen = Ink(21, 22, 24);
    private static readonly Brush Eyes = Ink(255, 200, 111);
    private static readonly Brush Seat = Ink(37, 39, 43);
    private static readonly Brush SeatEdge = Ink(94, 97, 103);

    // Set by the Start window; null draws Spark without a hat.
    internal string? Accessory {get;set;}
    // Where the island Spark's faceplate sits in the units the accessory art is drawn in.
    private static readonly Rect AccessoryFace=AssistantOrb.SparkRect(253,258,765,609);

    private bool poseSet;
    private bool poseAnimated;
    private bool feetSwinging;
    private double turnTarget;

    private double Turn => (double)GetValue(TurnProperty);
    private double FootPhase => (double)GetValue(FootPhaseProperty);
    internal double HeadTurn => Turn * 5;
    internal double LookOffset => Turn * 5.5;
    internal double LeftFootSwing => FootPhase * 13;
    internal double RightFootSwing => -FootPhase * 13;

    internal static Geometry HitContour(Rect lane, bool left)
    {
        double size = CornerStartIcon.SparkSize;
        var outline = new GeometryGroup
        {
            FillRule = FillRule.Nonzero,
            Children =
            {
                // Keep the translated head and both moving feet inside the native window region.
                new RectangleGeometry(new Rect(8, -4, 84, 82), 10, 10),
                new RectangleGeometry(new Rect(0, 75, 100, 17), 3, 3),
                new RectangleGeometry(new Rect(12, 81, 76, 24), 6, 6)
            },
            Transform = new MatrixTransform(size / 100, 0, 0, size / 100,
                left ? lane.Left : lane.Right - size, lane.Top + (lane.Height - size) / 2)
        };
        outline.Freeze();
        return outline;
    }

    internal CornerStartSpark(double size)
    {
        Width = Height = size;
        IsHitTestVisible = false;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        Unloaded += (_, _) =>
        {
            Settle(TurnProperty, 0);
            Settle(FootPhaseProperty, 0);
            poseSet = false;
            feetSwinging = false;
        };
    }

    internal void SetPose(bool open, bool towardRight, bool hovered, bool animate)
    {
        double destination = open ? (towardRight ? 1 : -1) : 0;
        if (!animate)
        {
            if (!poseSet || poseAnimated || destination != turnTarget)
                Settle(TurnProperty, destination);
            if (!poseSet || poseAnimated)
                Settle(FootPhaseProperty, 0);
        }
        else
        {
            if (!poseSet || destination != turnTarget)
                EaseTo(TurnProperty, destination, 190);
            if (hovered != feetSwinging)
            {
                if (hovered)
                    StartFootSwing();
                else
                    EaseTo(FootPhaseProperty, 0, 170);
            }
        }

        turnTarget = destination;
        feetSwinging = hovered && animate;
        poseAnimated = animate;
        poseSet = true;
    }

    protected override void OnRender(DrawingContext drawing)
    {
        double scale = Math.Min(ActualWidth, ActualHeight) / 100;
        if (scale <= 0) return;

        bool highContrast = Accessibility.HighContrast;
        drawing.PushTransform(new TranslateTransform((ActualWidth - 100 * scale) / 2, (ActualHeight - 100 * scale) / 2));
        drawing.PushTransform(new ScaleTransform(scale, scale));

        var look=SparkAccessoryArt.Look(Accessory);
        var toStart=new Matrix(66/AccessoryFace.Width,0,0,55/AccessoryFace.Height,17-AccessoryFace.X*66/AccessoryFace.Width,2-AccessoryFace.Y*55/AccessoryFace.Height);
        // A tall hat makes Spark sit a little smaller so it stays inside the window.
        double top=look==null?0:toStart.Transform(new Point(0,SparkAccessoryArt.Top(look,false))).Y;
        double fit=top<-4?Math.Clamp(109/(105-top),.75,1):1;
        drawing.PushTransform(new ScaleTransform(fit,fit,50,105));

        // The arms rest on the ledge, while the boots hang in front of its edge.
        Brush seatFill = highContrast ? SystemColors.WindowBrush : Seat;
        Brush seatEdge = highContrast ? SystemColors.WindowTextBrush : SeatEdge;
        drawing.DrawRoundedRectangle(seatFill, null, new Rect(0, 77, 100, 13), 3, 3);
        drawing.DrawRoundedRectangle(seatEdge, null, new Rect(0, 77, 100, 1.8), .9, .9);

        drawing.PushTransform(new ScaleTransform(-1, 1, 50, 0));
        drawing.DrawImage(Arm, new Rect(63, 53, 23, 29));
        drawing.Pop();
        drawing.DrawImage(Arm, new Rect(63, 53, 23, 29));
        drawing.DrawImage(Body, new Rect(29, 54, 42, 23));
        DrawFoot(drawing, LeftFoot, new Rect(24, 73, 24, 24), 39, -9, LeftFootSwing);
        DrawFoot(drawing, RightFoot, new Rect(52, 73, 24, 24), 61, 9, RightFootSwing);

        // Shift and turn the shell as well as the eyes, leaving the body planted.
        drawing.PushTransform(new TranslateTransform(Turn * 2.4, 0));
        drawing.PushTransform(new RotateTransform(HeadTurn, 50, 55));
        drawing.PushTransform(new ScaleTransform(1 - Math.Abs(Turn) * .04, 1, 50, 55));
        drawing.DrawImage(Faceplate, new Rect(17, 2, 66, 55));
        if (highContrast)
            drawing.DrawRoundedRectangle(null, new Pen(SystemColors.WindowTextBrush, 1.8),
                new Rect(18.5, 4, 63, 51), 8, 8);
        drawing.DrawRoundedRectangle(highContrast ? SystemColors.WindowBrush : Screen,
            null, new Rect(30, 16, 40, 30), 5, 5);
        Brush eyes = highContrast ? SystemColors.WindowTextBrush : Eyes;
        drawing.DrawRoundedRectangle(eyes, null, new Rect(42 + LookOffset, 29, 5, 6.5), 1.5, 1.5);
        drawing.DrawRoundedRectangle(eyes, null, new Rect(53 + LookOffset, 29, 5, 6.5), 1.5, 1.5);
        if(look!=null)
        {
            drawing.PushTransform(new MatrixTransform(toStart));
            SparkAccessoryArt.Draw(drawing,look.Head);
            SparkAccessoryArt.Draw(drawing,look.Tip);
            drawing.Pop();
        }
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
    }

    private void StartFootSwing()
    {
        var animation = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(1280),
            RepeatBehavior = RepeatBehavior.Forever
        };
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(FootPhase, KeyTime.FromPercent(0)));
        animation.KeyFrames.Add(SwingKey(1, .25));
        animation.KeyFrames.Add(SwingKey(0, .5));
        animation.KeyFrames.Add(SwingKey(-1, .75));
        animation.KeyFrames.Add(SwingKey(FootPhase, 1));
        StartMotion.Pace(animation);
        BeginAnimation(FootPhaseProperty, animation);
    }

    private static EasingDoubleKeyFrame SwingKey(double value, double progress) =>
        new(value, KeyTime.FromPercent(progress), new SineEase { EasingMode = EasingMode.EaseInOut });

    private void EaseTo(DependencyProperty property, double target, int milliseconds)
    {
        double origin = (double)GetValue(property);
        if (Math.Abs(origin - target) < .001)
        {
            Settle(property, target);
            return;
        }
        SetValue(property, target);
        var animation = new DoubleAnimation(origin, target, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        StartMotion.Pace(animation);
        BeginAnimation(property, animation);
    }

    private void Settle(DependencyProperty property, double value)
    {
        SetValue(property, value);
        BeginAnimation(property, null);
    }

    private static void DrawFoot(DrawingContext drawing, ImageSource image, Rect bounds,
        double hinge, double baseAngle, double swing)
    {
        drawing.PushTransform(new TranslateTransform(0, -.14 * swing));
        drawing.PushTransform(new RotateTransform(baseAngle + swing, hinge, 74));
        drawing.DrawImage(image, bounds);
        drawing.Pop();
        drawing.Pop();
    }

    // Spark's head alone, looking straight ahead: small places such as the dock have no room for the seat.
    internal static Drawing Head()
    {
        bool highContrast = Accessibility.HighContrast;
        var head = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(head, BitmapScalingMode.HighQuality);
        using (var drawing = head.Open())
        {
            drawing.DrawRectangle(Brushes.Transparent, null, new Rect(-3, -11.5, 72, 72));
            drawing.DrawImage(Faceplate, new Rect(0, 5.5, 66, 55));
            // The antenna stands where the island Spark has it, in the units of the faceplate above.
            var antenna = AssistantOrb.SparkRect(230, 70, 191, 193);
            double across = 66 / AccessoryFace.Width, along = 55 / AccessoryFace.Height;
            drawing.DrawImage(Antenna, new Rect((antenna.X - AccessoryFace.X) * across, 5.5 + (antenna.Y - AccessoryFace.Y) * along, antenna.Width * across, antenna.Height * along));
            if (highContrast)
                drawing.DrawRoundedRectangle(null, new Pen(SystemColors.WindowTextBrush, 1.8), new Rect(1.5, 7.5, 63, 51), 8, 8);
            drawing.DrawRoundedRectangle(highContrast ? SystemColors.WindowBrush : Screen, null, new Rect(13, 19.5, 40, 30), 5, 5);
            Brush eyes = highContrast ? SystemColors.WindowTextBrush : Eyes;
            drawing.DrawRoundedRectangle(eyes, null, new Rect(25, 32.5, 5, 6.5), 1.5, 1.5);
            drawing.DrawRoundedRectangle(eyes, null, new Rect(36, 32.5, 5, 6.5), 1.5, 1.5);
        }
        return head;
    }

    private static ImageSource LoadPart(string part)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri("pack://application:,,,/Assets/Spark/" + part + ".png");
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static Brush Ink(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}
