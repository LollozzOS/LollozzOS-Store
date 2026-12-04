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
}
