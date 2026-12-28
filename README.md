# HiSweet Proxy

**Your phone. Your choice of firmware.**

HiSweet Proxy is a Windows app that works with Huawei HiSuite and HonorSuite. It patches the suite, intercepts its update requests, and lets you change the requested firmware before the request reaches the server.

[Website](https://hisweet.pro/index.php) · [ROMs](https://hisweet.pro/roms.php) · [Documentation](https://hisweet.pro/documents.php)

![HiSweet Proxy web panel](https://hisweet.pro/assets/app.jpg)

> [!WARNING]
> Flashing firmware can erase your data or brick your phone. Back up first, charge the battery and use only packages made for your exact model and region. Downgrading can disable USB, fastboot or fast charging. Use at your own risk.

## Features

- One-click setup for HiSuite and HonorSuite
- Choose the target model, region and Base, Cust and Preload packages
- Intercept **Upgrade**, **Roll Back** or **Recovery** requests
- Request firmware as **Normal**, **Roll Back**, **Recovery** or **Magic OS**
- Live view of outgoing requests and incoming responses
- JSON regex rules that can be saved and loaded
- Automatic traffic redirection, or a manual proxy on `127.0.0.1:7776`

## Supported suite versions

| Suite | Versions | Patch source |
|---|---|---|
| HiSuite | 14.0.0.380, 17.0.0.100, 17.0.0.110 | Built in |
| HiSuite | 16.0.0.120 | `custompatches/patches.json` |
| HonorSuite | 11.0.0.714, 11.0.0.726, 11.0.0.738 | `custompatches/patches.json` |

## Requirements

- Windows
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (the SDK if building from source)
- Administrator rights
- [HiSuite](https://consumer.huawei.com/en/support/hisuite/) or [HonorSuite](https://www.honor.com/global/tech/honor-suite/), installed in its default folder

## Getting started

1. Install HiSuite or HonorSuite.
2. Run HiSweet Proxy as administrator.
3. Click **Open Panel** (`http://127.0.0.1:6969/`).
4. Press **SETUP HiSuite** or **SETUP HonorSuite**.
5. Copy a ROM from the [ROMs page](https://hisweet.pro/roms.php) and press **Paste Firmware**.
6. Choose the intercept mode and firmware type.
7. Open the suite, connect your phone and start the update.

## Build from source

```bash
git clone https://github.com/ProfessorJTJ/HiSweet-Proxy.git
cd HiSweet-Proxy
dotnet build "HiSweet Proxy/HiSweet Proxy.csproj" -c Debug
```

Run the app from `HiSweet Proxy/bin/Debug/net10.0-windows/`. The web panel (`html/`) and `custompatches/` currently live in that folder, so keep them next to the executable.

## Regex scripts

Scripts rewrite traffic as it passes through. Note that the key is spelled `patters`.

```json
{
  "scripts": [
    {
      "type": "out",
      "patters": [
        { "target": "url",    "action": "match",   "pattern": "BL/v1/Check" },
        { "target": "header", "action": "replace", "pattern": "x-devModel", "replace": "LMU-AL10" },
        { "target": "body",   "action": "replace", "pattern": "upgrade",    "replace": "recovery" }
      ]
    }
  ]
}
```

| Field | Values |
|---|---|
| `type` | `out` (requests), `in` (responses) |
| `target` | `url` (match only), `header` (replace only), `body` (match or replace) |

All `match` rules must succeed before anything is replaced. A fuller example is in the [documentation](https://hisweet.pro/documents.php#scripts).

## What it changes on your PC

- Installs and trusts a local root certificate so it can decrypt HTTPS. It is not removed when the app closes.
- Modifies HiSuite or HonorSuite files. Originals are saved alongside them with an `_o` suffix (for example `HiSuite_o.exe`).
- Redirects the suite's HTTPS traffic (and HTTP, if enabled) using WinDivert.
- Stores settings in `%APPDATA%\HiSweet_Proxy`.

## Security notes

- Run it only on a trusted private network. Ports `6969`, `7776` and `7777` listen on all network interfaces and have no authentication.
- Close the app when you finish. To remove the certificate, open `certmgr.msc`, check **Trusted Root Certification Authorities** and delete the Titanium certificate. Check the computer store (`certlm.msc`) too.

## Troubleshooting

| Problem | Try |
|---|---|
| No requests appear | Run SETUP again and restart the suite |
| No update offered | Check model, region and versions, then try another firmware type |
| Setup returns `AccessDenied` | Close the suite and run HiSweet Proxy as administrator |
| Setup returns `UnSupportedVersion` | Install a version listed above |

## Credits

[Titanium.Web.Proxy](https://github.com/justcoding121/titanium-web-proxy) · [WinDivert](https://github.com/basil00/WinDivert) · [WindivertDotnet](https://github.com/xljiulang/WindivertDotnet) · [Newtonsoft.Json](https://github.com/JamesNK/Newtonsoft.Json)

## License and disclaimer

[MIT](LICENSE) © 2026 JTJ

HiSweet Proxy is an independent project, not affiliated with or endorsed by Huawei or Honor.
