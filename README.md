# FFX-2: Turn Based
A [Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit) based mod for FFX-2 that changes it's battle system from ATB to an FFX style turn-based system.

*More details about what this mod changes and how it works are documented in this repo's [wiki](https://github.com/jmcx532/FFX-2-TurnBased/wiki).*

### Showcase Video - vs Chac

https://www.youtube.com/watch?v=j4Zda7A3lCo

# Prerequisites

Download and install [Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit).

Download the [VBF Browser](https://www.nexusmods.com/finalfantasy12/mods/3) as you will need to extract your own game files for patching.

# Installing from a release

1. Download a release zip from the 'Releases' page. In Fahrenheit's mod manager, under 'Mods', select 'Install Mod' and select the mod .zip you just downloaded.
2. Navigate to `YOUR_STEAM_LIBRARY\FINAL FANTASY FFX&FFX-2 HD Remaster\fahrenheit\mods\FFX2TurnBased\Required File Patches\`.
3. Using the [VBF Browser](https://www.nexusmods.com/finalfantasy12/mods/3),  extract the `ffx_ps2` folder from `YOUR_STEAM_LIBRARY\FINAL FANTASY FFX&FFX-2 HD Remaster\data\FFX2_Data.vbf`, and place it into `PlaceYourFilesHere`.
4. Run `PatchFiles.bat` which will patch your files and will create the required `efl` folder inside the mod's main `FFX2TurnBased` folder alongside the mod's DLL, manifest etc.
5. You should now be able to launch the game and play! If you have confirmed the mod is working, it is recommended to delete the `Required File Patches` folder to free up disk space.

# Installation when building from source

This mod requires some data files to be patched to function correctly.

1. Clone this repository.
2. Download the [VBF Browser](https://www.nexusmods.com/finalfantasy12/mods/3) and extract the `ffx_ps2` folder from `YOUR_STEAM_LIBRARY\FINAL FANTASY FFX&FFX-2 HD Remaster\data\FFX2_Data.vbf` to a location of your choosing. 
3. Copy the extracted `ffx_ps2` folder into `Required File Patches\PlaceYourFilesHere`
4. Now run `PatchFiles.bat` which will apply the patches to your files. This should have created an `efl` folder containing the patched game files inside the `FFX-2-TurnBased` folder, alongside the project and solution files.
6. You can now open the solution and build it. You can copy the build result to `YOUR_STEAM_LIBRARY\FINAL FANTASY FFX&FFX-2 HD Remaster\fahrenheit\mods\FFX2TurnBased` 

<img width="794" height="313" alt="image" src="https://github.com/user-attachments/assets/79c32087-6be6-4335-a533-3c09070bb472" />

# Credits
[Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit) - The Fahrenheit crew

[VBF Browser](https://www.nexusmods.com/finalfantasy12/mods/3) - Vaan, Topher and FFGriever

[xDelta3](https://github.com/jmacd/xdelta-gpl) - Joshua MacDonald

