# The Memory Under Chlorine

A first-person VR narrative set in a shuttered aquatic center. You arrive for a maintenance shift, learn the job from a recruitment VHS, and clear three increasingly altered pool halls. A child's goggles reveal another version of the building: water vanishes, traces surface in the corridors, and a trail of memory tiles leads to a missing child's slippers.

## Quest playthrough

[Watch the 6-minute Quest capture](media/TMUC-Quest-Playthrough.mp4). The soundtrack was reconstructed from the game's audio assets and synchronized to the recorded footage.


## The experience

- **Clock in.** Watch the recruitment tape and practice movement and object interaction before entering the first pool.
- **Clear each pool.** Collect two kickboards, a swim ring, a ball, and a child's belongings. The three keepsakes are goggles, a swim pass, and slippers.
- **Look through the goggles.** Switch between the ordinary pool and its remembered state. In the third pool, activate the memory tiles to bring the slippers within reach.
- **Choose how to leave.** Walk out of the overgrown corridor with the goggles off for **Closed**, or on for **Bloom**.

## Open and run

1. Clone this repository and add the cloned folder to Unity Hub.
2. Open it with **Unity 6000.6.6f1**. Allow Unity to import the assets and restore the packages.
3. Open [Corridor_00_Intro.unity](Assets/TMUC/Scenes/Corridor_00_Intro.unity) to start from the title and introduction.
4. To run on a Quest headset, install Android Build Support with the SDK, NDK, and OpenJDK for this Unity version. Open **File → Build Profiles**, select **Android**, and use **Build and Run** with a connected Quest in developer mode.

The project uses **URP**, **Meta XR SDK**, and the **XR Interaction Toolkit**. It also includes a desktop preview for editor testing. With the goggles acquired, press **F** in desktop mode or a controller's primary face button in VR to switch views.

## Project files

| Location | Contents |
| --- | --- |
| [Assets/TMUC/Scenes](Assets/TMUC/Scenes) | Intro, pool halls, corridors, and both endings |
| [Assets/TMUC/Scripts](Assets/TMUC/Scripts) | Interaction, task progression, goggles, and scene logic |
| [Assets/TMUC/Resources/Music](Assets/TMUC/Resources/Music) | Layered score and the goggles audio layer |
| [Recruitment tape](Assets/TMUC/Resources/TMUC_RecruitmentTape.mp4) | In-game VHS shown in the introduction |
