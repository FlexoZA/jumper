# The destroyed city

The map is the scene `Assets/City/City.unity`. The arena (`Assets/ThirdPerson/ThirdPerson.unity`) is separate and unchanged.

## Adding things

Drag pieces from `Assets/City/Prefabs` into the Scene view: Buildings, Walls, Rubble, Highway, Vehicles, Street and Ground.
Everything collides already, and the rival and the brawler find their way around new things by themselves the next time you press Play.

What the player can do, for planning: a jump reaches 1.2 m and with the climb an edge at about 3 m. Walls for wall running
have to be upright, smooth and higher than 3 m. Edges can only be grabbed when there is at least 1 m of wall below them.

## How it was made

These files are not part of the game. They made the pieces, and can make them again:

- `make_city_textures.py` paints the textures.
- `MeshMaker.cs.txt` and `CityKit.cs.txt` make the models. `try.sh CityKit.Run` runs them and keeps the scene as it is.
- `CityMap.cs.txt` laid out the first version of the map. **Do not run it again after changing the map by hand: it starts over.**
  `CityPictures.MapAndAll` and `CityPictures.All` run it too. `CityPictures.Map` only takes pictures.
- `test.sh <folder>` plays the map in copies of the project, without sound (`CityTests.cs.txt`).
