# Living Sky

An animated Windows desktop background: a sleeping cat under a tiny universe that lives on its own.

![A cat looking up at a night sky with coloured gas, a black hole and a planetary nebula](preview.png)

*The black hole, pulsar, nebula and star pair were placed by hand for this picture. In the real sky they are rare.*

## Download

1. Get **LivingSky.zip** from the [latest release](../../releases/latest).
2. Extract the whole folder somewhere permanent, such as `Documents\LivingSky`.
3. Run `LivingSky.exe`.

Nothing to install. The app is not code-signed, so Windows may show a SmartScreen warning the first time. If you would rather not trust the download, build it yourself (see below).

A small star appears near the clock. Right-click it to pause, start with Windows, or exit. When you exit, your normal wallpaper is back: Living Sky never changes it.

## Hold the stars to speed up time

Near the bottom-right corner, just above the clock, there is a small loose cluster of stars. Move the mouse over it and it gathers into a ring. **Press and hold** it, and time runs up to 200 times faster: clouds swirl, stars are born and die. Let go and time returns to normal. The cat keeps its own pace.

A minute of holding is roughly three hours of sky. When a star explodes while you hold, time slows down for a few seconds so you can watch it.

## Nothing is scripted

There is no timer for explosions. Only the laws are set:

- **Gas** is pulled together by its own gravity, pushed around by currents, heats up (rose) when squeezed and cools down (teal). Hot gas slowly evaporates and gathers again elsewhere, so no cloud lasts forever.
- **Stars** are born where gas gets dense and cold. Their mass decides how long they live and how they die.
- **Light stars** fade into a planetary nebula. **Heavy stars** explode and give their gas back to the sky.
- **What is left** may be a pulsar, a pair of neutron stars that spiral into each other, or a black hole that bends the light behind it.
- **Background stars** follow Newtonian orbits, some of them in pairs.
- **Meteors and comets** are pure chance.

Your sky is saved every two minutes and resumes where it stopped. Delete `universe.bin` while the app is closed to start a new one.

Big events are rare on purpose: an explosion can take several hours of watching, or a minute or two of holding the stars.

## Is it heavy?

Measured on an 8-thread PC with a 1366×768 screen:

| | CPU |
|---|---|
| Watching the sky | about 2.5 % |
| Holding the stars | about 9 % |
| A maximised window covers it | 0 % |

It uses about 60 MB of RAM. It also pauses on battery and when the session is locked. Everything is drawn on the CPU, so larger screens cost more; 4K is noticeably heavier.

## Requirements

Windows 10 or 11, 64-bit. Tested on Windows 11 with one screen. On a multi-monitor setup, only the main screen is animated.

## Build

Run `build.cmd`. It uses the C# compiler that ships with Windows, so no SDK is needed. All the code is in `LivingSky.cs`.

## License

The code is under the [MIT License](LICENSE). The artwork (`cat.png`, `sky.png`, `preview.png`) is not covered by it.
