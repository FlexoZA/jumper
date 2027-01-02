# Pyro

A lean predator: deep crouch, long arms, claws, clawed feet, bone face plate and elbow blades.
Christiaan liked this design on 2026-12-29. Since 2027-01-01 he is a working enemy, on both maps.
Every round ends with one of him: he comes in alone once the other enemies are down, and the next round starts after
three knockouts (`Rounds.cs`, Christiaan's idea of 2027-01-02). To try him at any time, press P, and P again to send him away.
That one does not count for the rounds.

## What he does

- He hunts and wall runs like the brawler, and swipes with his claws.
- Two hits in a row of the same ability from the same shooter, and he casts it back at whoever shot it (Christiaan's idea).
  It works for the normal shot, charged shot, barrage and ground pound, with fire and with lightning, and for the rival's attacks.
- After the first hit his claws glow in the colour of that ability. A different ability starts the count again.
- The hits still hurt him. What he casts back does 75% of the damage. A barrage that stays on him counts as a second hit after 0.8 s.

## Files

- `make_pyro.py` sculpts him, `BuildPyro.cs.txt` makes the mesh (29,000 triangles), bones and materials in Unity.
- `BuildPyroGame.cs.txt` makes his animations, controller, effects and prefab, and puts the P key on the player.
- `PyroTests.cs.txt` plays against him on both maps.
- In the game: `PyroCastBack.cs`, `PyroTrial.cs` and `Ability.cs`.
