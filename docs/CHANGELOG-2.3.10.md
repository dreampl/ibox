# IBOX 2.3.10 — تکمیل نسخهٔ موبایل / Mobile update

شمارهٔ این ساخت با آخرین بسته‌های ویندوز و لینوکس هماهنگ شده است. این متن آمادهٔ استفاده در ریلیز است؛ ریلیز عمومی هنوز منتشر نشده است.

<details open>
<summary>🇮🇷 فارسی</summary>

### 🔌 اتصال، با وضعیت مشخص

- هنگام انتخاب هوشمند، جای شمارنده وضعیت «پیدا کردن بهترین سرور» نمایش داده می‌شود.
- پس از انتخاب سرور، وضعیت به «در حال اتصال» تغییر می‌کند؛ شمارنده فقط پس از اتصال موفق ظاهر می‌شود.
- اتصال دوباره، تعویض سرور، لغو و خطا نیز وضعیت جدا دارند؛ زمان اتصال قبلی جای وضعیت انتظار باقی نمی‌ماند.
- چرخهٔ توقف و شروع سرویس VPN اندروید اصلاح شده تا سرویس قدیمی تونل نشست بعدی را نبندد.

### ✨ دکمه‌ای که وضعیت را نشان می‌دهد

- در Enhanced، هنگام انتظار آیکون روشن‌کردن جای خود را به کره‌ای از ذرات متحرک می‌دهد.
- پس از اتصال موفق، همان ذرات نرم و پیوسته به تیک تبدیل می‌شوند.
- پس از کامل‌شدن تیک، رسم پیوسته متوقف می‌شود؛ خروج از صفحه یا رفتن به پس‌زمینه نیز حرکت اضافی را متوقف می‌کند.
- نسخهٔ بدون انیمیشن، همین نشانه‌ها و وضعیت‌ها را به‌شکل ثابت نمایش می‌دهد.

### 🎨 ظاهر و حرکت هماهنگ‌تر

- جابه‌جایی صفحه‌ها در Enhanced با فید و حرکت افقی کوتاه انجام می‌شود؛ لمس بعدی منتظر پایان حرکت نمی‌ماند.
- تم روشن، متن‌ها، نوار پایین، دراورها و نوار بومی بالای صفحه هماهنگ شده‌اند.
- دسته‌های تنظیمات ارتفاع مناسب لمس دارند؛ ظاهر و زبان در ستاپ، دسته و انتخاب جدا دارند.
- فرم واردکردن لینک طراحی یکدست دارد و دکمه‌هایش با بازشدن صفحه‌کلید پوشانده نمی‌شوند.
- در صفحهٔ کوتاه با فونت بزرگ، یک اسکرول واحد از بریدگی دکمه و اطلاعات جلوگیری می‌کند؛ چیدمان عادی خانه بدون اسکرول می‌ماند.

### ⚡ فشار کمتر روی گوشی

- صفحه‌های اصلی آماده نگه داشته می‌شوند تا تعویض منوها نیاز به ساخت دوباره نداشته باشد.
- حرکت‌های دائمی دکمه و کره پس از پایان واکنش متوقف می‌شوند؛ ساعت خانه در پس‌زمینه به‌روزرسانی نمی‌شود.
- دو خروجی مستقل ارائه می‌شود: بدون انیمیشن برای گوشی‌های ضعیف‌تر و Enhanced برای جلوه‌های متحرک.
- حالت کم‌مصرف از خانه در دسترس است و بروزرسانی خودکار اشتراک‌ها و دانلودهای شناخته‌شدهٔ غیرضروری را در محدودهٔ کنترل برنامه محدود می‌کند.

### 🧭 مدیریت ساده‌تر

