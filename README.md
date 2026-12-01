# POSManager

A Windows desktop point-of-sale system for a small supermarket, backed by an ASP.NET Core API and one central SQLite database.

## Current features

- Product catalogue with barcode and PLU lookup, categories, selling/cost prices and active status
- Quick Access products for fast-selling items such as sweets and cola nut
- Cashier checkout with a barcode-scanner-friendly input, cart, discounts and split tender (cash, transfer and card)
- Stock-in, stock-out and stock-count adjustments with movement history
- Automatic stock deduction during checkout
- Low-stock watch
- Sales history, receipt preview and receipt printing
- Blue default theme with a red accent option
- One API/database host with multiple WPF cashier terminals on the same private LAN

## Requirements

- Windows 10/11
- .NET 10 SDK
- Visual Studio 2022 or a recent .NET-capable IDE
- A private local network/router for multiple terminals

## Run locally

1. Open `POSManager.slnx`.
2. Restore NuGet packages.
3. Set `POSManager.Api` as the startup project and run the `http` profile.
4. The API listens on `http://0.0.0.0:5080`. On first startup it creates `POSManager.Api/posmanager.db` and applies EF Core migrations automatically.
5. Run `POSManager.Desktop`. The first terminal defaults to `http://127.0.0.1:5080/`.

You can also start the API from a terminal:

```powershell
dotnet run --project POSManager.Api --launch-profile http
```

And start the desktop client:

```powershell
dotnet run --project POSManager.Desktop
```

## Connect the second cashier laptop

1. Keep the API running on the host laptop.
2. Find the host laptop's LAN IPv4 address with `ipconfig` (for example, `192.168.1.20`).
3. Allow inbound TCP port **5080** in Windows Defender Firewall for **Private** networks only.
4. Install/run the same WPF application on the second laptop.
5. Open **Settings** and set the API address to `http://192.168.1.20:5080/` (replace the example IP with the host's real address).
6. Select **Save connection & test**. The status indicator should show API connected.

Only the host laptop runs the API and stores the SQLite database. The second laptop does not create a separate store database. If the host is off, checkout is unavailable.

## Publish the Windows desktop app

On a Windows machine with the .NET 10 SDK:

```powershell
dotnet publish POSManager.Desktop -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

The published application is placed under `POSManager.Desktop/bin/Release/net10.0-windows/win-x64/publish/`.

Publish the API on the host laptop as well:

```powershell
dotnet publish POSManager.Api -c Release -r win-x64 --self-contained true
```

Keep the API's writable application folder and its `posmanager.db` together when deploying. Back up that database regularly.

## Important network safety note

The API currently uses plain HTTP and does not have cashier authentication yet. It is intended for a trusted, private store LAN only. Do not expose port 5080 to the public internet or configure router port forwarding. Add authentication and HTTPS before using it across untrusted networks.

## Theme and connection settings

The desktop app saves the selected theme and API address in the current Windows user's application data folder. Each cashier terminal can use its own theme and connection setting.
