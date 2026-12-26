# Flopyard for Unity: foundation 0.2

Written for Unity 6, with fallbacks for 2022.3 LTS. It has NOT been opened in Unity or compiled yet.

This is a complete project for Unity 6.3 LTS (6000.3.30f1).

## Build an APK without a PC: Unity Build Automation
1. Put this folder's contents at the top of a GitHub repository.
2. In the Unity Dashboard (cloud.unity.com) create a project, open DevOps, Build Automation, and connect the repository.
3. Add a build configuration: platform Android, "Auto detect Unity version" on, credentials "Auto-generated debug keystore",
   bundle id com.flopyard.unity, Windows machine.
4. Pre-export method name: Flopyard.EditorTools.FlopyardBuild.CloudPrepare
5. Build, then download the .apk. The APK is for 64-bit ARM phones.

## On a PC
Unity Hub, Add project from disk, pick this folder, press Play. For an APK: menu Flopyard > Build Android APK.

## If something is wrong
Send the FIRST red line in the Console, with its file name and line number.

## Untuned numbers
- Standing and getting up: `Stiff`, `Damping`, `LiftGain`, `LiftMax` at the top of the Ragdoll class in `Ragdoll.cs`.
- Walking and fighting: `Fighter` in `Extras.cs`, and the `Walk` lines in `Ragdoll.cs`.
- Car: `Car` in `Extras.cs`. Water: `Heights` and the lift values in `Water`.
- Hit damage: `OnCollisionEnter2D` in `Ragdoll.cs` and `Thing.cs`, `Touch` in `Weapon.cs`.

## Files
- Data.cs: art atlas and exported numbers. Synth.cs: sounds. Fx.cs: blood, fire, smoke.
- Phys.cs, Thing.cs: objects, bombs, breakable blocks, the collapse rule.
- Ragdoll.cs: characters, wounds, lost limbs, standing. Weapon.cs: melee and guns.
- Extras.cs: fighters, car, water, Spirit Arts powers.
- Pointers.cs, Yard.cs, Ui.cs: touch, tools, camera, menus. Editor/FlopyardBuild.cs: APK menu.
- Resources/Flopyard: atlas and hall pictures (PNG data in .bytes files), data.json.
