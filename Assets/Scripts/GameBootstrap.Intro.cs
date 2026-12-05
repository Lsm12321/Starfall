using UnityEngine;
using UnityEngine.UI;

public partial class GameBootstrap
{
    private const float IntroPlaybackSpeed = .5f;
    private const float IntroTitleStart = .91f;
    private const float IntroHoldEnd = 2.09f;
    private const float IntroDuration = 2.73f;
    private const float IntroSkipFade = .22f;
    private static bool launchIntroPlayed;

    private CanvasGroup launchIntro, introMenuInput, introWordmark;
    private StarfallIntroGraphic introOrbits;
    private Image introBackdrop;
    private float introTime, introClockStart = -1f, introSkipStart, introSkipAlpha;
    private bool introSkipping;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLaunchIntro() => launchIntroPlayed = false;

    private void TryPlayLaunchIntro()
    {
        if (launchIntroPlayed || State != RunState.Menu) return;
        launchIntroPlayed = true;

        // The menu is already laid out underneath the intro for the final crossfade.
        introMenuInput = statePanel.AddComponent<CanvasGroup>();
        introMenuInput.interactable = false;
        introMenuInput.blocksRaycasts = false;

        Image cover = NewUI<Image>("Launch intro", canvas.transform);
        Stretch(cover.rectTransform);
        cover.color = new Color(.004f, .011f, .022f);
        cover.raycastTarget = true;
        launchIntro = cover.gameObject.AddComponent<CanvasGroup>();
        RectTransform root = cover.rectTransform;

        Sprite ruins = SpriteResource("arena");
        if (ruins != null)
        {
            introBackdrop = Fill(root, "Ruins silhouette", ruins, new Color(.36f, .56f, .72f, .16f));
            var fitter = introBackdrop.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = ruins.rect.width / ruins.rect.height;
        }
        Fill(root, "Orbit halo", UiKit.Vignette, new Color(0f, .008f, .02f, .76f));
        introOrbits = NewUI<StarfallIntroGraphic>("Orbital animation", root);
        Stretch(introOrbits.rectTransform);
        introOrbits.Initialize(GameSettings.Particles);

        var wordmark = Node(root, "Launch wordmark", AnchorCC, Vector2.zero, new Vector2(940, 258));
        introWordmark = wordmark.gameObject.AddComponent<CanvasGroup>();
        introWordmark.blocksRaycasts = false;
        var title = MakeText(wordmark, "Starfall title", "STARFALL", 138, TextAnchor.MiddleCenter,
            AnchorCC, AnchorCC, AnchorCC, new Vector2(0, 29), new Vector2(940, 160), UiKit.TextMain, FontStyle.Bold, displayFont);
        // Keep the lockup proportional to the orbit on both viewport ratios.
        title.resizeTextForBestFit = false;
        title.fontSize = 138;
        title.horizontalOverflow = HorizontalWrapMode.Overflow;
        DropShadow(title, -3f);
        GlowText(title, UiKit.Alpha(GameRules.Cyan, .18f), 1.4f);
        MakeText(wordmark, "Last Light subtitle", "星陨 · 最后的微光", 23, TextAnchor.MiddleCenter,
            AnchorCC, AnchorCC, AnchorCC, new Vector2(0, -75), new Vector2(780, 46), GameRules.Gold, FontStyle.Bold, null);
        Art(wordmark, "Light below title", UiKit.Solid, UiKit.Alpha(GameRules.Cyan, .54f),
            AnchorCC, new Vector2(0, -115), new Vector2(108, 1.4f));
        Art(wordmark, "Last light", UiKit.Diamond, GameRules.Gold,
            AnchorCC, new Vector2(0, -115), new Vector2(7, 7));

        RenderLaunchIntro();
    }

    // Keep menu shortcuts and EventSystem selection from leaking through the launch overlay.
    private bool UpdateLaunchIntro()
    {
        if (launchIntro == null) return false;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) SkipLaunchIntro();

        if (introClockStart < 0f) introClockStart = Time.unscaledTime;
        introTime = (Time.unscaledTime - introClockStart) * IntroPlaybackSpeed;
        if (introTime >= IntroDuration || (introSkipping && Time.unscaledTime - introSkipStart >= IntroSkipFade))
        {
            launchIntro.blocksRaycasts = false;
            launchIntro.gameObject.SetActive(false);
            Destroy(launchIntro.gameObject);
            launchIntro = null;
            if (introMenuInput != null)
            {
                introMenuInput.interactable = true;
                introMenuInput.blocksRaycasts = true;
                Destroy(introMenuInput);
                introMenuInput = null;
            }
            return true;
        }

        RenderLaunchIntro();
        return true;
    }

    private void SkipLaunchIntro()
    {
        if (launchIntro == null || introSkipping) return;
        introSkipStart = Time.unscaledTime;
        introSkipAlpha = launchIntro.alpha;
        introSkipping = true;
    }

    private void RenderLaunchIntro()
    {
        float reveal = Ease01(IntroTitleStart, 1.62f, introTime);
        launchIntro.alpha = 1f - Ease01(IntroHoldEnd, IntroDuration, introTime);
        if (introSkipping)
            launchIntro.alpha = Mathf.Min(launchIntro.alpha, introSkipAlpha * (1f - Ease01(introSkipStart, introSkipStart + IntroSkipFade, Time.unscaledTime)));
        introWordmark.alpha = reveal;
        var wordmark = (RectTransform)introWordmark.transform;
        wordmark.anchoredPosition = new Vector2(0f, Mathf.Lerp(-17f, 0f, reveal));
        wordmark.localScale = Vector3.one * Mathf.Lerp(.965f, 1f, reveal);
        if (introBackdrop != null)
        {
            introBackdrop.color = new Color(.36f, .56f, .72f, Mathf.Lerp(.15f, .48f, Ease01(.08f, 2.15f, introTime)));
            introBackdrop.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.055f, 1.02f, reveal);
        }
        introOrbits.Seek(introTime);
    }

    private static float Ease01(float from, float to, float time) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, time));
}
