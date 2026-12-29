# Redline review for Dead Six

**Private playtest branch.** The [Extraction invite and passenger guide](REDLINE_PRIVATE_RAIDS.md) covers the additional multiplayer work on top of the original preview. Review private raids and the Falke Stage 2 comparison separately. The Club permission is specific to one playtester's Windows signing key. Decide on an account system before distributing it to a larger group.

This branch is a playable Unity preview. The owner can keep the current game, try individual changes or adopt the complete Redline car and graphics setup. Start with a separate demo. Keep the production branch and player profiles untouched during the review.

## First review for the owner and their AI

Compare the preview with the current target branch. Give the owner a short list of additions, behavior changes, conflicts and test results. Mark each item **take**, **demo first** or **skip** with a reason. Ask the owner to choose the scope before integrating anything. None of the choices below require accepting the rest of the branch history.

The last mainline snapshot integrated into this preview was `75476d5`. It already contained the Falke WheelCollider work. The preview also integrated poker changes from PR #160 and the debug-menu change from PR #161. Newer upstream changes are outside this reference point. With this branch checked out, the following read-only comparisons help distinguish the two sides. Check that the local remote-tracking ref represents the desired target.

```sh
git log --oneline --left-right --cherry-pick origin/main...HEAD
git diff --stat origin/main...HEAD -- unity
git diff --stat HEAD...origin/main -- unity
git diff 75476d5 HEAD -- unity/Assets/Scripts/Cars unity/Assets/Redline
git diff 75476d5 HEAD -- unity/Assets/DeadSixGraphics unity/Assets/Resources/City
```

## Choices

Paths below are relative to `unity/Assets`. Preserve Unity `.meta` files and resource paths. These areas share integration code. For a partial adoption, port the relevant changes onto the current target in a disposable integration branch and compile after each step.

| Choice | What the player gets | Code and dependencies to review |
|---|---|---|
| E30 only | White-wheel Classic and turbo Club, bodywork, cockpit, cameras, engine sound, wheel physics, tuning and telemetry | `Redline/Drive`, `Redline/Coachwork`, `Redline/CarDrive.Redline.cs` and the changes in `Scripts/Cars`. Check the editor tuning files and resources too. Without the graphics package omit the `WorldLook.FinishCar` call in `Car.Make`. Choose an entry point below. |
| Graphics only | Original, Enhanced and Wet presets, surface detail, lighting, reflections, filtered road and building detail | Review `DeadSixGraphics`, `Resources/City/City.shader`, `CityLook.hlsl`, `Scripts/City/CityMap.cs`, and the graphics hooks in `GameBase`, `MenuScreen`, `PauseMenu` and `Car.Make`. If the E30 descriptor is absent, adapt the two `CarKind.Redline` exclusions in `WorldLook.cs`. Keep the target's other menu actions. |
| Free Roam and weather | Driving sandbox, map travel, ramps, car swap, day and night, dry, wet, rain and snow | Uses both groups above. Review `Scripts/Game/FreeRoamGame.cs`, `Redline/Weather`, `Hud`, `MenuScreen`, `RaidGame.waysIn` and `RaidGame.Fits`. F5 changes the E30 grip and selects a graphics preset. F6–F8 change rendering. |
| Garage and solo Extraction | Test the E30 in the garage or spawn it in The Trenches | Review `Scripts/Home/{Garage,HomeGame}.cs` and `Scripts/Raid/{RaidGame,RaidGame.Spawn}.cs`. Choose whether to keep the preview's offline substitution for an owned Falke. Preserve multiplayer restrictions, save IDs and the target's surrender controls outside the E30. |
| Complete Redline | All four groups together, with both car variants and all graphics options | Test this branch as a demo, then carry the four groups and their shared hooks onto the latest target. Preserve newer game features. Resolve overlapping menu, vehicle and raid changes individually. The shipped Windows player and standalone Alpine Circuit are outside this source change. |

## Specific changes to consider

- `cc332ee` connects both E30 packages to the Falke WheelColliders while retaining separate engine, differential, suspension and tire settings. Classic targets 200 PS. Club targets 320 PS before the separate nitrous system. These are simulation targets.
- `10cb20e` reduces high-speed lateral roll, fixes competing ambient-light updates and filters city rendering. Its physics and graphics changes share a commit. Review by file if adopting only one.
- `c9c67d5` shuts off engine torque, exterior lamps and wipers when the driver leaves, including from reverse. Re-entry restores the selected package and remaining nitrous.
- `93ae445` adds the twin exhaust animation and local light. It uses the ignition state above, the existing E30 body, the Club injection value, `DeadSix.Shapes.Box` and the URP shader in `Redline/Coachwork/Resources/E30`.
- `2fa8995` contains offline regression tests for the above. Earlier commits combine several features, so these individual commits assume the earlier Redline code is present.

## Choices to keep separate

The preview defaults to Enhanced, enables F1 with a saved toggle, includes a fullscreen migration for an older preview and uses a separate product identity. Decide on those defaults independently. To make effects opt-in, keep Original as the target default and review the preset change in `RoamWeather.SetCondition`. Keep the target's player settings and existing saves. Leave the preview-specific build tools, Alpine launcher, casino edits and debug access policy out of a car or graphics port unless independently selected.

The private raid build gives each E30 its own visual state. Awake E30s share a 100 Hz physics clock. Check that the previous timestep returns when the last one parks. Paired tests on one PC cover both driving roles. Assess latency across different networks, physical wheel hardware and performance on other GPUs separately.

## Demo checklist

1. Open the `unity` project with the version in `ProjectSettings/ProjectVersion.txt` (tested with 6000.7.1f1). Use an isolated profile. Verify the menu, hideout, motel, city, range and Downtown.
2. In solo Extraction, use **F1 → Spawn in front of you → Redline E30**, close F1, enter and press **B**. Confirm Classic and Club change wheels, engine sound, mass and output together. **W** builds turbo boost in Club. Hold **Shift + W** under load for nitrous. The exhaust glow should follow injection and disappear on lift.
3. Stop in reverse, exit with **E** and check that no engine or lamps remain on. Re-enter and confirm the bottle did not refill. Compare four-wheel contact in a fast slalom and steering response with the Falke.
4. Compare **F6 / F7 / F8** and **F5** in Free Roam. Check stationary and moving views in daylight and at night. Inspect rain, reflections, window edges, shadows, camera changes and return to the main menu.
5. On this preview, `Scripts/Editor/StudioBuild.cs` builds a separate test player with `-studioCheck`. Its offline harness is `StudioCheck.cs`. Use `-batchmode -studioTest` for the full checks, `-batchmode -studioTest -skipRoam -one raid` for Extraction or `-batchmode -studioTest -roamOnly -plume` for the street animation captures. Check the log for `DSTEST PASS`. Keep the test define out of release builds.
