using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Advance the store clock and light the neighbourhood based on the time of day.
public sealed class DayNightCycle : MonoBehaviour
{
    const int MinutesPerDay = 24 * 60;

    // Pacing and scene references for the clock and outdoor lighting.
    [SerializeField, Min(30f), Tooltip("Real-time seconds for one full in-game day.")]
    float secondsPerDay = 480f;
    [SerializeField, Range(0f, 23.99f)] float startingHour = 8f;
    [SerializeField, Range(0.01f, 24f)] float closingHour = 20f;
    [SerializeField, Min(0f), Tooltip("Cloud panorama drift in degrees per real-time second.")]
    float cloudDriftSpeed = 1f;
    [SerializeField] Text clockText;
    [SerializeField] Light sun;
    [SerializeField] Light[] exteriorLights;

    // Lighting colors blend from cool nights through warm twilight to bright daylight.
    static readonly Color NightSky = new Color32(42, 53, 83, 255);
    static readonly Color DaySky = new Color32(138, 168, 202, 255);
    static readonly Color NightHorizon = new Color32(27, 36, 56, 255);
    static readonly Color DayHorizon = new Color32(144, 155, 170, 255);
    static readonly Color NightGround = new Color32(17, 22, 29, 255);
    static readonly Color DayGround = new Color32(77, 71, 64, 255);
    static readonly Color DaySun = new Color32(255, 247, 229, 255);
    static readonly Color Twilight = new Color32(244, 157, 118, 255);
    static readonly int SkyTint = Shader.PropertyToID("_SkyTint");
    static readonly int GroundColor = Shader.PropertyToID("_GroundColor");
    static readonly int Exposure = Shader.PropertyToID("_Exposure");
    static readonly int DayBlend = Shader.PropertyToID("_DayBlend");
    static readonly int DayRotation = Shader.PropertyToID("_DayRotation");

    double elapsedMinutes;
    int displayedMinute = -1;
    int dayNumber = 1;
    bool trading;
    double ClosingMinute => Mathf.Clamp(closingHour, startingHour + .01f, 24f) * 60d;
    public bool HasReachedClosingTime => elapsedMinutes >= ClosingMinute;
    float daytimeIntensity;
    Material originalSky;
    Material runtimeSky;
    bool canRotateClouds;
    float cloudRotation;

    // Set the starting time and make a scene-local copy of the sky material.
    void Awake()
    {
        elapsedMinutes = startingHour * 60d;
        daytimeIntensity = sun.intensity;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        originalSky = RenderSettings.skybox;
        if (originalSky != null && originalSky.HasProperty(Exposure)
            && originalSky.HasProperty(SkyTint) && originalSky.HasProperty(GroundColor))
        {
            runtimeSky = new Material(originalSky);
            RenderSettings.skybox = runtimeSky;
            canRotateClouds = runtimeSky.HasProperty(DayRotation);
            if (canRotateClouds)
            {
                cloudRotation = runtimeSky.GetFloat(DayRotation);
            }
        }
        UpdateClock();
        UpdateLighting();
    }

    // Let clouds drift during morning prep as well as during trading.
    void Update()
    {
        if (canRotateClouds && cloudDriftSpeed > 0f && Time.deltaTime > 0f)
        {
            cloudRotation = Mathf.Repeat(cloudRotation + cloudDriftSpeed * Time.deltaTime, 360f);
            runtimeSky.SetFloat(DayRotation, cloudRotation);
        }

        if (!trading)
        {
            return;
        }

        elapsedMinutes = System.Math.Min(ClosingMinute, elapsedMinutes + Time.deltaTime * (MinutesPerDay / secondsPerDay));
        UpdateClock();
        UpdateLighting();
    }

    // Reset to opening time while the player prepares, then advance only during trading.
    public void PrepareDay(int day)
    {
        dayNumber = day;
        elapsedMinutes = startingHour * 60d;
        SetTrading(false);
        displayedMinute = -1;
        UpdateClock();
        UpdateLighting();
    }

    public void SetTrading(bool open)
    {
        trading = open;
    }

    // Display the current day and time.
    void UpdateClock()
    {
        int minute = (int)elapsedMinutes;
        if (minute == displayedMinute)
        {
            return;
        }

        displayedMinute = minute;
        clockText.text = $"Day {dayNumber}  ·  {minute / 60:00}:{minute % 60:00}";
    }

    // Move the sun and blend the sky, ambient light and exterior lamp intensity.
    void UpdateLighting()
    {
        float hour = (float)(elapsedMinutes % MinutesPerDay) / 60f;
        float orbit = (hour - 6f) * 15f;
        float elevation = Mathf.Sin(orbit * Mathf.Deg2Rad) * 65f;
        float sunlight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 24f, elevation));
        float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-10f, 24f, elevation));
        float twilight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(elevation) / 18f);

        sun.transform.rotation = Quaternion.Euler(elevation, orbit - 120f, 0f);
        sun.intensity = daytimeIntensity * sunlight;
        sun.color = Color.Lerp(DaySun, Twilight, twilight * .55f);

        RenderSettings.ambientSkyColor = Color.Lerp(NightSky, DaySky, daylight);
        RenderSettings.ambientEquatorColor = Color.Lerp(Color.Lerp(NightHorizon, DayHorizon, daylight), Twilight, twilight * .19f);
        RenderSettings.ambientGroundColor = Color.Lerp(NightGround, DayGround, daylight);
        RenderSettings.reflectionIntensity = Mathf.Lerp(.18f, 1f, daylight);

        if (runtimeSky != null)
        {
            Color skyTint = Color.Lerp(new Color32(57, 71, 118, 255), new Color32(128, 128, 128, 255), daylight);
            runtimeSky.SetColor(SkyTint, Color.Lerp(skyTint, Twilight, twilight * .30f));
            runtimeSky.SetColor(GroundColor, Color.Lerp(NightGround, DayGround, daylight));
            runtimeSky.SetFloat(Exposure, Mathf.Lerp(.14f, 1.26f, daylight));

            // Fade the sunny panorama in after sunrise and out before sunset.
            if (runtimeSky.HasProperty(DayBlend))
            {
                runtimeSky.SetFloat(DayBlend, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 32f, elevation)));
            }
        }

        // Exterior fixtures turn on at dusk and switch off after sunrise.
        foreach (Light fixture in exteriorLights)
        {
            if (fixture != null)
            {
                fixture.enabled = elevation < 2f;
            }
        }
    }

    // Release the runtime sky without changing the source material.
    void OnDestroy()
    {
        if (runtimeSky != null)
        {
            if (RenderSettings.skybox == runtimeSky)
            {
                RenderSettings.skybox = originalSky;
            }
            Destroy(runtimeSky);
        }
    }
}
