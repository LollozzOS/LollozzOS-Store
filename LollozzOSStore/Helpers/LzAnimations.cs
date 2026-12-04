using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace LollozzOSStore.Helpers;

// (LollozzOS) piccole animazioni Composition riutilizzabili
public static class LzAnimations
{
    public static void Entrance(UIElement element, int index)
    {
        try
        {
            // Animazioni "facade" sull'UIElement (Opacity/Translation): NON si usa
            // ElementCompositionPreview.GetElementVisual, altrimenti l'effetto al passaggio del
            // mouse (CenterPoint/Scale sull'elemento) va in conflitto e manda in crash l'app.
            var compositor = Microsoft.UI.Xaml.Media.CompositionTarget.GetCompositorForCurrentThread();

            var delay = TimeSpan.FromMilliseconds(Math.Min(index, 12) * 35);
            var duration = TimeSpan.FromMilliseconds(420);
            var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1f));

            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0f, 0f);
            fade.InsertKeyFrame(1f, 1f, ease);
            fade.Duration = duration;
            fade.DelayTime = delay;
            fade.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
            fade.Target = "Opacity";

            var slide = compositor.CreateVector3KeyFrameAnimation();
            slide.InsertKeyFrame(0f, new Vector3(0, 24, 0));
            slide.InsertKeyFrame(1f, Vector3.Zero, ease);
            slide.Duration = duration;
            slide.DelayTime = delay;
            slide.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
            slide.Target = "Translation";

            element.StartAnimation(fade);
            element.StartAnimation(slide);
        }
        catch
        {
            // animazione solo estetica: mai bloccare il caricamento
        }
    }

    // piccolo "pop" (es. cuore dei Preferiti)
    public static void Pop(FrameworkElement element)
    {
        try
        {
            var compositor = Microsoft.UI.Xaml.Media.CompositionTarget.GetCompositorForCurrentThread();
            element.CenterPoint = new Vector3((float)(element.ActualWidth / 2), (float)(element.ActualHeight / 2), 0);
            var pop = compositor.CreateVector3KeyFrameAnimation();
            pop.InsertKeyFrame(0f, new Vector3(1f, 1f, 1f));
            pop.InsertKeyFrame(0.4f, new Vector3(1.35f, 1.35f, 1f));
            pop.InsertKeyFrame(1f, new Vector3(1f, 1f, 1f));
            pop.Duration = TimeSpan.FromMilliseconds(320);
            pop.Target = "Scale";
            element.StartAnimation(pop);
        }
        catch
        {
        }
    }
}

// (LollozzOS) pulsazione viola al passaggio del mouse, come i pulsanti delle altre app LollozzOS.
// Cerca nella scheda due livelli trasparenti chiamati "LzHoverRing" (bordo) e "LzHoverGlow" (alone)
// e ne fa pulsare l'opacità con uno Storyboard XAML (nessun accesso al Visual di Composition).
public static class LzHover
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, Microsoft.UI.Xaml.Media.Animation.Storyboard> _pulse = new();
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, Microsoft.UI.Xaml.Media.Animation.Storyboard> _fade = new();

    public static void Enter(object sender)
    {
        try
        {
            if (sender is not FrameworkElement card)
                return;
            var layers = FindLayers(card);
            if (layers.Count == 0)
                return;

            if (_fade.TryGetValue(card, out var oldFade))
                oldFade.Stop();

            if (!_pulse.TryGetValue(card, out var sb))
            {
                sb = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
                foreach (var layer in layers)
                {
                    var anim = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimation
                    {
                        From = 1.0,
                        To = 0.35,
                        Duration = new Duration(TimeSpan.FromMilliseconds(850)),
                        AutoReverse = true,
                        RepeatBehavior = Microsoft.UI.Xaml.Media.Animation.RepeatBehavior.Forever,
                        EasingFunction = new Microsoft.UI.Xaml.Media.Animation.SineEase
                        {
                            EasingMode = Microsoft.UI.Xaml.Media.Animation.EasingMode.EaseInOut,
                        },
                    };
                    Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(anim, layer);
                    Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(anim, "Opacity");
                    sb.Children.Add(anim);
                }
                _pulse.AddOrUpdate(card, sb);
            }
            sb.Begin();
        }
        catch
        {
            // effetto solo estetico
        }
    }

    public static void Exit(object sender)
    {
        try
        {
            if (sender is not FrameworkElement card)
                return;
            var layers = FindLayers(card);
            if (layers.Count == 0)
                return;

            if (_pulse.TryGetValue(card, out var sb))
                sb.Stop();

            if (!_fade.TryGetValue(card, out var fade))
            {
                fade = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
                foreach (var layer in layers)
                {
                    var anim = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimation
                    {
                        From = 0.7,
                        To = 0.0,
                        Duration = new Duration(TimeSpan.FromMilliseconds(220)),
                    };
                    Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(anim, layer);
                    Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(anim, "Opacity");
                    fade.Children.Add(anim);
                }
                _fade.AddOrUpdate(card, fade);
            }
            fade.Begin();
        }
        catch
        {
            // effetto solo estetico
        }
    }

    private static List<FrameworkElement> FindLayers(DependencyObject root)
    {
        var found = new List<FrameworkElement>(2);
        Walk(root, 0, found);
        return found;
    }

    private static void Walk(DependencyObject node, int depth, List<FrameworkElement> found)
    {
        if (depth > 4 || found.Count >= 2)
            return;
        var count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node);
        for (var i = 0; i < count; i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i);
            if (child is FrameworkElement fe && (fe.Name == "LzHoverRing" || fe.Name == "LzHoverGlow"))
                found.Add(fe);
            else
                Walk(child, depth + 1, found);
        }
    }
}
