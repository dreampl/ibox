# راهنمای ترمینال IBOX در لینوکس — 2.3.8

## نصب و شروع

بستهٔ DEB برای لینوکس x64 دبیان/اوبونتو است. از پوشهٔ دانلود اجرا کنید:

```bash
sudo apt install ./ibox_2.3.8_amd64.deb
jackivpn gui
```

برای نسخهٔ پرتابل، فایل را در پوشهٔ دلخواه باز کنید؛ مسیر نمونه:

```bash
mkdir -p "$HOME/Apps/ibox-2.3.8"
tar -xzf ibox-2.3.8-linux-x64.tar.gz -C "$HOME/Apps/ibox-2.3.8"
"$HOME/Apps/ibox-2.3.8/opt/jackivpn/jackivpn" gui
```

در پرتابل، به جای `jackivpn` در مثال‌های بعد مسیر کامل فایل بالا را بگذارید. برای کنترل برنامه، شل را با همان کاربری باز کنید که IBOX را اجرا کرده؛ از `sudo jackivpn ctl` استفاده نکنید.

## محیط تعاملی با لوگو و انیمیشن

```bash
jackivpn shell
```

لوگوی بزرگ IBOX، اعلان آبی فرمان و نشانگر متحرک انتظار نمایش داده می‌شوند. نشانگر فقط انتظار پاسخ را نشان می‌دهد و درصد پیشرفت ساختگی ندارد. در سیستم بدون محیط گرافیکی، اجرای `jackivpn` بدون آرگومان از یک ترمینال تعاملی همین محیط را باز می‌کند. برای کنترل زنده، برنامه باید در حال اجرا باشد.

```text
ibox › status
ibox › servers NL
ibox › connect "Netherlands premium"
ibox › disconnect
ibox › help
ibox › exit
```

در خود محیط، پیشوند `jackivpn ctl` را ننویسید. `exit`، `quit` و Ctrl+D شل را می‌بندند؛ اتصال تحت مدیریت برنامه برقرار می‌ماند. `clear` در حالت رنگی صفحه را پاک می‌کند. Ctrl+C فرآیند شل را متوقف می‌کند و جایگزین فرمان `disconnect` نیست.

```bash
jackivpn shell --no-animation
jackivpn shell --no-animation --no-color
IBOX_NO_ANIMATION=1 jackivpn shell
NO_COLOR=1 jackivpn shell
```

`--no-color` رنگ را حذف می‌کند؛ برای حذف حرکت هم `--no-animation` را بدهید. هنگام هدایت ورودی/خروجی، لوگو، اعلان و انیمیشن خودکار حذف می‌شوند. هیچ تاریخچهٔ فرمانی روی دیسک ذخیره نمی‌شود. این محیط مفسر Bash نیست: متغیرها، `$(...)`، پایپ، wildcard و فرمان‌های سیستم را اجرا نمی‌کند. نام دارای فاصله و لینک کانفیگ را داخل کوتیشن بگذارید؛ کوتیشن‌ها باید در یک خط بسته شوند.

## فعال‌کردن کنترل برنامه

در برنامه به **Settings → General → AI agents** بروید:

1. **Allow agent control** را روشن کنید؛ اکنون فرمان‌های خواندن مجازند.
2. برای اتصال، تغییر DNS، واردکردن کانفیگ یا مدیریت اشتراک، **Allow changes** را هم روشن کنید.
3. همان حساب کاربری لینوکس باید برنامه و ترمینال را اجرا کند.

این کنترل محلی است و پورت مدیریت شبکه باز نمی‌کند. شمارهٔ سرورها در فرمان مستقل `list` با شناسهٔ فرمان `ctl servers` یکسان نیست؛ برای کنترل زنده از شناسه یا نام سرور استفاده کنید.

## فرمان‌های کنترل زنده

هر ردیف هم در محیط تعاملی و هم بعد از `jackivpn ctl` قابل اجراست. `--json` پاسخ موفق را به صورت JSON می‌دهد.

