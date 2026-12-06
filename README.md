# CS2 Black Bars for AMD

A small Windows app that lets you play **Counter-Strike 2 in 4:3 (or 5:4 / 16:10) with black bars** on
AMD Radeon GPUs, in **Valve Matchmaking/Premier** and on **FACEIT**.

## Why this is needed

On AMD, CS2 at 1280x960 often comes out **stretched** even when you want black bars. That happens because
the driver sends 1280x960 to the monitor, and the monitor stretches it to fill the panel. To get black bars,
the **GPU** has to do the scaling and send the monitor its normal native resolution.

This app does that for you:

1. It sets your Windows desktop to the 4:3 resolution you choose (for example 1280x960).
2. It tells Windows/the AMD driver to scale it with **aspect-ratio scaling**. Your monitor keeps getting its
   native resolution and refresh rate (for example 1920x1080 @ 240 Hz), and you get black bars on the sides.
3. It starts CS2, or waits while you start it from Steam or FACEIT.
4. When CS2 closes, it puts your desktop back the way it was.

## Is it safe for VAC / FACEIT Anti-Cheat?

The app only uses the standard Windows display API, the same one Windows *Settings > Display* uses to change
resolution. It **never** opens, reads, writes or injects into `cs2.exe`, and it doesn't change any game files.
The only thing it does with the game is check whether a process called `cs2` is running, so it knows when
to restore your desktop. Changing your resolution and scaling is a normal display setting, like picking
"Preserve aspect ratio" in AMD Software yourself.

## Download / build

* **Download:** get `CS2BlackBars.exe` from the GitHub **Actions** tab (latest "Build" run, under *Artifacts*)
  or from **Releases**. It's a single self-contained exe, so you don't need to install .NET.
* **Build it yourself:** install the [.NET 8 SDK](https://dotnet.microsoft.com/download) and run `build.bat`.
  The exe ends up in `publish\`.

## How to use

### Matchmaking / Premier
1. Run `CS2BlackBars.exe`.
2. Pick your monitor, a resolution (for example **1280 x 960 (4:3)**) and **Black bars**.
3. Leave *Launch CS2 through Steam* ticked and click **Apply & Play**.
4. Play. When you quit CS2, your normal resolution comes back automatically.

### FACEIT
1. Start the **FACEIT client / anti-cheat** as usual.
2. Run `CS2BlackBars.exe`, **untick** *Launch CS2 through Steam*, and click **Apply & Play**.
3. Start CS2 the way you normally do (the FACEIT client's play button or Steam).
4. When CS2 closes, your desktop is restored.

### CS2 video settings (one time)
In CS2, go to *Settings > Video*:
* **Aspect Ratio:** Normal 4:3
* **Resolution:** the same one you picked in the app (for example 1280x960)
* **Display Mode:** **Fullscreen Windowed** gives the most reliable black bars, because CS2 then uses the
  desktop resolution the app set. **Fullscreen** usually works too, since the resolutions match. If Fullscreen
  stretches on your PC, switch to Fullscreen Windowed.

## Troubleshooting

| Problem | Fix |
|---|---|
| No 4:3 resolutions in the list | AMD Software: Adrenalin Edition → *Gaming → Display* → turn **GPU Scaling ON**, then click *Refresh* in the app. |
| Error "refused ... with this scaling mode" | AMD Software → *Gaming → Display* → **GPU Scaling: ON**, **Scaling Mode: Preserve aspect ratio**. Try again. |
| Log says *"the AMD driver is sending 1280x960 straight to the monitor"* | Same fix as above. Alternatively, set your monitor's own OSD aspect mode to **Aspect / 4:3 / 1:1**. |
| Still stretched in game but the desktop has black bars | Use **Fullscreen Windowed** in CS2. |
| Desktop stayed at 4:3 (PC crashed, app closed early, etc.) | Open the app again. It offers to restore your desktop. Or click **Restore desktop now**. Windows *Settings > Display* also works. |
| Want stretched instead | Pick **Stretched** in the app. |

Settings and restore info are stored in `%LOCALAPPDATA%\CS2BlackBars\`.

## Requirements

* Windows 10 or 11, 64-bit
* Any GPU. The app is made for AMD, but it uses the generic Windows API, so it also works on NVIDIA/Intel.
