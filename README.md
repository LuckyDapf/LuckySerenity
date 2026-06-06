# LuckySerenity

**Languages:** [English](README.md) · [Русский](README.ru.md) · [한국어](README.ko.md)

Windows desktop utility for batch encryption and decryption of files in a folder tree.

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/platform-Windows-0078D4?logo=windows&logoColor=white)
![License](https://img.shields.io/badge/license-MIT-green)

---

## Features

- Recursive encrypt/decrypt for all files in a folder
- **AES-256-GCM** — authenticated encryption with integrity verification
- **Argon2id** key derivation from password (fallback: PBKDF2-SHA256)
- Chunked processing for large files (low memory usage, ~1 MB blocks)
- Extension filter (e.g. `.txt`, `.docx`, `.pdf`)
- Live progress: speed, ETA, current file
- Light and dark UI themes
- Remembers last folder, window size, and filter settings

---

## Requirements

| | |
|---|---|
| **OS** | Windows 10 / 11 |
| **Runtime** | [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (to run published build) |
| **Build** | [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) |

---

## Quick start

### Build from source

```powershell
git clone https://github.com/YOUR_USERNAME/LuckySerenity.git
cd LuckySerenity\LuckySerenity
dotnet build -c Release
```

Run:

```powershell
dotnet run -c Release --project LuckySerenity.csproj
```

Or open `LuckySerenity.sln` in Visual Studio 2022 and press **F5**.

Executable after build:

```
LuckySerenity\bin\Release\net8.0-windows\LuckySerenity.exe
```

### Publish single-folder build

```powershell
cd LuckySerenity
dotnet publish LuckySerenity.csproj -c Release -r win-x64 --self-contained false -o publish
```

Output is in the `publish\` folder.

---

## Usage

1. Select a folder (**Browse** or drag-and-drop onto the window).
2. Enter a password and confirm it.
3. Optionally enable extension filter and list extensions separated by commas.
4. Click **Encrypt** or **Decrypt**.
5. After verifying results, use **Delete originals** to remove unencrypted files that have a matching `.enc` copy.

> **Note:** Encryption creates `filename.ext.enc` and keeps the original file. Decryption restores the original name and removes the `.enc` file. Originals are never deleted automatically during encryption.

---

## Encrypted file format

| Field | Size | Description |
|-------|------|-------------|
| Magic | 4 B | `LSER` |
| Version | 1 B | `1` |
| KDF type | 1 B | Argon2id or PBKDF2-SHA256 |
| Salt length | 1 B | 16 |
| Nonce prefix length | 1 B | 8 |
| Chunk size | 4 B | little-endian, default 1 MiB |
| Original size | 8 B | little-endian |
| Salt | 16 B | random |
| Nonce prefix | 8 B | random |

Each data chunk: `chunk_length (4 B) + ciphertext + GCM tag (16 B)`.

---

## Project structure

```
LuckySerenity/
├── .github/workflows/build.yml   # CI build on GitHub Actions
├── LICENSE                       # MIT License
├── README.md                     # English (this file)
├── README.ru.md                  # Russian
├── README.ko.md                  # Korean
├── .gitignore
├── .gitattributes
└── LuckySerenity/
    ├── LuckySerenity.sln
    ├── LuckySerenity.csproj
    ├── Program.cs
    ├── MainForm.cs               # UI
    ├── FileProcessor.cs          # Directory scan & orchestration
    ├── EncryptionService.cs
    ├── DecryptionService.cs
    ├── CryptoHelper.cs           # AES-GCM, Argon2id, header
    ├── SettingsManager.cs
    └── OriginalFileCleanupService.cs
```

---

## Security notes

- Use a strong, unique password. There is no password recovery.
- Always verify decrypted files before deleting originals.
- Encrypted files include per-file random salt and nonce prefix.
- GCM authentication tag detects tampering; wrong password or corrupted data fails decryption.

---

## Publish to GitHub (step by step)

Replace `YOUR_USERNAME` with your GitHub username.

### 1. Create repository on GitHub

- Open https://github.com/new
- Repository name: `LuckySerenity`
- Visibility: Public or Private
- **Do not** add README, `.gitignore`, or license (they already exist locally)
- Click **Create repository**

### 2. First push from your PC

```powershell
cd E:\source\LuckySerenity

git add .
git status
git commit -m "Initial commit: LuckySerenity file encryption utility"
git branch -M main
git remote add origin https://github.com/YOUR_USERNAME/LuckySerenity.git
git push -u origin main
```

### 3. Update repository URL in project (optional)

Edit `LuckySerenity/LuckySerenity.csproj` — replace `YOUR_USERNAME` in `<RepositoryUrl>`.

### 4. GitHub CLI alternative

```powershell
gh repo create LuckySerenity --public --source=. --remote=origin --push
```

### 5. Create a release (optional)

```powershell
dotnet publish LuckySerenity/LuckySerenity.csproj -c Release -r win-x64 --self-contained true -o artifacts/publish
cd artifacts
Compress-Archive -Path publish\* -DestinationPath LuckySerenity-1.0.0-win-x64.zip

gh release create v1.0.0 artifacts/LuckySerenity-1.0.0-win-x64.zip --title "v1.0.0" --notes "First release"
```

---

## License

This project is licensed under the [MIT License](LICENSE).

Copyright (c) 2026 Lucky
