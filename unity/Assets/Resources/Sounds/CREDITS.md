# Where the gun sounds come from

Every sound in this folder was cut from **The Free Firearm Sound Library**: recordings of real guns by
Ben Jaszczak, Brian Nelson, Kevin Heras and Matthew Nanney (Still North Media).

- License: **CC0 1.0** (public domain). Free to use in anything, including public or paid games. Credit is not required.
  <https://creativecommons.org/publicdomain/zero/1.0/>
- Library: <https://opengameart.org/content/the-free-firearm-sound-library>
- Files taken from this copy: <https://github.com/buddingmonkey/FreeFirearmsSFXLibrary> (`Master Tracks`)
- Cut and mixed by `tools/make_gun_sounds.py`

The library doesn't have all 13 guns. Where a gun is missing, the closest real one stands in for it.

| Gun in the game | Gun you hear firing | Recordings used |
|---|---|---|
| jericho | M1911 (.45) | A_4, A_5, A_17, A_19, A_33, A_34, A_35, A_36, A_41, A_42 |
| glock | Walther PPQ (9mm) | X_4, X_5, X_17, X_18, X_31, X_33, X_38, X_39, X_40, X_41 |
| mp5 | Carl Gustav M45 (9mm) | D_16, G_8, G_9, G_10, G_14, G_20, G_25, G_26, G_31, G_32 |
| uzi | PPSh-41 (7.62x25) | P_1, P_6, P_7, P_8, P_13, P_24, P_25, P_30, P_31 |
| m4 | AR-15 / M4 (5.56) | D_4, D_5, D_13, D_16, D_23, D_24, D_27, D_29, D_31, D_32 |
| ak47 | AK-47 (7.62x39) | C_7, C_10, C_11, C_14, C_25, C_28, C_31, C_39, C_42 |
| scar | Tikka T3 (.30-06) | D_14, W_4, W_5, W_13, W_22, W_24, W_26, W_27, W_28, W_29 |
| rpk | SKS (7.62x39) | C_2, C_10, C_11, U_6, U_12, U_13, U_14, U_15, U_16, U_18 |
| m870 | Winchester Model 12 (12 gauge) | K_2, K_3, K_7, K_15, K_17, K_19, K_20, K_21, K_22 |
| saiga | Charles Daly 12 gauge | C_2, H_14, H_16, H_18, H_19, H_20, H_21, N_10, N_11, N_18 |
| aa12 | Benelli Nova (12 gauge) | G_2, G_3, N_2, N_3, O_14, O_16, O_18, O_19, O_20, O_21 |
| svd | Mosin Nagant (7.62x54R) | M_10, M_19, M_20, M_21, M_22, M_24, M_26, U_5, W_2, W_3 |
| barrett | Springfield 1917 (.30-06) | B_9, B_15, B_16, B_17, B_18, B_23, B_24, C_2, W_4, W_5 |

Recording letters: A = M1911 (.45), B = Springfield 1917 (.30-06), C = AK-47 (7.62x39), D = AR-15 / M4 (5.56), G = Carl Gustav M45 (9mm), H = Charles Daly 12 gauge, K = Winchester Model 12 (12 gauge), M = Mosin Nagant (7.62x54R), N = Mossberg 190 (12 gauge), O = Benelli Nova (12 gauge), P = PPSh-41 (7.62x25), U = SKS (7.62x39), W = Tikka T3 (.30-06), X = Walther PPQ (9mm).

The casino's sounds (`card1` to `card3`, `card_flip`, `card_shuffle`, `chip1` to `chip3`, `chips_push`, `ball_roll`, `ball_hit1`, `ball_hit2`, `ball_rest`) are made by computer, with `tools/casino/make_sounds.py`.

`car_door_open` and `car_door_shut` are made by computer, with `tools/make_car_sounds.py`.
`garage_door` and `cone_hit` are made by computer, with `tools/raid/make_sounds.py`.

`heli_near` and `heli_far` come from two recordings in the public domain on archive.org: SoundOfAnArmyHelicopterFlyingBy (2010) and HelicopterTakeoff
(Indianapolis Downtown Heliport, 2019). `rope_drop`, `rope_grab`, `rope_winch`, `gun_sling` and `heli_door` are made by computer. All with `tools/raid/make_helicopter_sounds.py`.

`glass_crack1` to `glass_crack3` and `glass_break1` to `glass_break3` are real glass, cut from a recording in the public domain on archive.org:
"Nantes, Pays de la Loire, France - Broken bottles and jars" by Toto Godefroy (aporee_73035_85263, Public Domain Mark 1.0). With `tools/raid/make_glass_sounds.py`.
