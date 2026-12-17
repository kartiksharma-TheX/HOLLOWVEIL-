# HOLLOWVEIL — Phase 1 Android build (phone-friendly)

**Current state:** workflow/source prepared, but no build has run. Unity is not installed in this workspace and there is no authenticated GitHub repository here. The APK, size report, and performance figures are still missing.

## 1. GitHub repo banao

1. GitHub app ya browser se repository create karo. **Public vs private pehle decide karo**—public repo mein source code sabko dikhega; private repo Free plan ke monthly Actions minutes use karta hai.
2. Is code-only source package ko upload karo. `HOLLOWVEIL_PRIVATE_QUARANTINE` ya koi model/texture/audio binary repo mein upload mat karna. Git LFS use nahi karna.
3. Source push/upload ke baad **Actions** tab kholo. PR/fork builds intentionally disabled hain, kyunki Unity account secrets fork builds ko nahi milne chahiye.

## 2. Unity secrets add karo

Repo → **Settings → Secrets and variables → Actions → New repository secret**:

- `UNITY_EMAIL`
- `UNITY_PASSWORD`

Password chat, source code, ya kisi file mein mat bhejna. GameCI ka current Unity Personal seat flow account credentials use karta hai; is project mein abhi test nahi hua. Agar Unity 2FA/device verification se CI rukta hai, failure ka exact log share karo—secret share mat karo.

## 3. Debug APK run karo

Actions → **HOLLOWVEIL Debug APK** → **Run workflow**. `main` branch par push bhi build chalaata hai. Unity 6 version `6000.3.30f1`, target Android ARM64, output debug-signed sideload APK hai; AAB/Google Play is phase mein nahi hai.

Green build par `HOLLOWVEIL-Debug-APK` artifact download karo. Us ZIP mein APK aur build-size/report/log files honge; artifact 3 din baad expire hota hai. `build-size-report.txt` mein strict `<100,000,000 bytes` target check hoga. `v*` tag par GitHub Release tabhi publish hota hai jab repo variable `HV_RELEASE_APPROVED=true` ho. Yeh variable compile, size, phone test aur owner approval ke baad hi set karo. Abhi koi stable Android keystore secret configured nahi hai; Phase 1 APK debug-signed hoga. Repeat-install updates ke liye stable keystore secrets baad mein add/verify karne honge.

## 4. Important: abhi game content hosted nahi hai

APK ka scene bootstrap/downloader screen hai. `Assets/Resources/HVBootstrapEndpoints.json` mein Hugging Face primary aur GitHub Releases mirror ke `OWNER` placeholders hain. Pehle repo/dataset ke actual names decide hon; phir catalog endpoints set hon. `unity/content/catalog.template.json` sirf empty schema template hai—isme koi pack, hash, ya fake content size nahi hai.

Downloader code Core + Night 1/tier files ke liye total size, free storage, Wi-Fi warning, progress/speed/ETA, pause/resume, retries, SHA-256 verification, Addressables catalog loading, Verify/Repair aur Delete Packs implement karta hai, magar Unity mein compile/run nahi hua. **Pehle CI compile green hona chahiye.** Is bootstrap APK mein Chapter 1 scene/content nahi hai, so ise playable game samajhkar release mat karna.

## 5. Free-plan reality

Public GitHub repo standard runners ko free use kar sakta hai, lekin public hone se code public hota hai. GitHub Free private repos mein monthly compute allowance hota hai. Free plan par Actions artifact/Packages storage shared 500 MB hai; yeh workflow debug artifact ko 3 din rakhta hai. GitHub Actions cache alag 10 GB/repository limit ke andar rehta hai. Large game content Git/Git LFS mein nahi rakhna.

Cloudflare R2 use nahi kiya gaya; uske liye owner ki alag approval chahiye. Backblaze B2 ki terms/limits bhi verify nahi hui hain.

## 6. Safety gates

- Locked `lxh_ghost_final.glb`: licence **TO CONFIRM**, public hosting/shipping blocked; Unity source/repo mein nahi hai. SHA-256 lock `unity/legal/ENTITY_ASSET_LOCK.json` mein hai.
- Sayuri/DOAX3-provenance FBX: blocked, Unity source se bahar.
- PBR textures: import disabled until each asset is shown (name, source, licence, size, preview) and approved.
- Renderpeople A1/A2/A3: selected from shortlist, not downloaded; modern clothes need a separately approved Bombay-1998 wardrobe treatment before use.

Agar action fail ho, report mein exact failed step/log do. Build ke bina APK size ya device FPS claim mat karo.
