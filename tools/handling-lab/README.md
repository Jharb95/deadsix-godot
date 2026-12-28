# Dead Six handling lab

Compare the Falke E3, Kaze S5 and Hoshi RS9 on a flat test track. Both labs run separately from the main game.

## Try the E30 in Unity

Open `tools/handling-lab/Unity` as a separate project in **Unity 6000.7.1f1**. Open `Assets/Driving.unity` and press **Play**. The lab starts in the red Falke E3 with the latest handbrake tuning.

Steer into a corner with **A** or **D**, tap **Space**, then release it and drive out with **W**. Hold **Space** longer for a bigger rotation. Press **B** to compare against Stock. See the [Unity controls, build instructions and test results](Unity/README.md).

![Red Falke E3 in the standalone Unity lab](E30-front.png)

## Try the browser preview

The browser preview uses the earlier handling presets. The E30 bodywork, turbo and revised handbrake are in the Unity lab.

Open **Benchmarks.html** locally in Chrome or Edge for the 48 automated runs. This works immediately and always uses the built-in presets.

For manual driving, run the following once from the repository root with Python 3.8 or newer.

```sh
python tools/handling-lab/prepare.py
```

Open **tools/handling-lab/Drive.html** in a browser with WebGL 2 enabled. The script reads the three models and their textures from `unity/Assets/Resources/Cars`. It writes offline copies to the ignored `Preview/Cars/` folder. Run it again after changing models. You can then copy this lab folder anywhere, including the generated files, and play offline. No server or additional packages are needed.

- **B** compares Stock with the last selected preset. **Tuned** starts selected. Light has quicker response and firmer suspension. Test isolates the suspension changes.
- **1 / 2 / 3** select a car. **W / S** accelerate, brake or reverse. **A / D** steer. **Space** applies the handbrake. Arrow keys also work.
- **C** switches camera. **R** resets. **P** pauses. **V** runs the 70 km/h body roll comparison.
- **T** opens the sliders. Changes stay local to the browser per car and preset. Reset restores that preset. Export JSON saves the multipliers for reference.

## What to look for

Try a quick left-right past the cones and let go of the steering. Does the body settle without rocking? Then take the right turn to the circular pad and tap the handbrake. Check how easily you can catch the slide. The barriers and cones are visual guides only.

| Car | Peak lean at 70 km/h, Stock → Tuned | Rebound, Stock → Tuned | 0–100 km/h, Stock → Tuned |
|---|---:|---:|---:|
| Falke E3 | 5.92° → 4.23° | 0.61° → 0.12° | 6.28 → 5.28 s |
| Kaze S5 | 4.96° → 3.44° | 0.43° → 0.05° | 5.70 → 4.82 s |
| Hoshi RS9 | 5.12° → 3.64° | 0.44° → 0.07° | 5.30 → 4.36 s |

The selected settings in [settings.js](Preview/settings.js) increase anti-roll force and damping, shorten the shift interruption and adjust throttle and brake response. Vehicle mass stays the same. Steering retains full input through 45 km/h. Large steering inputs taper toward the car's high-speed multiplier at 90 km/h. Small controller inputs change less. Compared with Light, the cars slide less in the 110 km/h slalom and slightly more in the 50 km/h slalom.

These are browser measurements. [physics.js](Preview/physics.js) adapts the [Unity handling code](../../unity/Assets/Scripts/Cars/CarDrive.cs) and [mini simulation](../unity/mini/World.cs) at revision `26ca629`, with 20 ms steps on level ground. The standalone Unity tests also use a flat track. The full game's roads and camera still need separate testing.

## Renderer

The included browser bundle uses Three.js 0.180.0 and GLTFLoader under the [MIT license](Preview/Three-LICENSE.txt). To reproduce it in a separate build directory with a copy of `vendor.js`, install `three@0.180.0` and `esbuild@0.25.11`, then run `npx esbuild vendor.js --bundle --minify --format=iife --global-name=Vendor --outfile=three.min.js`. Copy the bundle and Three.js license into `Preview/`.
