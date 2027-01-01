# Tepok Bulu (Unity)

Game badminton 3D tunggal putra dan putri: smes, lob, drop, servis, stamina, tayangan ulang, tanding cepat, dan turnamen tiga babak.

## Membuka proyek

1. Di Unity Hub, pasang **Unity 6.3 LTS** (6000.3.x). Centang **Android Build Support** kalau mau mencoba di HP.
2. Pilih **Add project from disk**, lalu pilih folder ini. Kalau Hub menawarkan versi 6000.3 lain, setujui saja.
3. Saat pertama dibuka, proyek menyiapkan dirinya sendiri: impor model, material, pencahayaan, dan scene. Tunggu sampai Console menulis "Tepok Bulu siap".
4. Atur tampilan Game ke 16:9 lanskap, lalu tekan **Play**.

Kalau penyiapan tidak jalan sendiri, pilih menu **Tepok Bulu > Siapkan ulang proyek**. Menu itu menimpa material, data atlet, dan scene buatan otomatis, jadi salin dulu kalau sudah kamu ubah.

Untuk HP Android: sambungkan atau salin hasil dari menu **Tepok Bulu > Buat APK untuk dicoba**.

## Kontrol

| Aksi | HP | Keyboard |
|---|---|---|
| Lari dan arahkan pukulan | Stik kiri | WASD atau panah |
| Smes (servis pendek) | Tombol merah | J |
| Lob (servis panjang) | Lob | K |
| Drop | Drop | L |
| Jeda | Kanan atas | Esc |

## Mengganti art

- **Atlet**: buka `Assets/TepokBulu/Settings/Athletes`, lalu isi `Model` dan `Material` dengan karakter baru. Kode menerima rig Humanoid (misalnya dari Mixamo atau Character Creator, avatar dalam T-pose), atau rig dengan nama tulang yang sama seperti enum `Bone`.
- **Suara**: suara sekarang dibuat lewat kode sebagai pengganti sementara. Isi klip rekaman di komponen `SoundBank` pada objek `Match`.
- **Kamera**: posisi dan sudutnya ada di komponen `BroadcastCamera`.

## Isi kode

- `Core`: fisika kok, aturan, lawan komputer, dan gerak tubuh. Tidak bergantung pada Unity, jadi bisa diuji cepat.
- `Runtime`: penghubung ke model, kamera, suara, input, dan tampilan.
- `Editor`: penyiapan otomatis dan pembuatan APK.
- `Tests`: 19 tes, jalankan lewat Window > General > Test Runner.

Semua atlet fiktif. Font Sofia Sans berlisensi OFL (salinannya di `Art/Fonts`).
