using UnityEngine;

// Level 2 ("nine days until closing"): outside the high windows the sky races through day and night,
// about one day a minute, while the room itself stays still.
//
// Setup: Lighting > Environment > Skybox Material = a Skybox/Procedural material, Sun Source = this
// Directional Light. Put this script on the Directional Light. The room's own lighting stays baked; this
// light should be Realtime (or Mixed) so the moving window light falls across the dry pool.
[RequireComponent(typeof(Light))]
public class SkyTimeLapse : MonoBehaviour
{
    [Tooltip("Real seconds for one full day outside.")]
    public float secondsPerDay = 60f;

    [Tooltip("Compass heading of the sun's path; 270 puts it outside the window wall.")]
    public float heading = 270f;

    [Tooltip("Where in the day to start (0 = midnight, 0.5 = noon).")]
    [Range(0f, 1f)] public float startTime = 0.62f;

    public Gradient sunColour;
    public AnimationCurve sunIntensity;
    public Gradient ambientColour;

    Light sun;

    void Reset()
    {
        // Warm at the horizon, white at noon, dark at night.
        sunColour = new Gradient();
        sunColour.SetKeys(
            new[] {
                new GradientColorKey(new Color(0.2f, 0.25f, 0.45f), 0f),
                new GradientColorKey(new Color(1f, 0.6f, 0.4f), 0.25f),
                new GradientColorKey(new Color(1f, 0.97f, 0.92f), 0.5f),
                new GradientColorKey(new Color(1f, 0.55f, 0.35f), 0.75f),
                new GradientColorKey(new Color(0.2f, 0.25f, 0.45f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        sunIntensity = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.22f, 0f), new Keyframe(0.3f, 0.6f), new Keyframe(0.5f, 1.1f),
            new Keyframe(0.7f, 0.6f), new Keyframe(0.78f, 0f), new Keyframe(1f, 0f));
        ambientColour = new Gradient();
        ambientColour.SetKeys(
            new[] {
                new GradientColorKey(new Color(0.05f, 0.06f, 0.1f), 0f),
                new GradientColorKey(new Color(0.45f, 0.42f, 0.45f), 0.3f),
                new GradientColorKey(new Color(0.55f, 0.58f, 0.62f), 0.5f),
                new GradientColorKey(new Color(0.45f, 0.38f, 0.38f), 0.72f),
                new GradientColorKey(new Color(0.05f, 0.06f, 0.1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
    }

    void Awake()
    {
        sun = GetComponent<Light>();
        if (sunColour == null || sunIntensity == null || ambientColour == null)
            Reset();
    }

    void Update()
    {
        float t = Mathf.Repeat(startTime + Time.time / secondsPerDay, 1f);
        // t = 0.25 sunrise, 0.5 noon, 0.75 sunset.
        transform.rotation = Quaternion.Euler(t * 360f - 90f, heading, 0f);
        sun.color = sunColour.Evaluate(t);
        sun.intensity = sunIntensity.Evaluate(t);
        RenderSettings.ambientLight = ambientColour.Evaluate(t);
    }
}
