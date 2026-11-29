# 🥖 Teto Pet

**An AR virtual pet for Android:** a Kasane Teto plush lives on a straw rug placed on your real table or floor.

![Unity](https://img.shields.io/badge/Unity-6000.6.7f1-black?logo=unity)
![Platform](https://img.shields.io/badge/Android-14%2B-3DDC84?logo=android&logoColor=white)
![AR](https://img.shields.io/badge/AR%20Foundation-ARCore-4285F4?logo=google&logoColor=white)

> [!NOTE]
> Built on Unity's **AR Mobile template** (AR Foundation with ARCore).
> The Vuforia AR library was not used because it does not support Linux, which this project was developed on.

## 🎮 How to play

Place the rug, tap the delivery box, name her, then keep her fed, rested, entertained and clean.
Neglect makes her sick, then she dies for good. Time keeps passing while the app is closed.

| Tool         | Gesture                | Need                 |
| ------------ | ---------------------- | -------------------- |
| ✋ Hand      | Tap Teto               | Fun (petting)        |
| 🥖 Baguette  | Bring it to her mouth  | Hunger               |
| 🧽 Sponge    | Rub Teto or the crumbs | Cleanliness          |
| 🍐 Teto pear | Swipe to throw         | Fun (she fetches it) |
| 💡 Lamp      | Tap the button         | Energy (sleep)       |

Each need has its own rules: Energy only recovers asleep, Fun drains faster the longer she is ignored, and Cleanliness never drains on its own but suffers from the crumbs she drops while eating.

## 🛠️ Build

Open the project in **Unity 6000.6.7f1**, open `Assets/Scenes/Teto.unity`, build for Android, then `adb install -r Builds/TetoPet.apk` on an ARCore-supported phone.

The simulation (`Assets/Scripts/Simulation`) is plain C#, covered by EditMode tests; the scene's components only read its state and listen to its events.
## 📜 Credits

Models from Sketchfab (CC BY 4.0, CC0) and the M PLUS Rounded 1c font (OFL 1.1): see [`Assets/UI/Credits.txt`](Assets/UI/Credits.txt).  
Kasane Teto is a character by TWINDRILL.  
This is a non-commercial project for the Augmented Reality Engineering course at VDU.
