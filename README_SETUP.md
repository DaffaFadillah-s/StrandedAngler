# Stranded Angler: Wild Drift — Unity 6 Setup Guide

## 1. Buka Proyek di Unity Hub
- Pastikan versi Editor adalah **Unity 6 (`6000.6.5f1`)**.
- Tambahkan folder proyek ini (`StrandedAngler_UnityProject`) di Unity Hub dan buka.

## 2. Buat Prototype Scene Sekali Klik
1. Setelah kompilasi script selesai, klik menu di bar atas Unity Editor:
   **`StrandedAngler -> Setup Playable Prototype Scene`**
2. Scene `Assets/Scenes/MainLakePrototype.unity` akan otomatis dibuat lengkap dengan:
   - `GameController`, `FishDatabase` (`fish_database.json`), `DayWeatherFSM`, `EcoHorrorManager` (`wanderer_dialogues.json`), `CustomizationManager`, dan `FishingMinigameController`
   - `Player_Angler` (gerak `A`/`D` atau Panah, `Shift` lari, `E` interaksi, `J` buka Field Journal)
   - Area Camper Van (kiri, `[E]` istirahat ganti hari), Pengelana Misterius (tengah, `[E]` jual ikan & upgrade), dan Dermaga Danau (kanan, `[E]` memancing + `Space`/`Klik Kiri` minigame Focus Bar ala *Fisch*)

## 3. Cara Mengolah Sprite Sheet Menjadi PNG Transparan Siap Pakai
Saat ini gambar animasi mentah berlatar `#FF00FF` sudah digenerate di folder artifacts. Untuk memotong background magenta dan menyamakan ukuran grid (`128x128` Player, `160x160` NPC Pengelana, `192x256` Pohon) + mengunci posisi kaki (*foot-pinning*), jalankan di terminal lokal yang memiliki Python + Pillow:

```powershell
python "C:\Users\Acer Nitro GK\.gemini\antigravity\brain\9942a8fc-0168-4b32-87ef-50f5b29ccbce\scratch\process_spritesheets.py" `
  --artifacts "C:\Users\Acer Nitro GK\.gemini\antigravity\brain\9942a8fc-0168-4b32-87ef-50f5b29ccbce" `
  --out "c:\Users\Acer Nitro GK\Downloads\FishGame\StrandedAngler_UnityProject\Assets\Art\Sprites"
```

Setelah masuk `Assets/Art/Sprites/`:
- Atur **Texture Type:** `Sprite (2D and UI)`, **Sprite Mode:** `Multiple`, **Pixels Per Unit:** `32`, **Filter Mode:** `Point (no filter)`, **Compression:** `None`.
- Slice per grid sel (`128x128` / `160x160` / `192x256`) dengan **Pivot:** `Bottom Center`.
- Untuk pohon/rumput 60 FPS yang melambai halus dengan kekuatan angin cuaca, gunakan material shader `WildDrift/URP2D_WindSwaySprite` (`Assets/Shaders/WildDrift_WindSway2D.shader`).
