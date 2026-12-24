# Checklist Modifikasi Tepi (Custom Build)

Panduan teknis dan daftar target modifikasi untuk repositori **Tepi** (`https://github.com/odlaver/tepi`).  
**Basis:** Native C# (.NET Framework 4.8) • **Build:** `build.cmd`

> **Pengingat Lisensi MIT:** Jangan menghapus, mengganti, atau memindahkan file `LICENSE`, nama pembuat asli (**R. Revaldo Vabiansyah / `@odlaver`**), dan tautan ke repositori resminya.

---

## Tahap 0: Persiapan & Uji Build Awal
Pastikan lingkungan lokal bisa mengompilasi `Tepi.exe` sebelum mengubah baris kode apa pun.

- [ ] *Fork* atau *clone* repositori: `git clone https://github.com/odlaver/tepi.git`
- [ ] Buat *branch* baru khusus modifikasi (contoh: `git checkout -b custom-mod`)
- [ ] Jalankan `build.cmd` lewat Command Prompt / PowerShell
- [ ] Pastikan file `Tepi.exe` baru berhasil terbuat dan bisa berjalan normal

---

## Tahap 1: Tampilan & UI Media Player (Rendah – Menengah)

### 1. Perapian UI & Padding Cover Album
*Target: Foto album di pemutar lagu lebih proporsional dan tidak mepet dengan tepi island.*

- [x] Cari file C# yang mengatur *layout* / fungsi `OnPaint` untuk kartu media di *island*
- [x] Perbesar ukuran *container* kartu media jika diperlukan
- [x] Tambahkan nilai `padding` dan `margin` antara gambar *cover* album dengan *border* luar *island*
- [ ] Uji tampilan dengan lagu yang memiliki *cover* terang dan gelap di atas efek *Liquid Glass*

### 2. Mode Diam Jadi Mini-Player (Ala Dynamic Island iPhone)
*Target: Saat lagu/YouTube diputar dan island tidak di-hover, tampilan mata otomatis berubah menjadi mini-player.*

- [x] Cari fungsi *rendering* untuk kondisi *idle / collapsed* (yang menggambar mata/jam)
- [x] Tambahkan kondisi `if (isMediaPlaying)`:
  - [x] Sembunyikan tampilan mata sementara
  - [x] Tampilkan *cover* album mini di sisi kiri pil *island*
  - [x] Tampilkan gelombang suara (*visualizer*) di sisi kanan pil *island*
- [x] Kembalikan tampilan ke mode mata/jam secara otomatis saat media di-*pause* atau berhenti
- [ ] (Opsional) Tambahkan sakelar opsi di `Pengaturan › Island › Saat diam` agar bisa dihidupkan/dimatikan

---

## Tahap 2: Sistem Notifikasi & Ikon (Menengah)

### 3. Pop-Up Notifikasi Otomatis
*Target: Setiap notifikasi masuk (seperti WhatsApp) otomatis membesarkan island sebagai banner pop-up lalu mengecil lagi.*

- [x] Cari modul *Notification Listener* dan *state* animasi *banner/toast* di kode sumber
- [x] Pastikan *event* saat notifikasi baru masuk memicu perubahan *state* island ke mode *pop-up banner*
- [x] Atur durasi tampil (misal 4–5 detik) sebelum animasi pegas mengecilkan *island* kembali
- [x] Pastikan tidak bentrok saat kursor sedang *hover* di atas *island*

### 4. Dukungan Notifikasi Browser (Zen Browser)
*Target: Notifikasi web dari Zen Browser ikut tertangkap dan tampil di island.*

- [x] Cek bagian filter / *whitelist* aplikasi pada *Windows Notification Listener*
- [x] Tambahkan *App ID* milik **Zen Browser** (atau tambahkan opsi "Tangkap Semua Notifikasi Windows" di Pengaturan)
- [ ] Uji dengan memicu notifikasi web dari Zen Browser (pastikan di *Settings Windows › Notifications › Zen Browser*, opsi *Show notifications in notification center* aktif)

### 5. Ikon Aplikasi Lengkap & Asli di Notifikasi
*Target: Mengganti ikon generik dengan logo asli aplikasi (WA, Zen Browser, Discord, dll.).*

- [x] Di modul penerima notifikasi, ambil aset *AppLogo* bawaan dari objek notifikasi Windows (jika tersedia)
- [x] Buat fungsi *fallback* untuk mengekstrak ikon langsung dari file `.exe` aplikasi pengirim
- [x] (Opsional) Sematkan ikon *vector/PNG* resolusi tinggi untuk aplikasi populer (WhatsApp, Telegram, Spotify, YouTube, Discord) sebagai aset internal agar tetap tajam di atas *Liquid Glass*

---

## Tahap 3: Manajemen Multi-Audio (Menengah – Tinggi)

### 6. Pemisah Kontrol Lagu & Voice Note (VN)
*Target: Saat lagu dan VN berputar bersamaan, ada pilihan untuk menjeda/memutar salah satunya tanpa saling menumpuk.*

- [x] Ubah pembacaan media Windows (SMTC) dari `GetCurrentSession()` menjadi `GetSessions()` untuk mendeteksi semua sesi audio aktif
- [x] Tampilkan daftar/pilihan cepat (*switcher*) di *island* saat terdeteksi lebih dari 1 sumber audio aktif
- [x] Integrasikan dengan **Windows Core Audio API (WASAPI)** (yang sudah dipakai fitur volume per aplikasi Tepi) untuk mendeteksi aplikasi yang tidak terdaftar di SMTC (seperti VN WhatsApp Desktop)
- [x] Tambahkan opsi:
  - [x] Tombol *Play/Pause* atau *Mute* terpisah untuk masing-masing sumber audio
  - [ ] (Opsional) Mode **Auto-Pause**: otomatis menjeda lagu saat VN berbunyi, lalu melanjutkan lagi setelah VN selesai

---

## Tahap 4: Arsitektur Multi-Monitor (Tinggi)

### 7. Aktif di Semua Monitor Sekaligus
*Target: Menambahkan pilihan "Semua Monitor" agar island bisa hidup di kedua layar secara bersamaan.*

- [x] Cari bagian pembacaan monitor (`Screen.AllScreens`) dan kunci pengaturan monitor di `settings.ini`
- [x] Tambahkan opsi **"Semua Monitor"** di halaman pengaturan layar
- [x] Pisahkan logika inti (**1 Controller Utama** untuk audio, notifikasi, *hotkey*, dan *timer*) dari tampilan jendela (**Multi-View**)
- [x] Lakukan *looping* pada `Screen.AllScreens` untuk membuat *instance* jendela *Island* (dan *Dock* jika diinginkan) di setiap monitor yang terdeteksi
- [x] Sinkronkan *state* (lagu aktif, pop-up notifikasi, animasi) dari Controller ke semua jendela *Island*
- [ ] Uji performa CPU/RAM dan pastikan tidak ada konflik *hotkey* atau notifikasi dobel

---

## Catatan Pengujian Akhir
- [x] Jalankan `build.cmd` untuk menghasilkan `Tepi.exe` final
- [ ] Cek penggunaan RAM & CPU di Task Manager saat mode multi-monitor dan mini-player aktif
- [ ] Commit semua perubahan dengan pesan yang rapi