# Integrated Works

A mod for Captain of Industry. It adds two very large buildings, a steel mill and a copper mill. Each one holds eight complete production lines, the storage for them and a train station under its roof.

**It is made for large islands and for the late game.** By then steel and copper take hundreds of machines, conveyors, pipes and trucks, and the game slows down because it has to simulate every one of them. A mill does the same work as a single building.

![Steel mill with a train under its roof](docs/steel.jpg)

![Copper mill with all additional systems](docs/copper.jpg)

![The station under the roof](docs/station.jpg)

The pictures are renders of the models.

## Why one building

The mill of eight steel lines takes the place of 36 vanilla buildings: furnaces, oxygen furnaces, casters, air separators, a smoke stack and storages. The conveyors, pipes and trucks between them are not needed at all.

- In a test without graphics the game needed four to seven times less time to simulate a mill than to simulate the machines and storages it replaces: 36 of them for a plain mill, 43 for one with most systems. The conveyors, pipes and trucks they would need are not counted.
- Drawing a mill is not cheaper. It costs about as much as drawing the machines it replaces, or somewhat more up close.

So the mills help where the simulation slows the game down, which is the usual case on a large, fully built island. On a small island you will hardly notice a difference.

## The mills

| In 60 s | Steel mill | Copper mill |
| --- | --- | --- |
| Takes | 384 crushed iron ore, limestone, coal, water | 384 crushed copper ore, sand, coal, acid |
| or | 384 iron scrap, coal, water | 384 copper scrap, coal, acid |
| Makes | 192 steel, slag | 384 copper, slag |

- Consumption, output, workers, maintenance and price are the sums of the vanilla machines.
- Copper can be refined with water instead of acid. This makes about a fifth less copper.
- Every product has its own store of 3000 in the building.
- A mill takes 116 x 52 tiles of flat ground.

## The station

One click in the window of the mill places the station with all 22 modules and rails under the roof, with products and directions already set. Lay rails to both ends of the hall and send trains. The station counts the stores of the mill as its own when it calls trains. Water comes by pipe at the back of the mill.

The station needs the research for train stations. It does not need the trains DLC.

## Research

"Integrated mills" comes right after "Advanced smelting" (blast furnace II) and costs the same. It unlocks both mills and ore crushing. Everything else comes with vanilla research:

| System | What it does | Research |
| --- | --- | --- |
| Ore crushing | Takes plain ore instead of crushed ore | Integrated mills |
| Exhaust cleaning | Leaves a fifth of the pollution and wins sulfur | Exhaust filtration |
| Electrode production | Turns the carbon dioxide into graphite, no pollution is left | CO2 recycling |
| Arc furnaces | Electricity and graphite instead of coal | Arc furnace II |
| Heat recovery | A boiler and a turbine cover a part of the electricity | Power generation IV |
| Cooling tower | Takes a quarter of the cooling water | Power generation IV |
| Acid from sulfur (copper only) | Makes the acid for the electrolysis | Mixer II |
| Extended storage | 6000 instead of 3000 for ore, slag and the product | Storage (Large) II |
| Automation | 120 workers fewer for 60 TFlops of computing | Data center |

Each system is a button in the window of the mill. It can be built or taken down at any time, and the mill keeps working while the materials are on their way.

## Compatibility

- Game version 0.8.8 or newer.
- Can be added to an existing save. It cannot be removed from a save again.
- Texts are in English and Russian.

## Build

```
powershell -NoProfile -ExecutionPolicy Bypass -File mod/build.ps1            # build into mod/dist/
powershell -NoProfile -ExecutionPolicy Bypass -File mod/build.ps1 -Install   # and copy into the game
```

Needs the game and Visual Studio Build Tools. Blender, Unity and Python are needed only to change the models or textures.

The repository contains no code and no original assets of the game. The mod uses [Harmony](https://github.com/pardeike/Harmony); its license is in [mod/Libs/0Harmony.LICENSE.txt](mod/Libs/0Harmony.LICENSE.txt).

## License

[MIT](LICENSE). It covers only the original work of the author, not Captain of Industry or other materials of MaFi Games.
