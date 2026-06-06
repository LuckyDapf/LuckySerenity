# LuckySerenity

**Languages:** [English](README.md) · [Русский](README.ru.md) · [한국어](README.ko.md)

Windows용 폴더 단위 파일 일괄 암호화/복호화 데스크톱 유틸리티입니다.

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/platform-Windows-0078D4?logo=windows&logoColor=white)
![License](https://img.shields.io/badge/license-MIT-green)

---

## 주요 기능

- 선택한 폴더 및 하위 폴더의 파일을 재귀적으로 암호화/복호화
- **AES-256-GCM** — 무결성 검증이 포함된 인증 암호화
- **Argon2id** 비밀번호 기반 키 유도 (대체: PBKDF2-SHA256)
- 대용량 파일 청크 처리 (~1 MB, 낮은 메모리 사용)
- 확장자 필터 (예: `.txt`, `.docx`, `.pdf`)
- 실시간 진행률: 속도, 남은 시간, 현재 파일
- 밝은/어두운 UI 테마
- 마지막 폴더, 창 크기, 필터 설정 저장

---

## 요구 사항

| | |
|---|---|
| **OS** | Windows 10 / 11 |
| **실행** | [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) |
| **빌드** | [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) |

---

## 빠른 시작

### 소스에서 빌드

```powershell
git clone https://github.com/YOUR_USERNAME/LuckySerenity.git
cd LuckySerenity\LuckySerenity
dotnet build -c Release
```

실행:

```powershell
dotnet run -c Release --project LuckySerenity.csproj
```

또는 Visual Studio 2022에서 `LuckySerenity.sln`을 열고 **F5**를 누르세요.

빌드 후 실행 파일:

```
LuckySerenity\bin\Release\net8.0-windows\LuckySerenity.exe
```

### 단일 폴더로 배포

```powershell
cd LuckySerenity
dotnet publish LuckySerenity.csproj -c Release -r win-x64 --self-contained false -o publish
```

결과물은 `publish\` 폴더에 있습니다.

---

## 사용 방법

1. 폴더 선택 (**Browse** 버튼 또는 창으로 드래그 앤 드롭).
2. 비밀번호 입력 및 확인.
3. 필요 시 확장자 필터를 켜고 쉼표로 구분하여 입력.
4. **Encrypt**(암호화) 또는 **Decrypt**(복호화) 클릭.
5. 결과 확인 후 **Delete originals**로 `.enc` 파일이 있는 원본 파일 삭제.

> **참고:** 암호화 시 `filename.ext.enc`가 생성되며 원본은 유지됩니다. 복호화 시 원래 이름으로 복원되고 `.enc` 파일은 삭제됩니다. 암호화 중 원본은 **자동으로 삭제되지 않습니다**.

---

## 암호화 파일 형식

| 필드 | 크기 | 설명 |
|------|------|------|
| Magic | 4 B | `LSER` |
| Version | 1 B | `1` |
| KDF type | 1 B | Argon2id 또는 PBKDF2-SHA256 |
| Salt length | 1 B | 16 |
| Nonce prefix length | 1 B | 8 |
| Chunk size | 4 B | little-endian, 기본 1 MiB |
| Original size | 8 B | little-endian |
| Salt | 16 B | 무작위 |
| Nonce prefix | 8 B | 무작위 |

각 데이터 청크: `청크_길이 (4 B) + ciphertext + GCM 태그 (16 B)`.

---

## 프로젝트 구조

```
LuckySerenity/
├── .github/workflows/build.yml   # GitHub Actions CI 빌드
├── LICENSE                       # MIT License
├── README.md                     # English
├── README.ru.md                  # Russian
├── README.ko.md                  # Korean (이 파일)
├── .gitignore
├── .gitattributes
└── LuckySerenity/
    ├── LuckySerenity.sln
    ├── LuckySerenity.csproj
    ├── Program.cs
    ├── MainForm.cs               # UI
    ├── FileProcessor.cs          # 폴더 탐색 및 처리
    ├── EncryptionService.cs
    ├── DecryptionService.cs
    ├── CryptoHelper.cs           # AES-GCM, Argon2id, 헤더
    ├── SettingsManager.cs
    └── OriginalFileCleanupService.cs
```

---

## 보안 참고

- 강력하고 고유한 비밀번호를 사용하세요. 비밀번호 복구는 불가능합니다.
- 원본 삭제 전에 항상 복호화 결과를 확인하세요.
- 각 파일마다 고유한 salt와 nonce prefix가 사용됩니다.
- GCM 인증 태그가 변조를 감지합니다. 잘못된 비밀번호나 손상된 데이터는 복호화에 실패합니다.

---

## GitHub에 업로드 (단계별)

`YOUR_USERNAME`을 GitHub 사용자 이름으로 바꾸세요.

### 1. GitHub에서 저장소 생성

- https://github.com/new 열기
- 저장소 이름: `LuckySerenity`
- Public 또는 Private
- README, `.gitignore`, license는 **추가하지 마세요** (로컬에 이미 있음)
- **Create repository** 클릭

### 2. PC에서 첫 push

```powershell
cd E:\source\LuckySerenity

git add .
git status
git commit -m "Initial commit: LuckySerenity file encryption utility"
git branch -M main
git remote add origin https://github.com/YOUR_USERNAME/LuckySerenity.git
git push -u origin main
```

### 3. 저장소 URL 업데이트 (선택)

`LuckySerenity/LuckySerenity.csproj`에서 `<RepositoryUrl>`의 `YOUR_USERNAME`을 변경하세요.

### 4. GitHub CLI 사용

```powershell
gh auth login
gh repo create LuckySerenity --public --source=. --remote=origin --push
```

### 5. 릴리스 생성 (선택)

```powershell
dotnet publish LuckySerenity/LuckySerenity.csproj -c Release -r win-x64 --self-contained true -o artifacts/publish
cd artifacts
Compress-Archive -Path publish\* -DestinationPath LuckySerenity-1.0.0-win-x64.zip

gh release create v1.0.0 LuckySerenity-1.0.0-win-x64.zip --title "v1.0.0" --notes "First release"
```

---

## 라이선스

이 프로젝트는 [MIT License](LICENSE) 하에 배포됩니다.

Copyright (c) 2026 Lucky
