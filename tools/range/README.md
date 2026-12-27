# The shooting range

Everything the Unity version's shooting range is made of. `RangeBuilder.cs` puts it together, `WoodTarget.cs` makes the targets fall.

- `mountains.py` draws the mountains you can't reach: the real view from the hill Kala Patthar, with Mount Everest straight ahead. The
  shape comes from the Copernicus height map, snow and rock from Sentinel-2 satellite pictures; cracks, ledges and grooves smaller than
  those can show are made up. Checked against the photos of Everest on Wikipedia. Output: `unity/Assets/Range/Everest`, drawn by
  `Mountains.shader`. The sunlight is painted in: change `SUN` there and in `RangeBuilder.cs` together.
- `things.py` models the targets, shelter, benches, walls, signs, flag, rocks and sandbags in Blender; `paint.py` paints the red markings.
- `../make_range_sounds.py` makes the sounds of the wood.

```
pip install bpy rasterio numpy scipy numba pillow
python3 tools/range/mountains.py fetch /tmp/geo
python3 tools/range/mountains.py draw /tmp/geo unity/Assets/Range/Everest       # half a minute; needs 8 GB of memory
python3 tools/range/things.py target_1                                          # and so on, a few minutes each; the shelter 15
python3 tools/unity/pack.py --gltfpack FOLDER range                             # the lighter copies for Unity
```

See it without Unity: `mini.dll range-picture /tmp/pics`, then `picture.mjs` (`tools/unity/README.md`).
