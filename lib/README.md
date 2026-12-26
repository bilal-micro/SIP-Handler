# Local Dependencies (`lib/`)

This directory holds proprietary third-party SDK assemblies that are excluded from git via `.gitignore`.

## Required Assembly
- **`OzekiSDK.dll`** — Licensed Ozeki VoIP SIP SDK assembly (.NET Framework 4.8).

## Setup
Place your licensed copy at:

```text
lib/OzekiSDK.dll
```

If you store `OzekiSDK.dll` elsewhere, override the MSBuild property when building:

```powershell
msbuild SIPManagementNewMVVM.sln /p:OzekiSdkPath="C:\path\to\OzekiSDK.dll"
```
