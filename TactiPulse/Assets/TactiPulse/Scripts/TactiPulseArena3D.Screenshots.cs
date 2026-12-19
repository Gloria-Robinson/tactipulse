using System;
using System.Collections;
using System.IO;
using TactiPulse.Core;
using UnityEngine;

namespace TactiPulse
{
    /// <summary>
    /// Store-page screenshot mode. Launch a player with
    /// <c>-tactipulse-screenshots &lt;folder&gt;</c>: the game drives a real run through the booth flow,
    /// captures welcome, preview, live arenas and results, then quits. Inactive otherwise.
    /// </summary>
    public sealed partial class TactiPulseArena3D
    {
        private const string ScreenshotArg = "-tactipulse-screenshots";

        private void StartScreenshotModeIfRequested()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, ScreenshotArg);
            if (index < 0 || index + 1 >= args.Length) return;
            StartCoroutine(CaptureStorePage(args[index + 1]));
        }

        private IEnumerator CaptureStorePage(string folder)
        {
            Directory.CreateDirectory(folder);
            AudioListener.volume = 0f;       // Silent capture, but the HUD still shows sound ON.
            reducedEffects = false;

            // 0. Home and map select.
            yield return Capture(folder, "00-home", 1.5f);
            menuScreen = MenuScreen.Maps;
            yield return Capture(folder, "00-maps", 1f);

            // 1. Loadout: a filled-in form.
            menuScreen = MenuScreen.Loadout;
            nickname = "C9 FAN";
            countryCode = "TZ";
            profile = DifficultyProfile.For(Difficulty.Operative);
            yield return Capture(folder, "01-welcome", 1.5f);

            // 2. Arena 1 Preview with patrol routes.
            StartRunForTests(nickname, Difficulty.Operative);
            yield return Capture(folder, "02-arena1-preview", 1.2f);
            yield return LiveThenExtract(2.5f, null, null);

            // 3. Arena 2 Preview (mines, laser gate) then live combat.
            yield return Capture(folder, "03-arena2-preview", 1.2f);
            yield return LiveThenExtract(3.5f, folder, "04-arena2-live");

            // 4. Arena 3 live, every obstacle type at once.
            yield return LiveThenExtract(3.5f, folder, "05-arena3-live");

            celebrationTimer = 0f;
            // 5. Results card after the run is recorded.
            yield return Capture(folder, "06-results", 1.5f);
            Debug.Log($"[TactiPulse] Screenshots written to {folder}");
            Application.Quit();
        }

        private IEnumerator LiveThenExtract(float liveSeconds, string folder, string shot)
        {
            SkipPreviewForTests();
            if (shot != null) yield return Capture(folder, shot, liveSeconds);
            else yield return new WaitForSeconds(liveSeconds);
            health = Mathf.Max(health, 60f);      // Keep the run alive for later shots.
            ForceExtractionForTests();
            yield return null;
            yield return null;
        }

        private static IEnumerator Capture(string folder, string name, float settleSeconds)
        {
            yield return new WaitForSeconds(settleSeconds);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForEndOfFrame();
            yield return null;
        }
    }
}