| فرمان | کارکرد |
| --- | --- |
| `status` | وضعیت اتصال، سرور و تأخیر |
| `overview` | وضعیت کامل‌تر شامل مصرف امروز، شبکه و VPN شرکتی؛ خروجی JSON |
| `servers` | سرورها همراه شناسه، پروتکل و وضعیت |
| `servers NL` | فیلتر نام سرورها |
| `connect --smart` | انتخاب هوشمند و اتصال |
| `connect "NAME OR ID"` | اتصال یا تعویض به سرور موردنظر |
| `connect` | اتصال با انتخاب فعلی برنامه |
| `disconnect` یا `cancel` | قطع اتصال یا لغو تلاش اتصال |
| `mode tun` / `mode proxy` | حالت اتصال بعدی؛ اتصال فعلی خودکار عوض نمی‌شود |
| `traffic normal` | حالت عادی؛ سیاست‌های خودکار برنامه همچنان ممکن است اعمال شوند |
| `traffic eco` / `traffic gaming` / `traffic streaming` / `traffic work` | انتخاب سیاست ترافیک |
| `dualvpn on` / `dualvpn off` | روشن/خاموش‌کردن VPN شرکتی که قبلاً در Routing تنظیم شده |
| `subscriptions` | شناسه، نام، تعداد سرورها و زمان به‌روزرسانی اشتراک‌ها |
| `subscription add "URL" "NAME"` | افزودن و دریافت اشتراک؛ نام اختیاری است |
| `subscription refresh "ID"` | دریافت مجدد همان اشتراک |
| `subscription remove "ID" --yes` | حذف اشتراک و سرورهایش؛ حذف نیاز به `--yes` دارد |
| `import "CONFIG-LINK"` | واردکردن لینک کانفیگ؛ خروجی تعداد واردشده و ردشده |
| `rules` | قوانین مسیریابی به ترتیب اجرا؛ اولین تطابق برنده است |
| `rule add ...` | افزودن قانون طبق مثال پایین |
| `rule remove "ID"` | حذف قانون با شناسهٔ نمایش‌داده‌شده در `rules` |
| `dns` | تنظیم و DNS در حال استفاده |
| `dns smart` / `dns system` | انتخاب هوشمند یا DNS شبکه |
| `dns manual "ADDRESS"` | DNS دستی |
| `dns manual "ADDRESS" --doh "HOST"` | DNS دستی با میزبان DoH |
| `speedtest` | تست دانلود، آپلود و پینگ از مسیر VPN |
| `help` | مرجع داخلی فرمان‌ها |

پشتیبانی مدیریت اشتراک و import در این نسخه برای لینوکس اضافه شده است. خروجی فهرست اشتراک‌ها شامل لینک محرمانه یا رمز کانفیگ نیست. واردکردن فایل بزرگ را با فرمان مستقل `import` انجام دهید؛ کانال کنترل برای پیام‌های کمتر از 64 کیلوبایت است. پس از تغییر فهرست‌ها از شل، در صورت نیاز صفحهٔ مربوط در برنامه را دوباره باز کنید.

### مثال‌های کاربردی

```bash
jackivpn ctl status
jackivpn ctl connect --smart
jackivpn ctl servers NL --json
jackivpn ctl subscriptions --json
jackivpn ctl subscription add 'https://provider.example/sub/YOUR_TOKEN' 'My subscription'
jackivpn ctl subscription refresh 'SUBSCRIPTION_ID'
jackivpn ctl import 'vless://YOUR_CONFIG_LINK'
jackivpn ctl mode tun
jackivpn ctl disconnect
jackivpn ctl connect --smart
jackivpn ctl rule add 'Claude via VPN' proxy --domain claude.ai,anthropic.com
jackivpn ctl rule add 'Iran direct' direct --domain example.ir
jackivpn ctl rule add 'Block host' block --domain unwanted.example
jackivpn ctl rule add 'Local subnet' direct --ip 192.168.0.0/16
jackivpn ctl dns system
jackivpn ctl traffic gaming
jackivpn ctl disconnect
```

`rule add` نام و عمل `direct|proxy|block` و حداقل یکی از `--domain`، `--ip` یا `--app` می‌خواهد. مقادیر متعدد را با ویرگول جدا کنید. اثر تطبیق برنامه در لینوکس به حالت اتصال و پشتیبانی هسته وابسته است؛ قوانین دامنه و IP مستقل از نام پردازه‌اند. جایگاه قوانین قبلی و قانون نهایی بر نتیجه اثر دارند؛ نمونه‌ها تضمین دورزدن قوانین قبلی نیستند.

برای اسکریپت‌ها خروجی تک‌فرمان روشن‌تر است:

```bash
jackivpn ctl status --json > ibox-status.json
if jackivpn ctl connect --smart; then
    echo 'Connected'
else
    echo 'Connection failed' >&2
fi
```

