using UnityEngine;
using UnityEngine.UI;

public partial class GameBootstrap
{
    private const float VictoryResultAt = 1.78f;
    private const float VictorySequenceDuration = 2.32f;
    private static readonly Color VictoryShade = new Color(.005f, .012f, .024f);

    internal bool IsCombatActive => State == RunState.Playing && !victoryPending;

    private bool victoryPending;
    private float victorySequenceStarted;
    private CanvasGroup victorySequence, victoryCaption, victoryResultInput;
    private Image victoryScrim, victoryHalo, victoryRing, victoryCore, victoryStreak;
    private RectTransform victoryArtwork;
    private VictorySpark[] victorySparks;

    private struct VictorySpark
    {
        public Image Image;
        public float Angle, Radius, Delay, Size;
        public Color Tint;
    }

    private void BeginVictorySequence()
    {
        if (!IsCombatActive || deathSequence) return;
        victoryPending = true;
        victorySequenceStarted = Time.unscaledTime;
        Time.timeScale = .28f;
        if (virtualJoystick != null) virtualJoystick.ResetInput();
        hudRoot.SetActive(false);

        victoryScrim = NewUI<Image>("Victory sequence", canvas.transform);
        RectTransform root = victoryScrim.rectTransform;
        Stretch(root);
        victoryScrim.raycastTarget = true;
        victorySequence = root.gameObject.AddComponent<CanvasGroup>();
        Fill(root, "Victory vignette", UiKit.Vignette, new Color(0f, .005f, .012f, .43f));
        victoryArtwork = Node(root, "Victory artwork", AnchorCC, Vector2.zero, new Vector2(1440f, 810f));
        var emblem = Node(victoryArtwork, "Opening gate", new Vector2(.5f, .59f), Vector2.zero, new Vector2(1f, 1f));
        victoryHalo = Art(emblem, "Gate halo", UiKit.Glow, GameRules.Cyan, AnchorCC, Vector2.zero, new Vector2(670f, 480f));
        victoryRing = Art(emblem, "Gate ripple", UiKit.Ring, GameRules.Cyan, AnchorCC, Vector2.zero, Vector2.one);
        victoryStreak = Art(emblem, "Open horizon", UiKit.Glow, GameRules.Gold, AnchorCC, Vector2.zero, Vector2.one);
        victoryCore = Art(emblem, "Last light", UiKit.Diamond, Color.white, AnchorCC, Vector2.zero, Vector2.one);
        BuildVictorySparks(emblem);

        var caption = Node(victoryArtwork, "Victory caption", AnchorCC, Vector2.zero, new Vector2(1060f, 194f));
        victoryCaption = caption.gameObject.AddComponent<CanvasGroup>();
        victoryCaption.blocksRaycasts = false;
        var title = MakeText(caption, "Victory sequence title", "THE NIGHT BREAKS", 70, TextAnchor.MiddleCenter,
            AnchorCC, AnchorCC, AnchorCC, new Vector2(0f, -53f), new Vector2(1060f, 110f), UiKit.TextMain, FontStyle.Bold, displayFont);
        GlowText(title, UiKit.Alpha(GameRules.Cyan, .31f), 1.5f);
        MakeText(caption, "Victory sequence subtitle", "航道已开启", 19, TextAnchor.MiddleCenter,
            AnchorCC, AnchorCC, AnchorCC, new Vector2(0f, -126f), new Vector2(720f, 36f), GameRules.Gold, FontStyle.Bold, null);
        RenderVictorySequence(0f);
    }

    private void BuildVictorySparks(RectTransform parent)
    {
        var random = new System.Random(917);
        int count = GameSettings.Particles == 0 ? 12 : GameSettings.Particles == 2 ? 42 : 28;
        victorySparks = new VictorySpark[count];
        for (int i = 0; i < count; i++)
        {
            Color tint = i % 5 == 0 ? GameRules.Gold : UiKit.Light(GameRules.Cyan, .45f);
            victorySparks[i] = new VictorySpark
            {
                Image = Art(parent, "Stardust", UiKit.Diamond, tint, AnchorCC, Vector2.zero, Vector2.one),
                Angle = (i + (float)random.NextDouble()) * Mathf.PI * 2f / count,
                Radius = Mathf.Lerp(180f, 520f, (float)random.NextDouble()),
                Delay = (float)random.NextDouble() * .28f,
                Size = Mathf.Lerp(3.8f, 10f, (float)random.NextDouble()),
                Tint = tint,
            };
        }
    }

