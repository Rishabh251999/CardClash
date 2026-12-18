# CardClash

**Unity 6000.6.9f1 · Mirror Networking · Server-Authoritative Multiplayer**

## 1. Product Overview

CardClash is an UNO-style multiplayer card game built in Unity with
[Mirror Networking](https://mirror-networking.com/). Gameplay is
server-authoritative: the server owns the deck, turn order, and card
legality, while clients render only their own private hand and the
shared public game state.

Key features:

- Private rooms (create/join by code) and automated quick match
  (4-player grouping with a countdown).
- Configurable house rules: stacking draw cards, playing multiple cards
  of the same number, last-card call/penalty, and per-turn/per-game time
  limits.
- Session-based reconnection: a disconnected player can rejoin their
  room seat within a grace period.
- UNO-style scoring (number, action, and wild cards weighted
  differently) to determine the match winner.
- Presentation (card artwork, UI, sound, and music) driven by
  ScriptableObject configuration assets, so it can be reskinned without
  touching gameplay code.

For architecture and extension details, see the
[Developer Documentation](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CDeveloper_Documentation.md).
For networking/hosting configuration, see the
[Multiplayer Setup guide](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CMultiplayer_Setup.md).
For reskinning the game, see the
[Customization Guide](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CCustomization_Guide.md).
If something doesn't work as expected, check
[Troubleshooting](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CTroubleshooting.md).

## 2. Requirements

- **Unity Editor 6000.6.9f1** (install the exact version through Unity
  Hub; the project's `ProjectSettings/ProjectVersion.txt` pins this
  build). Using a different Unity 6000.x patch may work but is
  unverified.
- **Unity Hub**, to install/select the matching editor version.
- **Git**, to clone the repository.
- A code editor with Unity tooling — Visual Studio 2022/2026 with the
  Visual Studio Tools for Unity workload, or JetBrains Rider with the
  Unity plugin.
- Disk space for the Unity install, the cloned repository, and the
  Library/ folder Unity generates on first import (several GB).
- Optional, only if you intend to build/host a dedicated server: the
  Unity **Dedicated Server** platform support module and, for Linux
  server builds from Windows, the bundled Linux IL2CPP toolchain
  (`com.unity.toolchain.win-x86_64-linux` is already listed in
  `Packages/manifest.json`; install the matching Unity Hub module when
  prompted).

## 3. Installation

1.  Clone the repository:

	``` powershell
	git clone https://github.com/Rishabh251999/CardClash.git
	cd CardClash
	```

2.  Install **Unity 6000.6.9f1** via Unity Hub if you don't already
	have it.
3.  In Unity Hub, choose **Open** (or **Add project from disk**) and
	select the cloned `CardClash` folder.
4.  Let Unity import the project and resolve packages listed in
	`Packages/manifest.json`. First import can take several minutes
	while the Library/ cache is generated and Mirror's weaver
	processes assemblies.
5.  If prompted to import **TextMesh Pro Essential Resources**, accept
	the import — the project's UI depends on TMP.

## 4. First Launch

1.  In the Project window, open the primary scene:
	`Assets/Scenes/Game Scene.unity`. This single scene hosts the
	`CardNetworkManager` and every UI screen (login, instructions, main
	menu, lobby, and match) — screens are switched in-place by
	`UIManager`, not by loading separate Unity scenes.
2.  Press **Play** in the Editor. You'll be taken through a username
	entry screen, then the main menu where you can create a room, join
	a room by code, or use quick match.
3.  By default, the game runs with Mirror's **KCP transport** on UDP
	port `7777`, and the client's `networkAddress` is set to
	`localhost`. This means Play Mode in the Editor talks to a local
	host/server on the same machine out of the box — no extra setup is
	required for a first single-machine test.
4.  To test with more than one player, use Unity's multiplayer
	Play Mode tooling (`com.unity.multiplayer.playmode`) or run a
	standalone build alongside the Editor. See the
	[Multiplayer Setup guide](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CMultiplayer_Setup.md)
	for host/server configuration, transport options, and
	LAN/WAN/cloud connection details.

## 5. Documentation Map

| Document                                                                                                    | Covers                                                                              |
|---------------------------------------------------------------------------------------------------------------------------------------------------|--------------------------------------------------------------------------------------|
| [docs/Developer_Documentation.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CDeveloper_Documentation.md) | Architecture, code structure, gameplay systems, and extension points                |
| [docs/Multiplayer_Setup.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CMultiplayer_Setup.md)       | Mirror transport, host/server configuration, client connection                      |
| [docs/Customization_Guide.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CCustomization_Guide.md)   | Card artwork, UI, ScriptableObjects, sound, music                                   |
| [docs/Troubleshooting.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CTroubleshooting.md)           | Common import, setup, networking, and runtime issues                                |
| [Third-Party-Notices.txt](vscopilot://file?path=D:%5CUNO%5CCardClash%5CThird-Party-Notices.txt)             | Third-party assets, libraries, licenses, and attributions                           |
