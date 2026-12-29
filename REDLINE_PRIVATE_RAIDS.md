# Private Extraction raids

## Start together

Both players need the same Windows build. Keep the whole **Windows** folder together and open **DeadSixRedline.exe**. Pick **Extraction**. In the hideout go to the exit door and press **E** to open **Go to the Trenches**.

1. The host chooses **Robber → Host Raid**. When the invite is ready, use **Copy Invite** and send it privately to your friend. The code contains the host's network address and a room key.
2. The guest chooses **Paste → Join** at the same door, then **Host's squad**. A robber squad has three places. Choose the same squad to share a ride.
3. For separate cars, each player chooses **Borrow E30**. For one car, only the driver needs to borrow. The second player can enter **On foot**. Loaners return after the raid and do not change garage ownership.
4. The guest clicks **Ready Up** and leaves the door screen open. The host clicks **Start Raid**. A guest can also ready up after the raid begins if space and time remain.
5. Stop the car, stay in the driver's seat and have your squadmate face the **right front door**. Press **E** to ride as passenger. Use **V** for cockpit and **C** for chase views. Stop again to get out with **E**. The driver retains steering, throttle and tuning control.

**B** switches the owner's borrowed Classic to Club. The turbo builds automatically. Hold **Shift + W** for nitrous under load. Friends can borrow a Classic, drive a shared Stage 2 spawned by the host with **F1**, or ride in the Club. Only the enrolled Windows user can drive the Club in a private raid, including when joining a friend's room. Hosting, changing a player name and copying the Windows folder confer no Club access. Solo modes retain their existing car controls.

## Connections and saves

Hosting uses the game's direct UDP connection on port 24567 and asks the router for a UPnP mapping. The lobby tells you when the invite is local network only. In that case play on the same network or have the other person try hosting. There is no relay. Treat the invite as private. Only play with trusted friends. The invitation controls admission, and ordinary game traffic uses the existing UDP transport. The host can copy the invite again from **Esc** during the raid. Stop hosting and create a new room to rotate the code.

**Leave Group** at the door disconnects you. When the host goes home, the current raid ends. Leaving the group as host closes the room. Ordinary Extraction loss and loot rules apply. Giving up in a live raid can forfeit gear. Older versions, regular PvP join codes and the standalone Alpine circuit cannot join these raids.

## Branch notes

- The private raid protocol uses a fresh invitation for each room. Regular PvP and Zombies use their original protocol. No change to the solo vehicle catalogue or persistent car inventory is required.
- ClubIdentity checks a Windows user signing key named DeadSix.Redline.Club.v1. The public key in the project verifies the room and player slot. A different Windows profile or a replacement PC needs owner enrollment and a matching public key in the build. This is a private playtest feature for friends. A modified game or server is outside its trust model.
- The Unity QA build includes a paired test in `Assets/StudioCheck.Raid.cs`. It binds only to IPv4 loopback, uses in-memory raid profiles, simulates a second player without access to the owner's signing key and checks joining, vehicle ownership, passenger seating, and disconnection. The test requires the enrolled profile to exercise the owner path. The release excludes all QA entry points.
- The driving comparison is in Free Roam under F1. Stage 2 uses the 2.5 L torque curve, shift point, rev limit and handbrake assistance from upstream change cfb64df with the Redline drivetrain. Select Falke E3 to compare the donor. The Classic and turbo Club remain separate.
