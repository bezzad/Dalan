# Start Dalan workloads at boot · اجرای دالان بعد از بوت

[English](#english) · [فارسی](#فارسی)

## English

### Install the Agent and enable automatic startup

Use your normal Ubuntu/Linux account with systemd. The download installs the executable and refreshes an existing Agent service if present. For a first installation, sign in with an access key from **My apps**, start your web app, and save its port and site name with the trial command. Stop the foreground Agent with Ctrl+C before installing the service.

```sh
curl -fsSL https://dalans.ir/install.sh | sh
dalan login "$DALAN_KEY"
dalan http 3000 --name mysite
```

```sh
dalan service install
dalan service status
```

A successful local check reports the following status.

```text
Service: installed, active, enabled. Linger: yes.
Ready for boot without login (Dalan Agent).
```

The service uses the same account, configuration and saved sites. Repeat the service install to refresh the same unit. Linger lets systemd start the user manager at boot without a sign-in. If install reports incomplete boot setup, keep the service under your own account. Have an admin run the command below for that account (replace `your-user` with the account running the Agent). Then recheck under your normal account.

```sh
sudo loginctl enable-linger your-user
```

```sh
dalan service status
```

### Publish and verify the site

Enable the web app's existing service or container at startup, if it has one. If it has neither, create a systemd user unit and use the exact command that successfully runs your app in the foreground. Give the executable and working directory absolute paths (systemd expands `%h` to your home directory) and use the same port that the Agent forwards. A service does not load shell startup files.

For example, for a static site served from `~/my-site`, create the unit directory and save the unit below as `~/.config/systemd/user/my-site.service`. For a framework app, substitute the actual production start command.

```sh
mkdir -p ~/.config/systemd/user
```

```ini
[Service]
WorkingDirectory=%h/my-site
ExecStart=/usr/bin/python3 -m http.server 3000 --bind 127.0.0.1
Restart=always
RestartSec=5

[Install]
WantedBy=default.target
```

```sh
systemctl --user daemon-reload
systemctl --user enable --now my-site.service
systemctl --user is-enabled my-site.service
systemctl --user is-active my-site.service
curl -fsS http://127.0.0.1:3000/
```

The [site guide](https://dalanet.ir/guide/site#boot) includes the Agent commands and per-device instructions. After reboot, before signing in to the host, open the public URL from another device and check the app's expected response. The site results in the following command report tunnel connectivity.

```sh
dalan status
```

### Start a bot and verify a reply

Use the [bot guide](https://dalanet.ir/guide/bot) to set the Dalan API address and try your bot. For a new Python bot on Ubuntu, create a virtual environment in the project directory before installing its library. Install Ubuntu's `python3-venv` package if virtual environments are unavailable.

```sh
python3 -m venv .venv
. .venv/bin/activate
```

Reuse an existing bot service or container if you have one. Otherwise, stop the foreground bot and follow the Linux startup step to create a user service with its real start command and working directory. For example, a Python app in a virtual environment can use `ExecStart=%h/my-bot/.venv/bin/python %h/my-bot/bot.py`. Use a different unit and private file per bot.

The guide's hidden terminal prompt saves the token in a file with mode `0600`. The unit's `EnvironmentFile` line points at that file. Keep the token out of the service unit, command arguments, debug logs and reports. The bot service requires the same linger setting as the Agent.

```sh
systemctl --user is-enabled my-bot.service
systemctl --user is-active my-bot.service
loginctl show-user "$(id -un)" --property=Linger --value
```

```text
enabled
active
yes
```

After reboot and before signing in to the host, open the bot chat from another device. Send a command that your bot handles and check its actual reply, for example `/start` with the guide's python-telegram-bot example.

### Docker, Kiri and power recovery

Container restart policies take effect once the engine is running. For system-wide Docker on Ubuntu, verify the engine separately. If needed, enable it at boot with the third command. For rootless Docker, use the user service, verify linger, and check engine access before login after reboot.

```sh
systemctl is-enabled docker.service
systemctl is-active docker.service
sudo systemctl enable --now docker.service
```

```sh
systemctl --user is-enabled docker.service
systemctl --user is-active docker.service
loginctl show-user "$(id -un)" --property=Linger --value
```

Use the startup instructions for your Kiri version and platform to verify whether its engine starts without login. Check engine and container startup separately on your host after reboot. Use the same approach for both Agent and app containers.

Boot startup runs after the computer powers on. Powering the hardware back on when electricity returns is a BIOS/UEFI setting such as **Restore on AC Power Loss**.

## فارسی

### نصب Agent و تنظیم اجرای خودکار

روی Ubuntu یا لینوکس دارای systemd، با حساب عادی خودتان کار کنید. نصب‌کننده فایل اجرایی را نصب می‌کند و اگر سرویس Agent از قبل وجود داشته باشد، آن را با نسخهٔ تازه راه می‌اندازد. برای نصب اول، با کلید بخش «برنامه‌های من» وارد دالان شوید. وب‌برنامه را اجرا کنید و نام و پورت سایت را با فرمان آزمایشی ذخیره کنید. قبل از نصب سرویس، اجرای آزمایشی Agent را با Ctrl+C متوقف کنید.

```sh
curl -fsSL https://dalans.ir/install.sh | sh
dalan login "$DALAN_KEY"
dalan http 3000 --name mysite
```

```sh
dalan service install
dalan service status
```

پس از موفقیت بررسی محلی، این وضعیت را می‌بینید.

```text
Service: installed, active, enabled. Linger: yes.
Ready for boot without login (Dalan Agent).
```

سرویس با حساب عادی خودتان و همان تنظیمات و سایت‌های ذخیره‌شده اجرا می‌شود. نصب دوباره همان واحد سرویس را به‌روز می‌کند. ماندگاری کاربر به systemd اجازه می‌دهد مدیر سرویس‌های کاربر را در بوت، پیش از ورود، اجرا کند. اگر نصب اعلام کرد اجرای بدون ورود آماده نیست، سرویس را زیر همان حساب نگه دارید. مدیر سیستم می‌تواند دستور زیر را اجرا کند. نام کاربر عادی اجراکنندهٔ Agent را جایگزین کنید و سپس با همان حساب دوباره وضعیت را بررسی کنید.

```sh
sudo loginctl enable-linger your-user
```

```sh
dalan service status
```

### انتشار و بررسی سایت

اگر وب‌برنامه سرویس یا کانتینر دارد، شروع خودکار همان را فعال کنید. در غیر این صورت یک واحد systemd برای کاربر بسازید و همان فرمانی را وارد کنید که برنامه را در پیش‌زمینه اجرا می‌کند. مسیر کامل فایل اجرایی و پوشهٔ کاری و همان پورتی را که Agent به آن وصل می‌شود وارد کنید. سرویس فایل‌های راه‌اندازی پوسته را نمی‌خواند.

برای نمونه، اگر سایت استاتیک در پوشهٔ خانگی کاربر قرار دارد، پوشهٔ واحدها را بسازید و نمونهٔ زیر را در فایل واحد ذخیره کنید. برای برنامه‌ای که چارچوب وب دارد، فرمان واقعی اجرای نسخهٔ عملیاتی را جایگزین کنید.

```sh
mkdir -p ~/.config/systemd/user
# ~/.config/systemd/user/my-site.service
```

```ini
[Service]
WorkingDirectory=%h/my-site
ExecStart=/usr/bin/python3 -m http.server 3000 --bind 127.0.0.1
Restart=always
RestartSec=5

[Install]
WantedBy=default.target
```

```sh
systemctl --user daemon-reload
systemctl --user enable --now my-site.service
systemctl --user is-enabled my-site.service
systemctl --user is-active my-site.service
curl -fsS http://127.0.0.1:3000/
```

[راهنمای سایت](https://dalanet.ir/guide/site#boot) فرمان‌های Agent و مراحل مخصوص هر دستگاه را دارد. بعد از ری‌استارت و پیش از ورود به دستگاه میزبان، از یک دستگاه دیگر آدرس عمومی سایت را باز کنید و پاسخ مورد انتظار برنامه را ببینید. وضعیت سایت‌ها در فرمان زیر اتصال تونل را نشان می‌دهد.

```sh
dalan status
```

### اجرای خودکار بات و بررسی پاسخ

با [راهنمای بات](https://dalanet.ir/guide/bot) آدرس API دالان را تنظیم کنید و بات را امتحان کنید. برای بات جدید پایتون روی Ubuntu، پیش از نصب کتابخانه یک محیط مجازی در پوشهٔ پروژه بسازید. اگر ساخت محیط مجازی ممکن نیست، بستهٔ مربوط به آن را از Ubuntu نصب کنید.

```sh
# Ubuntu package: python3-venv
python3 -m venv .venv
. .venv/bin/activate
```

اگر بات سرویس یا کانتینر دارد، از همان استفاده کنید. در غیر این صورت بات پیش‌زمینه را متوقف کنید و طبق بخش اجرای خودکار لینوکس، واحد کاربر را با فرمان واقعی اجرا و پوشهٔ کاری بات بسازید. برای نمونه اگر بات پایتون در محیط مجازی است، خط اجرا می‌تواند به این شکل باشد. برای هر بات نام واحد و فایل خصوصی جداگانه انتخاب کنید.

```ini
ExecStart=%h/my-bot/.venv/bin/python %h/my-bot/bot.py
```

توکن را در اعلان پنهان ترمینال وارد کنید تا در فایل خصوصی با مجوز خواندن و نوشتن فقط برای مالک ذخیره شود. واحد سرویس مسیر همان فایل را می‌خواند. توکن را در واحد، آرگومان فرمان، لاگ یا گزارش قرار ندهید. برای اجرای بدون ورود، بات هم به ماندگاری همان کاربر نیاز دارد.

```sh
systemctl --user is-enabled my-bot.service
systemctl --user is-active my-bot.service
loginctl show-user "$(id -un)" --property=Linger --value
```

```text
enabled
active
yes
```

بعد از ری‌استارت و پیش از ورود به دستگاه میزبان، از دستگاه دیگری گفت‌وگوی بات را باز کنید. فرمانی را که بات انجام می‌دهد بفرستید و پاسخ واقعی را بررسی کنید. در نمونهٔ پایتون راهنما می‌توانید فرمان شروع را بفرستید.

### Docker، Kiri و برگشت برق

سیاست ری‌استارت کانتینر بعد از بالا آمدن موتور اعمال می‌شود. برای Docker سیستمی در Ubuntu، اول وضعیت موتور را جدا بررسی کنید. در صورت نیاز با دستور سوم، اجرای خودکار آن را فعال کنید. برای Docker بدون دسترسی root، سرویس کاربر و ماندگاری آن را بررسی کنید و بعد از بوت و پیش از ورود، دسترسی به موتور را آزمایش کنید.

```sh
systemctl is-enabled docker.service
systemctl is-active docker.service
sudo systemctl enable --now docker.service
```

```sh
systemctl --user is-enabled docker.service
systemctl --user is-active docker.service
loginctl show-user "$(id -un)" --property=Linger --value
```

برای Kiri، شیوهٔ اجرای خودکار موتور را در راهنمای نسخه و سیستم خود بررسی کنید. بعد از بوت، اجرای موتور و کانتینر را روی دستگاه خود جداگانه بسنجید. همین بررسی را برای کانتینرهای Agent و برنامه انجام دهید.

اجرای خودکار بعد از بوت، پس از روشن شدن دستگاه آغاز می‌شود. روشن شدن دستگاه پس از برگشت برق به تنظیم BIOS یا UEFI سخت‌افزار بستگی دارد.
