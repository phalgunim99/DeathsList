using UnityEngine;

/// <summary>
/// The title image's drift: a push from <see cref="scaleFrom"/> to <see cref="scaleTo"/> over
/// <see cref="pushSeconds"/> with a small pan towards the point of interest (the figure), then easing back over the
/// same time, looping. A cosine, so it never starts or stops abruptly. Almost imperceptible by design.
/// The image itself fills the screen as COVER (an AspectRatioFitter set to Envelope Parent); this only scales and
/// shifts it, and the minimum scale keeps every edge off screen.
/// </summary>
public class TitleBackdropDrift : MonoBehaviour
{
    [SerializeField] private RectTransform image;
    [SerializeField] private float scaleFrom = 1.08f, scaleTo = 1.12f;
    [SerializeField] private float pushSeconds = 45f;
    [Tooltip("Pan distance at the end of the push, in canvas units (the canvas is 1080 high).")]
    [SerializeField] private float panDistance = 15f;
    [Tooltip("The point to move towards, in the image's 0-1 UV space (the figure).")]
    [SerializeField] private Vector2 focus = new Vector2(0.68f, 0.42f);

    private float start;

    private void OnEnable() => start = Time.unscaledTime;

    private void Update()
    {
        if (image == null) return;
        float k = 0.5f * (1f - Mathf.Cos((Time.unscaledTime - start) / (pushSeconds * 2f) * Mathf.PI * 2f));
        image.localScale = Vector3.one * Mathf.Lerp(scaleFrom, scaleTo, k);
        // Panning the view towards the figure moves the image the other way.
        Vector2 towards = (focus - new Vector2(0.5f, 0.5f)).normalized;
        image.anchoredPosition = -towards * panDistance * k;
    }
}
