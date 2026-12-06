A VR mini-game set in a laboratory, built in Unity for Meta Quest. The player must collect 3 samples scattered around the lab before the 75-second timer runs out. Collect them all in time to win; run out of time and it is Game Over.
Final project for the Virtual Reality course (213043), Universidad Nacional Abierta y a Distancia (UNAD).

Features
•Laboratory environment with 3D assets, lighting, particles and audio.
•XR interactions with visual and sound feedback: grabbing samples, collecting them, and pointing at objects with the ray interactor.
•Game logic in C#: countdown timer, collected-samples counter (X/3), Game Over and You Win conditions.
•Four World Space canvases: HUD, Main Menu, Game Over and You Win (restart, quit and credits buttons).
•Baked lightmaps and optimized scripts for stable performance on Meta Quest.
•[Locomotion option you chose, e.g. teleportation or continuous movement with comfort vignette] to reduce motion sickness.

Technologies Used
Technology	Purpose
Unity 6.3 LTS	Game engine
XR Interaction Toolkit	Grab, select and ray interactions
OpenXR	Cross-platform XR runtime
Meta Quest SDK ([package name and version])	Meta Quest support and build
C# / Visual Studio Code	Scripting
Blender / GIMP ([only the ones you used])	Models, materials and textures
	
Requirements
•Unity 6.3 LTS with the Android Build Support module (Android SDK, NDK and OpenJDK).
•A Meta Quest headset ([model]) with Developer Mode enabled, or the XR Device Simulator for testing in the Editor.

How to Build and Install the APK
Build from source
1.Clone the repository and open the project folder with Unity 6.3 LTS.
2.Go to File → Build Profiles → Android and click Switch Platform.
3.In Player Settings, check: 
•Company Name and Product Name are set.
•Minimum API Level: 29 or higher.
•Target Architecture: ARM64.
•Scripting Backend: IL2CPP.
4.In XR Plug-in Management → Android, enable OpenXR and the Meta Quest feature group.
5.Click Build and choose an output folder. Unity generates the .apk file.

Install on Meta Quest
1.Enable Developer Mode on the headset (Meta Horizon app on your phone).
2.Connect the headset to the PC with a USB cable and accept the debugging prompt inside the headset.
3.Install the APK with either: 
•ADB: adb install -r YourGame.apk
•SideQuest or Meta Quest Developer Hub: drag and drop the APK.
4.In the headset, open Library → Unknown Sources and launch the app.

Controls
Action	Input
Point at objects / UI	Controller ray
Grab a sample	Grip button
Press a UI button	Trigger
	
Credits
Developed by Diego Meneses.
3D assets: Diego Meneses.
Audio: Pixabay.
Course: Virtual Reality (213043), UNAD.