- انتخاب کشور در خانه و اولویت اتصال رله‌های همان کشور حفظ شده است؛ نام کشورها با زبان رابط هماهنگ‌ترند.
- مدیریت دستگاه و خانواده با ردیف‌های کوتاه و عملیات لمس، نگه‌داشتن و کشیدن مرتب شده است.
- نام گوشی در نشست‌های جدید از سازنده و مدل خوانده می‌شود.
- تور پیش از صفحهٔ اصلی نمایش داده می‌شود و لینک نامعتبر اجازهٔ عبور به مرحلهٔ موفقیت ندارد.

### 🎵 موزیک، بدون قطع با بستن صفحه

- صفحهٔ موزیک هنگام پخش در پس‌زمینه حفظ می‌شود.
- پس از توقف پخش، اگر صفحه بسته باشد، بعد از یک دقیقه آزاد می‌شود؛ «بستن کامل» بلافاصله آن را می‌بندد.
- مسیر مدیریت مصرف نیز از بازشدن تکراری همان صفحه جلوگیری می‌کند تا یک Back برای بازگشت کافی باشد.

</details>

<details>
<summary>🇬🇧 English</summary>

### 🔌 Clear connection progress

- Smart selection replaces the timer with “Finding the best server”.
- Once a server is selected, the headline changes to “Connecting”; the session timer appears only after a successful connection.
- Reconnection, server switching, cancellation and failure have distinct states. A previous session’s timer no longer replaces progress feedback.
- Android VPN service teardown and startup are coordinated so an old service cannot close the next session’s tunnel.

### ✨ A connection button that reflects progress

- In Enhanced, a moving particle sphere replaces the power icon while waiting.
- On success, those particles assemble smoothly into a check mark.
- Continuous rendering stops once the check is complete. Leaving the page or backgrounding the app also stops unnecessary movement.
- The animation-free edition displays the same states and symbols as still graphics.

### 🎨 More consistent appearance and motion

- Enhanced page changes use a brief fade and horizontal movement without making subsequent taps wait.
- Light-theme text, bottom navigation, drawers and the native status area use matching colors.
- Settings categories have comfortable touch heights. Appearance and language have separate headings and selections in setup.
- Link entry uses a consistent form, with actions kept accessible above the keyboard.
- Short screens with large text use one scroll area to keep the power button and information accessible. The regular Home layout remains scroll-free.

### ⚡ Less unnecessary work

- Main pages remain prepared rather than being reconstructed on each menu change.
- Button and globe effects settle after their response; the Home clock stops updating in the background.
- Separate animation-free and Enhanced editions suit different device capabilities.
- Home provides a data-saving shortcut that pauses automatic subscription refreshes and limits recognized unnecessary downloads within the app’s control.

### 🧭 Simpler management

- Home retains country selection and prioritizes relays for the selected country, with clearer country labels.
- Device and family management uses compact rows with tap, hold and swipe actions.
- New phone sessions use the manufacturer and model as the device name.
- First-run setup appears before Home, and invalid config input cannot advance to the success step.

### 🎵 Music stays with you

- Closing the music page preserves active playback.
- Once playback stops, a hidden page is released after one minute. “Close completely” releases it immediately.
- Usage management prevents duplicate page opens, allowing a single Back action to return.

</details>

## نکات ساخت و انتشار / Packaging notes

- **Display version: 2.3.10** — confirmed from the existing Windows MSI and Linux DEB metadata. Version numbers are chosen by the product owner; future bumps are not automatic.
- **Android version code: 20312** — keeps installation compatible with the previous 20311 test build without requiring data removal. Previously installed 2.3.11 clients may need this APK installed manually: a semantic-version updater does not consider 2.3.10 newer than 2.3.11.
- The temporary Telegram login tunnel remains disabled until its server endpoint is deployed and verified. It is not advertised as active in this build.
- The server-upload bundle rebuilds Windows, IBAR and Linux from the current source and includes signed Android APKs for ARM64, ARM32 and x86_64, in animation-free and Enhanced editions. The signed feed lists every installer with its size and SHA-256.
