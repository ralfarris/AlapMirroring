# AlapMirroring

Launcher `scrcpy v2.4` untuk Windows yang ringan dan dibuat untuk live streaming (Streamlabs OBS). Ditulis dalam C# WinForms (.NET Framework 4.8), dikompilasi langsung dengan `csc.exe` bawaan Windows. Satu file `AlapMirroring.exe`, tanpa dependensi tambahan.

## Build

```bat
build.bat
```

Hasilnya `AlapMirroring.exe` di root folder. Butuh `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (sudah ada di Windows 10/11).

Folder `bin\` berisi bundle lengkap `scrcpy-win64-v2.4` (`scrcpy.exe`, `scrcpy-server`, `adb.exe`, DLL). Aplikasi selalu memakai `bin\adb.exe` dan meng-set `ADB=<path>\bin\adb.exe` saat menjalankan `scrcpy.exe`, supaya tidak bentrok dengan adb lain (misal `C:\Program Files\platform-tools`) dan tidak muncul error `adb server version doesn't match this client`.

## Pairing wireless (Android 11+, tanpa kabel)

1. HP dan PC di Wi-Fi yang sama.
2. HP: **Opsi Developer > Wireless debugging** (aktifkan) **> Pair device with pairing code**.
3. Di aplikasi, bagian **Pair Baru**: isi `IP:Port` dan kode 6 digit yang tampil di HP, klik **Pair**.
4. Bagian **Connect Wireless**: isi `IP:Port` yang tampil di layar utama Wireless debugging (port-nya beda dengan port pairing), klik **Connect**. Alamat tersimpan di riwayat dropdown.

Pairing cukup sekali per PC. Port connect bisa berubah setiap Wireless debugging dinyalakan ulang.

### Alternatif: USB ke Wireless (TCP/IP 5555)

Colok HP via USB, klik Allow USB debugging, lalu klik **USB ke Wireless (TCP/IP 5555)**. Aplikasi membaca IP `wlan0`, menjalankan `adb tcpip 5555`, lalu `adb connect <ip>:5555`. Setelah status menulis "Kabel USB sudah AMAN dicabut", kabel boleh dicabut. Mode ini hilang setelah HP restart.

## Mode

- **Screen Mirror**: resolusi maks, FPS, audio HP atau mute, matikan layar fisik HP (`--turn-screen-off --stay-awake`).
- **Kamera HP** (Android 12+): kamera depan/belakang, resolusi, FPS, flip horizontal, mic HP default mute. Tombol **Cek Daftar Kamera & Resolusi** menjalankan `scrcpy --list-camera-sizes` dan mengisi dropdown resolusi.

Opsi umum: codec (`h264` paling rendah delay), bitrate, buffer (`--display-buffer` 0/30/50 ms), window title, always on top, fullscreen, prioritas CPU `AboveNormal`, dan tutup launcher otomatis setelah window scrcpy muncul.

Catatan versi: scrcpy 2.4 belum punya `--video-buffer` (baru ada di 3.x), jadi dipakai `--display-buffer`. Flip kamera memakai `--display-orientation=flip0` karena `--orientation=flip0` juga men-set orientasi rekaman yang tidak menerima nilai flip.

## Capture ke Streamlabs OBS

1. Klik **Mulai Mirroring**, tunggu window `AlapMirroring` muncul.
2. Streamlabs: **Add Source > Window Capture**.
3. Window: `[scrcpy.exe]: AlapMirroring`. Capture method: **Windows 10 (1903 and up)** jika hasilnya hitam dengan metode lain.
4. Judul window tetap (`--window-title`), jadi source langsung mengenali window di sesi berikutnya.

Opsi **Tutup launcher otomatis** membuat hanya `scrcpy.exe` yang tetap berjalan selama live.

## Troubleshooting

Log di bawah menampilkan output asli `adb`/`scrcpy`.

- `unauthorized`: buka HP, klik **Allow** di dialog debugging.
- `TIMEOUT 10 detik` / `failed to connect`: IP atau port salah, Wireless debugging mati, atau HP dan PC beda jaringan.
- Pair gagal: kode kedaluwarsa jika dialog pairing di HP sudah ditutup. Buka ulang dialognya.

## File

- `src\` kode sumber, `build.bat` skrip build.
- `config.json` dibuat otomatis (konfigurasi + riwayat IP), disimpan setiap Start dan setiap perubahan koneksi.
- `tests\parsers.ps1` uji parser output adb/scrcpy dan builder argumen (jalankan setelah build).
