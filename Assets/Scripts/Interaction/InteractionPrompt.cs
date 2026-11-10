using UnityEngine;

/// <summary>
/// The on-screen prompt: the interactable's single word just below the centre of the screen, with a bar that
/// fills while a hold-to-confirm action is held.
/// </summary>
public class InteractionPrompt : MonoBehaviour
{
    [SerializeField] private Interactor interactor;
    [Tooltip("Vertical position of the prompt, as a fraction of screen height from the top.")]
    [Range(0f, 1f)] [SerializeField] private float screenY = 0.58f;
    [Tooltip("Where the prompt sits while a document is open (below the page).")]
    [Range(0f, 1f)] [SerializeField] private float readingScreenY = 0.965f;
    [SerializeField] private int fontSize = 26;
    [SerializeField] private Color textColour = new Color(1f, 1f, 1f, 0.95f);
    [SerializeField] private Color holdColour = new Color(0.95f, 0.8f, 0.3f, 0.95f);
    [SerializeField] private float fadeSpeed = 10f;

    private GUIStyle style, shadow;
    private Texture2D white;
    private float alpha;
    private string shown = "";
    private bool shownHold;

    private void Awake()
    {
        if (interactor == null) interactor = FindAnyObjectByType<Interactor>();
    }

    private void Update()
    {
        var current = interactor != null ? interactor.Current : null;
        if (current != null) { shown = current.Prompt; shownHold = current.HoldToConfirm; }
        alpha = Mathf.MoveTowards(alpha, current != null ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
    }

    private void OnGUI()
    {
        if (alpha <= 0.001f || string.IsNullOrEmpty(shown)) return;
        GUI.depth = -10;   // over the document viewer and Papers
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            shadow = new GUIStyle(style);
            white = Texture2D.whiteTexture;
        }
        float scale = Screen.height / 1080f;
        style.fontSize = shadow.fontSize = Mathf.RoundToInt(fontSize * scale);
        bool reading = DocumentViewer.Instance != null && DocumentViewer.Instance.IsOpen;
        var rect = new Rect(0, Screen.height * (reading ? readingScreenY : screenY) - 20 * scale, Screen.width, 40 * scale);

        var old = GUI.color;
        shadow.normal.textColor = new Color(0, 0, 0, 0.6f * alpha);
        style.normal.textColor = new Color(textColour.r, textColour.g, textColour.b, textColour.a * alpha);
        GUI.Label(new Rect(rect.x + 2 * scale, rect.y + 2 * scale, rect.width, rect.height), shown, shadow);
        GUI.Label(rect, shown, style);

        if (shownHold)
        {
            // Track and fill under the word.
            float w = 90 * scale, h = 4 * scale, x = (Screen.width - w) / 2, y = rect.yMax + 2 * scale;
            GUI.color = new Color(1, 1, 1, 0.25f * alpha);
            GUI.DrawTexture(new Rect(x, y, w, h), white);
            GUI.color = new Color(holdColour.r, holdColour.g, holdColour.b, holdColour.a * alpha);
            GUI.DrawTexture(new Rect(x, y, w * (interactor != null ? interactor.HoldProgress : 0f), h), white);
        }
        GUI.color = old;
    }
}
