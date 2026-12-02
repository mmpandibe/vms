# Deployment guide

Status: Stage 15, 2 December 2026. Hosting is not chosen yet (O-08), so this guide installs VMS on one Windows computer or server with SQL Server. It is tested on this development computer as a release copy (see section 6).

## 1. What you need

| Need | Notes |
|---|---|
| Windows Server 2022 or Windows 11 | The master key uses Windows key storage |
| .NET 10 runtime (ASP.NET Core) | Or publish self-contained |
| SQL Server 2019 or newer | Express works for a pilot. Express has no backup encryption: keep the backup folder on an encrypted disk (BitLocker) |
| A TLS certificate | In LocalMachine\My, with the host name of VMS |
| An email service | Not built yet (O-08). Until then emails are written as files to the mail folder |
| Two people for the master key backup | See the operations runbook |

## 2. Make the package (on the build computer)

```powershell
.\deploy\publish.ps1
```

It builds the web app, publishes the API with the web app in `wwwroot`, publishes the database tool, removes development settings and symbols, and writes `artifacts\VMS-<version>.zip`.

## 3. Install or update (on the server, as administrator)

```powershell
Expand-Archive VMS-<version>.zip C:\Install\VMS-<version>
cd C:\Install\VMS-<version>
.\install.ps1 -Url https://vms.example.org -HostName vms.example.org -CertificateSubject vms.example.org
```

The script:

1. Creates `%ProgramData%\VMS` with folders for keys, files, mail, logs. Only SYSTEM and administrators may read the key folder.
2. Stops a running VMS and copies the program to `%ProgramFiles%\VMS`.
3. Runs `Vms.Database install`: creates the machine master key **only if there is none** (it never replaces one) and creates or updates both databases.
4. Writes `appsettings.Production.json` with Windows sign-in to SQL Server, so no password is stored.
5. Registers the task `VMS` that starts with Windows as SYSTEM and starts again after a failure.

The database tool only works on databases named VMS and VMS_Keys (or its own development and test names), so it can never touch another database on the same server.

Give the computer account or SYSTEM access to the two databases (`db_owner` during installation, then the `vms_app` role).

A Windows service would be cleaner than a task. It needs the package Microsoft.Extensions.Hosting.WindowsServices, which means a download; ask before adding it.

## 4. First accounts

```powershell
& "$env:ProgramFiles\VMS\tools\Vms.Database.exe" first-account admin
& "$env:ProgramFiles\VMS\tools\Vms.Database.exe" first-account approver
```

Each shows a one-time link. The two people set their passwords and second steps, then the Technology Admin adds the others and HR approves them.

## 5. Settings

| Setting | Meaning |
|---|---|
| `ConnectionStrings:Vms`, `ConnectionStrings:VmsKeys` | The data and keys databases. Keep them on separate backups |
| `MasterKey:Store` | `windows-machine`, or `windows-user` for a pilot without administrator rights |
| `MasterKey:Folder` | The folder of the encrypted master key |
| `Documents:Folder`, `Mail:Folder` | Uploaded files (encrypted) and email files |
| `Identity:WebAddress` | The address in emails |
| `AllowedHosts` | The host name; other names are refused |
| `Assistant:Agents` | AI per purpose. Empty means AI is off. The fake agent is for tests only |
| `Kestrel:Endpoints:Https:Certificate` | Written by the installer from `-CertificateSubject` |

## 6. Tested on this computer

The package was built with `publish.ps1`, unpacked, installed with the database tool against new test databases and a key in a test folder (`windows-user`, because the test had no administrator rights), and started in Production on its own port. The release check (`tests/e2e/release.spec.ts`) then opened the sign-in page, signed in, and checked the content security policy, the headers and the health address of the installed copy. The task and the machine key need administrator rights and were not tried here.
