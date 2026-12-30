# <img src="[https://cbladeofficial.github.io/spectrum/Assets/spectrum.ico](https://cbladeofficial.github.io/spectrum/Assets/spectrum.ico)" height="28" alt="Spectrum Logo" /> Spectrum

**[Documentation](https://cbladeofficial.github.io/spectrum/docs.html)**

## It's a Media Player!

It's, for now, only for desktop. It's based on LibVLC, and is programmed in C#. Coding this thing took almost EIGHT hours, and this is certainly not at all a professional piece of software, but I made it for fun, as a project I'm proud of and want to showcase!

By the way, you should check out the source code too and try this thing out for yourself! And let me know if you encounter any bugs or other issues you might encounter when using this app!

---

## Some screenshots...

[![screenshot 1](https://cbladeofficial.github.io/spectrum/website_imgs/ss1.webp)](https://cbladeofficial.github.io/spectrum/website_imgs/ss1.webp)
[![screenshot 2](https://cbladeofficial.github.io/spectrum/website_imgs/ss2.webp)](https://cbladeofficial.github.io/spectrum/website_imgs/ss2.webp)
[![screenshot 3](https://cbladeofficial.github.io/spectrum/website_imgs/ss3.webp)](https://cbladeofficial.github.io/spectrum/website_imgs/ss3.webp)
[![screenshot 4](https://cbladeofficial.github.io/spectrum/website_imgs/ss4.webp)](https://cbladeofficial.github.io/spectrum/website_imgs/ss4.webp)

---

## Installing and running it...

### Windows (x64)

**Installer**
- Download `Spectrum-win-x64-Setup.exe` from the [GitHub Releases](https://github.com/cbladeOfficial/spectrum/releases/tag/v1.0) page.
- Run the setup executable and follow the wizard.
- Launch Spectrum from the Start Menu or desktop shortcut!

**Portable**
- Download `Spectrum-win-x64.zip` from the [GitHub Releases](https://github.com/cbladeOfficial/spectrum/releases/tag/v1.0) page.
- Extract the archive anywhere you like.
- Run `Spectrum.exe` from the extracted folder.

### Linux (x64)

Prerequisites: `libvlc` library installed, so for that we need to have VLC installed.

- First install VLC if not already done so:
  ```bash
  sudo apt install vlc
  sudo dnf install vlc
  sudo pacman -S vlc
  ```
- Download `Spectrum-linux-x64.tar.gz`, extract it, and run Spectrum:
  ```bash
  tar -xzf Spectrum-linux-x64.tar.gz
  cd Spectrum-linux-x64
  chmod +x Spectrum
  ./Spectrum
  ```

### macOS

You need to install VLC here too for the same reason as above in case not installed already.
From [GitHub Releases](https://github.com/cbladeOfficial/spectrum/releases/tag/v1.0), pick `Spectrum-osx-arm64.tar.gz` for Apple Silicon (M1–M4) or `Spectrum-osx-x64.tar.gz` for Intel Macs.

- Install VLC into `/Applications/VLC.app` for the libVLC library.
- Extract the archive and run Spectrum from Terminal:
  ```bash
  tar -xzf Spectrum-osx-arm64.tar.gz
  cd Spectrum-osx-arm64
  chmod +x Spectrum
  xattr -cr .
  ./Spectrum
  ```

Now to run the app and getting help with the features, you should check out the [documentation](https://cbladeofficial.github.io/spectrum/docs.html).

---

## Was AI used in making this project?

Yes, AI was used in the project. AI helped me to decide what would be a responsive media playback library for this application and helping me clean up the code to make it more presentable.