کدهای خروج فرمان‌های `ctl`: `0` موفق، `1` خطای برنامه/مجوز/عملیات، `2` دستور نامعتبر، `3` برنامه در دسترس نیست یا کانال خاموش است. پیام خطا در stderr است. محیط تعاملی کد آخرین فرمان را هنگام خروج برمی‌گرداند. `--json` شکل خطاها را تغییر نمی‌دهد؛ در خطا ابتدا کد خروج و stderr را بررسی کنید.

## فرمان‌های مستقل؛ بدون پنجره

این فرمان‌ها سرویس و دادهٔ محلی خودشان را باز می‌کنند. برای تغییر داده، ابتدا برنامهٔ گرافیکی را ببندید و چند نمونهٔ مستقل را هم‌زمان اجرا نکنید. برای استفاده هم‌زمان با پنجره، فرمان‌های `ctl` بالا مناسب‌اند.

```bash
jackivpn add 'https://provider.example/sub/YOUR_TOKEN' 'My subscription'
jackivpn import '/home/USER/Downloads/configs.txt'
jackivpn import 'vless://YOUR_CONFIG_LINK'
jackivpn update
jackivpn list
jackivpn connect 1
jackivpn connect --tun
jackivpn connect 1 --no-desktop-proxy
```

`update` اشتراک‌ها را تازه می‌کند؛ برنامه را ارتقا نمی‌دهد. `list` شمارهٔ سرورها را نشان می‌دهد. `connect` بدون شماره انتخاب هوشمند است؛ تا وقتی این فرآیند باز است اتصال حفظ می‌شود و Ctrl+C آن را قطع می‌کند. حالت پیش‌فرض پراکسی محلی `127.0.0.1:10808` و تنظیم پراکسی GNOME است؛ `--no-desktop-proxy` تغییر تنظیمات GNOME را حذف می‌کند. TUN به مجوز شبکهٔ بسته/احراز مجوز سیستم نیاز دارد. شمارهٔ `remove-subscription N` از ترتیب اشتراک‌هاست، نه شمارهٔ سرور؛ برای حذف دقیق، روش شناسه‌محور `ctl subscription remove ID --yes` را به کار ببرید.

## آپدیت، تلگرام و ابزارهای هوش مصنوعی

دریافت و نصب آپدیت برنامه و ورود تلگرام از رابط برنامه انجام می‌شوند؛ فرمان ورود تلگرام یا نصب خودکار آپدیت در شل این نسخه وجود ندارد. پنل آپدیت ابتدا مخزن برنامه و در دسترس نبودن آن مسیر GitHub را بررسی می‌کند؛ فایل DEB یا پرتابل بر اساس نسخهٔ در حال اجرا انتخاب می‌شود. دریافت فایل با بستن پنل متوقف نمی‌شود؛ نصب DEB مجوز سیستم می‌خواهد.

برای MCP، بیرون از محیط تعاملی اجرا کنید:

```bash
jackivpn mcp
# یا
jackivpn ctl mcp
```

MCP از stdin/stdout استفاده می‌کند؛ لوگو و انیمیشن وارد این جریان نمی‌شوند. نام فرمان در تنظیمات ابزار: `jackivpn` و آرگومان: `mcp`. فرمان‌های `jackivpn ctl hook claude` و `jackivpn ctl hook codex` ورودی مخصوص اتصال ابزار به ناچ را می‌خوانند؛ در خود محیط تعاملی قابل اجرا نیستند.

## خطایابی و محل داده‌ها

- «not running / agent control is off»: پنجره را باز کنید، کلید کنترل را روشن کنید و یکسان‌بودن حساب کاربری را بررسی کنید.
- «read only»: گزینهٔ **Allow changes** خاموش است.
- «Unknown traffic mode»: فقط `normal`, `eco`, `gaming`, `streaming`, `work` معتبرند.
- خطای اشتراک: لینک را در پنل اشتراک بررسی کنید؛ شناسه را از `subscriptions` بخوانید.
- برای اطلاعات بیشتر `jackivpn --help` و `jackivpn ctl help` را اجرا کنید.
- داده‌ها: `~/.local/share/jackivpn/`؛ لاگ‌ها در زیرپوشهٔ `logs` هستند. پیش از دستکاری یا جابه‌جایی این پوشه، برنامه و اتصال مستقل را ببندید. فایل‌های این پوشه حاوی دادهٔ خصوصی‌اند.

این نسخه رابط فرمانی برای اتصال، کتابخانهٔ اشتراک‌ها، واردکردن کانفیگ، قوانین، DNS و سیاست ترافیک دارد. مدیریت خانواده، دستگاه‌های دور، بلوتوث، حساب تلگرام و تمام تنظیمات ظاهری همچنان از رابط برنامه انجام می‌شوند.
