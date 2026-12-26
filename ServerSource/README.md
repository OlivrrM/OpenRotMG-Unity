# OpenRotMG server for Windows singleplayer

The Windows downloads include a private 64-bit server. Open **Play → Singleplayer** to start it on your PC. Normal Play stays local. **Host or join a world** uses a separate Windows companion to share a session with invited friends on a trusted network. Returning to the title screen stops the server. Xbox 360 and Android run a smaller simulation in the Unity player.

### Building the Windows server

From the **repository root**, run `python Tools/BuildSolo.py` and `.\Tools\BuildManager.ps1`. The server build copies this source and its runtime data into `Logs/SoloServer`, adapts the copy for local connections and builds the server for both Windows packages. See the [player and build guide](../GUIDE.md) for prerequisites and save locations.

This directory contains the Rust source and runtime files used by the port. The upstream web launcher, reference material and sound library are distributed separately. The [game data notes](data/README.md) describe the upstream dataset and its provenance.

[OpenRotMG](https://openrotmg.org/) · [Upstream server](https://github.com/OpenRotMG/Open-RotMG-Server) · [Server license](LICENSE)