    private bool UpdateVictorySequence()
    {
        if (!victoryPending) return false;
        float time = Time.unscaledTime - victorySequenceStarted;
        if (time >= VictoryResultAt && State != RunState.Victory)
        {
            Finish(true);
            victoryResultInput = statePanel.AddComponent<CanvasGroup>();
            victoryResultInput.interactable = false;
            victoryResultInput.blocksRaycasts = false;
        }
        if (time >= VictorySequenceDuration)
        {
            victorySequence.gameObject.SetActive(false);
            Destroy(victorySequence.gameObject);
            victoryResultInput.interactable = true;
            victoryResultInput.blocksRaycasts = true;
            Destroy(victoryResultInput);
            victoryPending = false;
            RefreshUI();
            return true;
        }
        RenderVictorySequence(time);
        return true;
    }

    private void RenderVictorySequence(float time)
    {
        Rect viewport = victoryScrim.rectTransform.rect;
        // Keep the lockup the same screen size when the canvas switches to the results layout.
        victoryArtwork.localScale = Vector3.one * Mathf.Min(viewport.width / 1440f, viewport.height / 810f);
        float reveal = Ease01(.58f, 1.06f, time);
        float pulse = Ease01(.47f, .88f, time) * (1f - .70f * Ease01(.91f, 1.61f, time));
        float fade = Ease01(VictoryResultAt, VictorySequenceDuration, time);
        float ringTravel = Ease01(.51f, 1.62f, time);
        victoryScrim.color = UiKit.Alpha(VictoryShade, .91f * Ease01(.07f, .83f, time));
        victorySequence.alpha = 1f - fade;
        victoryHalo.color = UiKit.Alpha(GameRules.Cyan, .68f * pulse);
        victoryRing.color = UiKit.Alpha(GameRules.Cyan, .74f * Ease01(.50f, .68f, time) * (1f - ringTravel));
        victoryRing.rectTransform.sizeDelta = new Vector2(1f, .57f) * Mathf.Lerp(95f, 700f, ringTravel);
        victoryStreak.color = UiKit.Alpha(GameRules.Gold, .85f * pulse + .27f * reveal);
        victoryStreak.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(38f, 640f, reveal), Mathf.Lerp(21f, 14f, reveal));
        victoryCore.color = UiKit.Alpha(Color.Lerp(UiKit.TextMain, GameRules.Gold, .22f), .96f * reveal);
        victoryCore.rectTransform.sizeDelta = Vector2.one * (24f + 17f * pulse);
        victoryCaption.alpha = reveal;
        ((RectTransform)victoryCaption.transform).anchoredPosition = Vector2.up * Mathf.Lerp(-15f, 0f, reveal);

        foreach (var spark in victorySparks)
        {
            float travel = Ease01(.06f + spark.Delay, .77f + spark.Delay * .38f, time);
            float breath = Ease01(.81f + spark.Delay, 1.69f, time);
            float angle = spark.Angle + .48f * travel + .28f * breath;
            float radius = Mathf.Lerp(spark.Radius, 24f, travel) + spark.Radius * .63f * breath;
            var rect = spark.Image.rectTransform;
            rect.anchoredPosition = new Vector2(Mathf.Cos(angle), .56f * Mathf.Sin(angle)) * radius;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg + 45f);
            float alpha = Ease01(spark.Delay, .30f + spark.Delay, time) * (1f - breath * .93f);
            rect.sizeDelta = new Vector2(spark.Size * (1.4f - breath * .5f), spark.Size * .62f);
            spark.Image.color = UiKit.Alpha(spark.Tint, alpha * .87f);
        }
    }
}
