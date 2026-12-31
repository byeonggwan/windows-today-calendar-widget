# Today Calendar widget for Windows

A small desktop widget that lists **today's events from every Google account you add**, merged into one list. Click an event to open it in Google Calendar; the button in the corner opens the whole day.

Built on [BWUI](https://github.com/byeonggwan/bwui), a small design system for Windows desktop widgets.

| Light | Dark |
|---|---|
| ![Today, light](docs/today-light.png) | ![Today, dark](docs/today-dark.png) |

| After pressing › |
|---|
| ![Tomorrow](docs/tomorrow-light.png) |

- Shows the calendars each account has ticked in Google Calendar, so it matches what you see there.
- All-day events first, then by time. Finished events are dimmed, the current one is bold with its end time, and the next one says how soon it starts.
- **›** looks ahead a day at a time, with *Tomorrow* / *In 3 days* under the date; **⌂** comes back to today. Left alone for a minute, it goes back to today by itself. Tomorrow is fetched together with today, so the first › shows it at once.
- The header stays put; the card grows or shrinks downward as the day's events change. On busy days, click **Show N more** at the bottom to expand the card in place and view the rest of the day's events (and **Show less** to collapse it back).
- Links in an event (its video call, location and description) get a chip at the end of the row: one link opens directly (**PR #42**, **AICMS-818**, **Join**), several open a short list. A video call's **Join** stands out from 10 minutes before. Clicking the row itself still opens the event in Google Calendar; right-clicking it lists its links too.
- Long titles are shortened on the row; the full title is in the tooltip.
  - Issue keys come out: `[AICMS-818]`, `(#123)`, `AICMS-818 /` at either end, and any key the event links to.
  - **Title rules** leave out whatever else you choose, on every event: right-click → **Edit title rules…** opens `title-rules.txt` in Notepad, and saving applies it at once. One rule a line: plain text is removed as written (any case); `/pattern/` is a regular expression, `/pattern/i` ignores case; `#` starts a comment.
  - Right-clicking an event also lists its `[tags]`: ticking one adds it as a rule. With `[배포작업]` and `[배포]`, `[완료] [배포작업] PTTLIW-6473 - [배포][수원대] LX 업데이트` shows as `[완료] [수원대] LX 업데이트`; the rule `/\(\d+\/\d+[^)]*\)$/` would also drop a trailing note like `(11/24 오전 11시)`.
- With more than one account, a colored dot marks which account each event is from. An event on two calendars or accounts is shown once.
- Leaves out cancelled events, events you declined, and working-location entries.
- Read-only access. Each account's sign-in is stored encrypted for your Windows user (DPAPI); nothing is sent anywhere except Google.

> Labels follow your Windows display language: Korean, or English for everything else.

## Requirements

Windows 10 or 11. It uses the .NET Framework 4.8 that ships with Windows.

## Install

1. Download `TodayCalendar.exe` from [Releases](https://github.com/byeonggwan/windows-today-calendar-widget/releases).
2. Put it in `%LOCALAPPDATA%\TodayCalendar\` and run it there. Only that copy updates itself.
3. Right-click the widget → **Add Google account** (**구글 계정 추가**) and sign in in the browser. Repeat for each account.

The app is not verified by Google, so the sign-in page says *Google hasn't verified this app*. Choose **Advanced → Go to Today Calendar Widget (unsafe)** to continue. It only asks for read-only calendar access; see [PRIVACY.md](PRIVACY.md).

You stay signed in until you remove the account or revoke access at Google.

### Work accounts

If your company's Google Workspace only allows approved apps, signing in shows *Access blocked … admin_policy_enforced*. Your admin can allow the app (Admin console → Security → API controls); otherwise use the accounts that allow it.

## Build it yourself

Releases have the app's Google OAuth client built in. The repository doesn't, so a build of your own needs a client of its own:

1. In [Google Cloud console](https://console.cloud.google.com/), create a project and enable **Google Calendar API**.
2. **Google Auth Platform**: fill in **Branding** (name, email, home page and privacy policy links), choose **External** under **Audience** and **Publish app**. In *Testing*, Google signs users out every 7 days.
3. **Clients → Create client** of type **Desktop app**, and download its JSON as `oauth-client.json` next to `build.ps1`. It is git-ignored.
4. Build and install:

```powershell
git clone https://github.com/byeonggwan/windows-today-calendar-widget.git
cd windows-today-calendar-widget
powershell -ExecutionPolicy Bypass -File .\build.ps1
Start-Process "$env:LOCALAPPDATA\TodayCalendar\TodayCalendar.exe"
```

A build without `oauth-client.json` asks for a client file instead (right-click → **Choose OAuth client file…**). The release workflow reads the client from the `GOOGLE_CLIENT_ID` and `GOOGLE_CLIENT_SECRET` repository secrets.

## Menu

| Item | Does |
|---|---|
| *(right-clicking an event)* the event's links, Open event in Google Calendar, Hide [tag] in titles | Listed above the usual items; a hidden tag is a title rule for every event |
| Edit title rules… | Opens `title-rules.txt` in Notepad |
| Open Google Calendar | Today's day view, in the first account |
| Add Google account | Signs in another account in the browser (also re-signs an existing one) |
| Remove account: … | Forgets the account here and revokes the widget's access at Google |
| Choose OAuth client file… | Only in builds without a built-in client: loads a client JSON |
| Refresh / Size / Theme / Start with Windows / Updates / Exit | Standard BWUI items |

Events refresh every 5 minutes (every 10 on battery) and at midnight.

## Files

Data lives in `%LOCALAPPDATA%\TodayCalendar`:

| File | Contents |
|---|---|
| `oauth-client.json` | Only for builds without a built-in client: a copy of the client JSON you chose |
| `accounts.json` | Each account's email and its refresh token, encrypted with DPAPI for your Windows user |
| `settings.txt` | Position, size, theme, update settings |
| `title-rules.txt` | Text and patterns to leave out of event titles, one a line |
| `error.log` | Why a refresh failed or came back empty (error codes and calendar counts only, never event details) |

## Uninstall

1. Right-click → **Remove account** for each account (this revokes access at Google), then **Exit**.
2. Delete `%LOCALAPPDATA%\TodayCalendar` and the `TodayCalendar` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` if you turned on Start with Windows.

## Disclaimer

This is an unofficial community project, not affiliated with or endorsed by Google. Google Calendar is a trademark of Google LLC.

## License

MIT
