MANDELBROT FLYER - tech demo
============================

Fly a dragonfly through the Mandelbrot set as a landscape, and zoom in practically without end. All land is
computed while you fly.

START
  1. Extract the whole zip into a folder. The program does not run from inside the zip.
  2. Start "MandelbrotFlyer.exe". Nothing is installed.
  Windows may warn about an unknown publisher, as the program is not signed: "More info", then "Run anyway".

NEEDED
  Windows 11 (64 bit) and a graphics card for games with a current driver (Vulkan). It was made and tested on
  a GeForce RTX 4070 only. The program adapts the quality of the picture to the speed of your graphics card; give
  it some seconds after the start. To choose it yourself, press Tab and open "Quality". If even the lowest is
  slow, press Alt+Enter for a window and make that smaller.

CONTROLS - gamepad, or keyboard and mouse
  Gamepad      Keyboard
  Left stick   WASD      fly
  Right stick  arrows    look (or right mouse button)
  RB / LB      X / Z     zoom in / out
  RT / LT      E / Q     up / down; down at the ground lands
  L3           Shift     boost
  A            F         calm or sport handling
  B            C         view from behind or from the cockpit
  Y            V         small or large dragonfly
  D-pad up     N         map: off, small, large
  D-pad down   L         colours
  X            Tab       settings
  Start        H         show all controls
               T         hold: time of day flies
               F4        large dragonfly: move seat, view and instruments
               Alt+Enter full screen or window
               Esc       twice: quit

TRY THIS
  - Hold RB (X) at a coast and watch new bays and islands appear, again and again.
  - Choose a place with the D-pad left / right (, and .) and jump there with Back (Enter).
  - Change to the large dragonfly (Y / V), sit in its cockpit (B / C), and hold T until night.

FILES
  Pictures (F12, R3) and videos (F11, hold R3) go to your Pictures and Videos folders.
  Settings are in %APPDATA%\Godot\app_userdata\Mandelbrot Flyer. To remove the program, delete both folders.

Mandelbrot Flyer is free software under the MIT licence. Its text, and the licences of the software used, are in
the folder "licences".
