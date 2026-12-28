# Dead Six · Unity handling lab

Open `tools/handling-lab/Unity` as a separate project with **Unity 6000.7.1f1**. Open `Assets/Driving.unity` and press **Play**. The lab starts on the Falke E3 in Tuned mode. All three cars are included in this project.

For a standalone Windows player, choose **Dead Six → Build Windows Car Lab** and run `Build/DeadSixLab.exe`. Keep the entire `Build` folder together if you move it to another PC.

## Drive and look around

Press **Page Up** once to look around with the mouse. The cursor hides and the camera follows mouse motion without holding a button. Press **Page Up** again to release the cursor for the on-screen controls. You can do this while driving. The selected camera and the car’s controls stay the same. The key hint at the bottom right shows the next action.

The lab starts with the cursor free. Pressing **Esc**, pausing or switching away releases the cursor. Press Page Up after resuming to enable mouse look again.

| Input | Action |
| --- | --- |
| W / S, A / D or arrows | Accelerate, brake or reverse, steer |
| Space · W + S | Handbrake · burnout at low speed |
| Shift + W | Hold for turbo in the Tuned Falke |
| 1 or keypad 1 | Select the Falke E3 |
| 2 · 3 | Kaze S5 · Hoshi RS9 |
| B | Switch between Stock and the latest Tuned while driving |
| V | Start or stop a 70 km/h comparison of lean and rebound |
| R · C | Reset the car · cycle chase, low rear and overhead views |
| Page Up | Toggle mouse look and a free pointer |
| Right mouse drag | Orbit in either rear view while the pointer is free |
| H · F11 | Toggle the instruments · toggle full screen |
| Esc · P | Dismiss results, stop a test or open the menu · pause or resume |

## Falke E3 with E30 M3 handling

In **Tuned**, the red two-door coupe gets a different drivetrain, dry-road tire grip and handbrake response. The Kaze and Hoshi keep their previous settings. Stock remains the original game baseline for comparison.

- Start turning in the lab before pressing **Space**. The rear wheels lock at the next physics tick. A tick lasts 20 ms. Each rear tire resists movement at its own point of contact, while the front tires still steer. The turn develops from momentum and tire forces. No target angle is set.
- Release **Space** and use **W** to drive out. Countersteering helps catch the tail. The clutch takes up over 0.14 seconds. **Shift + W** requests up to 60% extra power, reduced under hard steering. Turbo cuts while braking. There is no added propulsion with the throttle released.
- A long hold can rotate past 180°. If the car is sliding backward, the tires must slow that motion before it can accelerate forward. Holding the brake eventually uses up the car's momentum.

### Handbrake recovery

Only the Tuned Falke has the new recovery behavior. A light damping force slows the initial increase in rotation, then fades during a sustained slide. When Space is released, additional yaw damping tapers off over 0.4 seconds as the rear tires spin back up. Countersteering reduces this assistance. Turning in without the handbrake, turbo output and brake engagement timing remain unchanged.

Across 200 matching pulls of 0.10, 0.20, 0.40 and 0.60 seconds, mean sideways distance over the 2.5 seconds after release fell from **6.75 m to 4.03 m**. The distance measures absolute lateral speed relative to the car integrated over time. Average recovery time went from 1.06 to 0.77 seconds. Recovery requires forward motion, less than 3° of slip and yaw speed below 0.15 rad/s for the remainder of the measurement window. The [previous measurements](Measurements/e30-previous.csv) use the same inputs and sampling as the [current runs](Measurements/e30.csv).

At the 70 km/h setting with W and a 0.4-second pull, slip half a second after release fell from 17.1° to 6.4°. In the same half-second the car rotated an extra 3.3°, down from 13.0°. The [Windows player checks](Measurements/windows-recovery.csv) repeat this in both directions. Long holds still let the car spin, though it may take slightly longer to turn around.

### Reference and model limits

