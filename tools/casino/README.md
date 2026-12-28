# What the casino is made of

Everything in `unity/Assets/Resources/Hub`, and the casino's sounds. Sizes are those of real tables, cards (63.5 x 88.9 mm), chips (39 mm) and wheels.

```
node tools/casino/prints.js CARDS PRINTS            the cloths, cards, chips, posters and screens. Needs Playwright
python3 tools/casino/build.py SCANS PRINTS          the models. Needs numpy, pillow, shapely and Hershey-Fonts
python3 tools/unity/flicker.py --fix unity/Assets/Resources/Hub/*.gltf
python3 tools/casino/make_sounds.py unity/Assets/Resources/Sounds
```

The cloths' measures are also in `Scripts/Casino/Roulette.cs`, `BlackjackTable.cs` and `PokerTable.cs`: change them together.

## Where it's from

| What | Source | License |
|---|---|---|
| CARDS: the fronts of the playing cards | Byron Knoll's vector cards, `svg-cards` of github.com/hayeah/playing-cards-assets | public domain |
| SCANS: planks, wood and sandstone (Poly Haven, ambientCG) | npm package aframe-enviropacks, folder `asset` | CC0 |
| SCANS/fitout: leather, velvet, plaster | npm package fitout-assets 1.2.0 | CC0 |
| The neon letters | Hershey fonts | free to use |
| Shapes, prints and sounds | made here, by these scripts | |

The idea of the place comes from Lenny's Motel in ROB RUN; nothing is copied from it.

## Checks

`python3 tools/unity/check.py --play` plays all of it: `casino-rules` (known hands, and millions of random ones), and `hub blackjack`, `hub poker` and `hub roulette`, which walk in and play with the buttons. `mini.dll hub-picture FOLDER` is for pictures.
