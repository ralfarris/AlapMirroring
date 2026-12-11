# AlapMirroring

Aplikasi desktop Windows native super ringan (`~95 KB`, tanpa Electron, tanpa runtime tambahan) untuk mirroring layar & kamera HP Android ke **Streamlabs / OBS Studio** — dioptimalkan agar **koneksi tanpa kabel terasa setara kabel USB**.

![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-121417?style=flat-square&logo=windows&logoColor=10B981)
![Binary](https://img.shields.io/badge/Native%20EXE-~95%20KB%20%28.NET%204.8%29-1A1D24?style=flat-square&logoColor=10B981)
![Engine](https://img.shields.io/badge/Core-scrcpy%20v2.4%20%2B%20Direct3D-10B981?style=flat-square&labelColor=1A1D24)

---

## Kenapa Dibuat?

Mirroring lewat Wi-Fi biasa sering putus saat kembali ke Beranda (khususnya HyperOS / MIUI) atau mendadak patah-patah setelah 1–2 menit akibat *roaming scan* kartu Wi-Fi dan antrean paket di router. **AlapMirroring** memotong hambatan tersebut langsung dari level sistem:

| Masalah Umum Wireless Mirroring | Solusi di AlapMirroring |
| :--- | :--- |
| Lewat router rumah/kost yang padat & ping naik-turun | **1-Klik Hotspot Langsung PC 5 GHz** — jalur privat `PC <-> HP` jarak 30 cm (`< 2 ms` ping, Wi-Fi 6) |
| Audio & layar patah-patah tiap 60–120 detik | **Kunci Driver Wi-Fi Windows (`wlanapi.dll`)** (`MediaStreamingMode=ON`, `BgScan=OFF`, `Timer=1ms`) + matikan sementara *background Wi-Fi/BLE scan* di HP |
| Koneksi putus (`kode 2`) saat keluar dari menu Pengaturan HP | **Auto-Lock Port `5555`** begitu tersambung sehingga daemon ADB tetap hidup meski menu *Proses Debug Nirkabel* tertutup |
| HP cas via kabel USB menimpa koneksi Wi-Fi | **Pemisah Tab `Tanpa Kabel (Wi-Fi)` vs `Kabel USB`** — jalur tidak pernah saling menimpa |
| Bentrok versi `adb.exe` / bocor ke `guiscrcpy` | **Daemon Terisolasi (`ANDROID_ADB_SERVER_PORT=5047`)** + `ADB=bin\adb.exe` — 100% terpisah dari port `5037` milik aplikasi lain |

---

## Cara Pakai Cepat

### A. Tanpa Kabel — Mode Setara Kabel (Hotspot PC 5 GHz)
1. Jalankan **`AlapMirroring.exe`** (atau build dulu lewat `build.bat`).
2. Di tab **Tanpa Kabel (Wi-Fi)**, klik **Aktifkan** pada kotak **Hotspot Langsung PC 5 GHz**, lalu sambungkan Wi-Fi HP ke nama hotspot & sandi yang tampil.
3. Untuk HP baru (cukup sekali): buka **Opsi Pengembang > Proses debug nirkabel > Sandingkan perangkat dengan kode**, klik **HP baru? Sandingkan kode 6 angka** di aplikasi, masukkan `IP:Port Sanding` + `6 angka`, lalu klik **Sandingkan**.
4. Masukkan `IP:Port` utama dari halaman *Proses Debug Nirkabel* ke kotak atas -> klik **Sambungkan** *(otomatis dikunci ke `:5555`)* -> klik **Mulai Mirroring**.

### B. Lewat Kabel USB
1. Pilih tab **Kabel USB**.
2. Aktifkan **Debugging USB** di HP, colok kabel data, ketuk **Izinkan**, lalu klik **Muat Ulang** -> **Mulai Mirroring**.
3. Tersedia tombol **Pindah ke Tanpa Kabel (Port 5555)** jika ingin melepas kabel setelah terhubung.

### C. Masuk ke Streamlabs / OBS Studio
1. Pilih mode **Layar HP** (siaran gim + audio) atau **Kamera HP** (`--video-source=camera`, Android 12+, jernih tanpa garis UI kamera).
2. Di Streamlabs / OBS: **Add Source > Window Capture** -> pilih **`[scrcpy.exe]: AlapMirroring`**.
3. Jika layar tampak hitam, ubah *Capture Method* ke **Windows 10 (1903 and up)** dan jangan *minimize* jendela video ke taskbar saat siaran.

---

## Kompilasi Ulang dari Source Code

Tidak perlu install Visual Studio atau `.NET SDK` — cukup jalankan memakai compiler C# bawaan Windows (`csc.exe`):

```bat
build.bat
```

Menghasilkan `AlapMirroring.exe` di root folder. Untuk menjalankan pengujian unit parser & builder argumen:

```powershell
powershell -ExecutionPolicy Bypass -File tests\parsers.ps1
```

## Struktur Proyek

```text
AlapMirroring/
├── bin/                 # Bundel mandiri scrcpy v2.4 + adb.exe + SDL2/FFmpeg DLL
├── src/
│   ├── Program.cs       # Entry point DPI-aware
│   ├── MainForm.cs      # Alur UI utama, pemisah Wi-Fi/USB, & siklus hidup scrcpy
│   ├── WifiOptimizer.cs # WinRT 5GHz Hotspot, Win32 wlanapi MediaStreaming, & radio HP
│   ├── Adb.cs           # Eksekutor & parser output ADB / pita Wi-Fi 2.4G & 5G
│   ├── AppConfig.cs     # Penyimpanan config.json & profil buffer adaptif
│   ├── UiControls.cs    # Komponen custom dark UI & slim pill scrollbar
│   └── GuideForm.cs     # Jendela panduan pemula di dalam aplikasi
├── tests/parsers.ps1    # Pengujian otomatis parser & flag scrcpy
└── build.bat            # Skrip build satu klik via csc.exe
```