The [BMW AG technical sheet](https://www.ausmotive.com/downloads/BMW/M3-tech-specs-25yrs.pdf#page=1) and [BMW Group Classic E30 profile](https://www.bmwgroup-classic.com/en/models/bmw-classics/product-description-page.ad-239-1.bmw-m3-e30.html) inform the early European M3 setup. The original Falke already has a mass of 1,200 kg, rear drive and a wheelbase of 2.565 m. The model now uses the sport five-speed ratios of 3.72, 2.40, 1.77, 1.26 and 1.00, with a 3.25 final drive. The torque curve approximates the published 240 Nm at 4,750 rpm and 147 kW at 6,750 rpm. The engine and clutch use road speed during rear lock to avoid accidental downshifts.

The E30-inspired setup uses an estimated tire model, limited-slip differential, automatic clutch and shifts, steering assistance and yaw damping. The instant rear lock and optional turbo are game tuning choices. Neither the tire model nor the handling has been calibrated against measured E30 drift telemetry. The road is flat. Do not use the game to predict real-world behavior.

### Measured behavior

In the [500 corner-entry tests](Measurements/e30.csv), the Falke accelerates to 55, 70, 90, 100 or 115 km/h and turns for 0.3 seconds before braking. Trials cover both directions, ten hold times, and five exits covering W, turbo, coasting, countersteering and holding the turn for 0.4 seconds after release. At the 100 km/h setting, the car reaches about 103 km/h before braking. The table shows the change in heading from brake application to release with W held.

| Space held | Rotation on release | Speed on release |
| --- | ---: | ---: |
| 0.20 s | 8.2° | 100.1 km/h |
| 0.40 s | 20.7° | 96.7 km/h |
| 0.60 s | 35.6° | 93.1 km/h |
| 1.00 s | 71.5° | 84.0 km/h |
| 2.00 s | 168.7° | 55.2 km/h |
| 2.60 s | 219.2° | 39.1 km/h |

The [acceleration tests](Measurements/turbo.csv) recorded 0–100 km/h in 6.54 s with W and 5.84 s with Shift + W. The Windows player repeated both times.

[Turn tests](Measurements/turns.csv) also start braking and steering together. [Corner tests](Measurements/corners.csv) cover short taps, steady throttle, coast and sustained pulls. The [Windows brake tests](Measurements/windows-turns.csv) use a 0.3-second steering lead for the Falke only. [Windows driving checks](Measurements/windows-corners.csv) compare normal cornering to taps, and [roll checks](Measurements/windows.csv) reproduce the V comparison.

### Bodywork

See the [front](../E30-front.png), [rear](../E30-rear.png) and [side](../E30-side.png) captures from the player. The two reference photos guided the red wing, tail lamps, front air dam, lamp lenses, trim, mirrors and silver wheels. [LabCarArt.cs](Assets/Preview/LabCarArt.cs), [E30Nose.cs](Assets/Preview/E30Nose.cs) and [E30Wheels.cs](Assets/Preview/E30Wheels.cs) add visual geometry. The two exhaust mesh islands and their dark caps have moved to the left in the local Falke mesh. The body keeps the Falke shell and Dead Six plate. The new cosmetic parts have no colliders.

## Source and tests

[HandlingSetup.cs](Assets/Handling/HandlingSetup.cs) defines the profiles. Stock and Tuned are playable. Browser uses the web demo's settings in Unity, and Previous is the first native tune. Grip is the prior tune referred to as Prior in [CornerTests.cs](Assets/Preview/CornerTests.cs). The earlier suspension and drivetrain settings came from a [3,840-combination search](Measurements/grid.csv.gz) ranked by [select_setup.py](select_setup.py). The lab uses the [original car definitions](https://github.com/Jharb95/deadsix-godot/tree/26ca629888dd20aee7e9ea6d5a5c8fcc5b46efc3/unity/Assets/Scripts/Cars).

| Car | Anti-roll | Damping | Grip | Response | Front / rear peak tire angles | Extra rear grip at full effect |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Falke E3 | 3.08× | 2.22× | 0.77× | 1.15 | 8.5° / 8.25° | 12% |
| Kaze S5 | 3.40× | 2.00× | 1.11× | 1.20 | 8.5° / 8.25° | 18% |
| Hoshi RS9 | 3.40× | 2.15× | 1.09× | 1.25 | 9° / 7.75° | 12% |

All three use the previous high-speed steering multiplier of 0.68 at full input from 90 km/h upward. The front and rear angles describe the tires individually. The slip shown on the dashboard is the angle of the whole vehicle.

The earlier [grip sweep](Measurements/grip.csv) contains 120 candidates per car plus references. The seven tests cover a turn and release, braking, two slaloms, a handbrake tap, a lane change and a powered turn. The [ranking script](rank_grip.py) favors roughly 40% less slip in ordinary hard turns, while requiring a faster recovery and a handbrake slide within 10% of the previous tune.

The [validation data](Measurements/validate.csv) contains 540 trials. Each of Stock, Browser, Previous and Tuned ran 42 tests per car in both directions combined. CenterOnly and MultipliersOnly each ran six additional tests per car. Recovery measures how long after release it takes for lean to stay below 0.25°, slip below 1° and yaw rate below 2°/s through the rest of the test. The lost field counts 20 ms steps when at least one wheel lacked contact.

### Reproduce the results

1. Open this Unity folder in **Unity 6000.7.1f1**. Open **Assets/Driving.unity** and press Play. The empty scene creates its car, track, cameras and instruments at runtime. Use **Dead Six → Build Windows Car Lab** for a fresh player.
2. To rerank the [archived grid](Measurements/grid.csv.gz), run `python select_setup.py` and `python rank_grip.py` from this folder. Python 3 needs no third-party packages. The archive includes the candidate runs and the Browser references.
3. To repeat the Unity tests, close this project in the editor. Run the commands below from this folder in PowerShell. Each run writes its named CSV under Measurements. The commands replace the CSVs for the runs you repeat. Keep a copy for comparison. The grid takes several minutes.

```powershell
$editor = 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe'
foreach ($mode in 'e30', 'turbo', 'turns', 'corners', 'validate', 'grip', 'grid') {
    $arguments = '-batchmode -nographics -projectPath "' + (Get-Location).Path + '" -executeMethod DeadSix.LabBench.Run -labMode ' + $mode + ' -logFile "Measurements/' + $mode + '.log"'
    $run = Start-Process -FilePath $editor -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if ($run.ExitCode -ne 0) { throw "Unity failed during $mode" }
}
python select_setup.py Measurements/grid.csv
python rank_grip.py Measurements/grip.csv
```

To repeat the Windows checks, launch the built player with the `-labVerify` option in a writable folder. [PlayerCheck.cs](Assets/Preview/PlayerCheck.cs) writes images to Checks beside the executable. Look for `PLAYER_CHECK PASS` in the Unity player log. The lab exits automatically when the checks finish.

## Module boundaries

- [HandlingSetup.cs](Assets/Handling/HandlingSetup.cs) contains Stock, Browser, Previous, Grip and Tuned. [CarDrive.cs](Assets/Handling/CarDrive.cs) implements the per-car effects. The driver defaults to Stock. The lab opts in with `drive.ApplySetup(HandlingSetup.Tuned(kind.id))` after `Build` and `Wake`. [CarKind.cs](Assets/Handling/CarKind.cs) retains the original vehicle definitions.
- [LabRig.cs](Assets/Preview/LabRig.cs) builds the chassis and wheel locations. [LabBench.cs](Assets/Preview/LabBench.cs) runs the Play Mode tests. The other Preview scripts, scene and resources belong to the standalone lab. The lab contains local substitutes for game types. Keep these outside the full game's Assets folder.
- The road is flat with constant grip. Cones, barriers and scenery are visual guides. The test excludes the full game's roads, impacts, traffic, damage, networking and audio. Before integrating, check the live center of mass and wheel positions on the actual prefabs, then test bumps, curbs, landings, collisions and remote players. Browser sliders do not modify this project.
