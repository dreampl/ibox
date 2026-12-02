# Claude protection · 2.3.9

This optional setting blocks supported Claude processes while IBOX is disconnected. It starts disabled. Its status appears in settings; Android also shows it on the home screen. A permission error or unsupported environment is reported as unconfirmed protection.

| Platform | Coverage | Requirements and limits |
| --- | --- | --- |
| Android | The installed `com.anthropic.claude` app | Android VPN permission and IBOX's VPN service must remain active. Other apps remain outside the per-app blocking tunnel. This does not cover Claude Code running inside Termux or other shared-runtime applications. |
| Windows | Executables discovered in supported Claude-owned installation directories | Requires the updated IBOX service and an enabled Windows Firewall profile. External shared Node/npm executables outside those directories are not covered. Rules apply to the PC; they are not a general browser-site filter. |
| Linux | Native Claude processes attached to IBOX's per-user AppArmor profile and children that inherit it | Requires the root-owned installation, AppArmor enabled in the kernel and authorization through the helper. Restart previously unconfined processes. Use `jackivpn claude` for the confined CLI launcher. An unsupported kernel is reported without claiming protection. |

Verified connection state releases the block; disconnect and backend teardown request blocking first. Permission revocation, force-stopping IBOX or stopping/removing the platform enforcement mechanism can defeat protection. Do not treat the setting as a guarantee for every Claude-related runtime.

## فارسی

گزینهٔ محافظت Claude به‌صورت پیش‌فرض خاموش است. با روشن‌کردن آن، هنگام قطع VPN دسترسی شبکهٔ برنامه‌های تحت پوشش بسته می‌شود. وضعیت اجرای محافظت در تنظیمات نمایش داده می‌شود؛ در اندروید صفحهٔ اصلی هم وضعیت را نشان می‌دهد.

- **اندروید:** برنامهٔ رسمی Claude؛ مجوز VPN و فعال‌ماندن سرویس IBOX لازم است. Claude Code داخل Termux تحت پوشش این گزینه نیست.
- **ویندوز:** فایل‌های اجرایی داخل مسیرهای پشتیبانی‌شدهٔ نصب Claude؛ سرویس به‌روز IBOX و Windows Firewall فعال لازم است. اجرای Claude Code با Node/npm مشترک خارج از این مسیرها تحت پوشش نیست.
- **لینوکس:** پردازش‌هایی که زیر پروفایل AppArmor برنامه اجرا شده‌اند و فرزندان آن‌ها؛ نصب اصلی با مالکیت root و کرنل دارای AppArmor لازم است. پردازش‌های قدیمیِ بدون پروفایل باید دوباره اجرا شوند. برای CLI از `jackivpn claude` استفاده کنید.

اگر مجوز یا قابلیت موردنیاز فراهم نباشد، برنامه وضعیت محافظت را تأییدشده نشان نمی‌دهد. لغو مجوز، توقف اجباری برنامه یا غیرفعال‌کردن سازوکار محافظت سیستم‌عامل می‌تواند محافظت را متوقف کند.

## Device admission

IBOX requests fresh authorization before using official or device-limited subscriptions. A provider refusal or unavailable authorization endpoint prevents connecting from cached profiles.

The relay panel's inspected device-limit implementation currently uses IP-based observation and supports watch/enforce modes. Clients behind one public address cannot be distinguished reliably by counting IPs, and transport/relay coverage varies. Exact device counts require server-issued per-device credentials and atomic session admission. This work does not change or deploy the server's enforcement mode.
