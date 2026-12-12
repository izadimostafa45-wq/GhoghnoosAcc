# اتصال مستقیم ChatGPT به حسابداری ققنوس

این اتصال مستقل از «دستیار صوتی داخل صفحه فاکتورها» است. بعد از پیکربندی سرور و واردکردن OpenAPI در بخش Actions یک GPT موجود و قابل‌ویرایش، ChatGPT می‌تواند در گفت‌وگوی متنی از API همین سایت برای جست‌وجوی طرف حساب/کالا و ساخت پیش‌نویس استفاده کند. این روش فعلاً مسیر فرمان صوتی در Voice Mode نیست.

## مرز ایمنی

- این API فقط داده‌های شرکت متصل‌شده را می‌بیند.
- فقط پیش‌نویس فاکتور فروش/خرید ایجاد می‌کند؛ ثبت نهایی، پرداخت، ابطال، حذف و ویرایش فاکتور موجود در API نیست.
- کلید API فقط روی سرور و در تنظیمات Action نگهداری می‌شود؛ هرگز آن را در مخزن Git یا فایل OpenAPI قرار ندهید.
- از HTTPS استفاده کنید و برای هر شرکت کلید مجزا تعریف کنید.
- پس از تغییر/نشت کلید، آن را فوراً بچرخانید.
- در نسخه فعلی، کلید به یک TenantId مشخص محدود می‌شود؛ کلاینت API نمی‌تواند با ارسال شناسه شرکت دیگری، مرز شرکت را عوض کند.

## پیکربندی روی هاست

در تنظیمات Environment Variables برنامه در Plesk، این متغیرها را تنظیم کنید (برای هر شرکت، index جداگانه مثل 0 و 1):

- `AssistantApi__Clients__0__Name` = `ChatGPT-main`
- `AssistantApi__Clients__0__Key` = یک راز تصادفی بلند، حداقل ۳۲ نویسه
- `AssistantApi__Clients__0__TenantId` = شناسه GUID شرکت در جدول Tenants

برای ساخت کلید تصادفی روی PowerShell:

```powershell
$bytes = New-Object byte[] 48
[System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
$key = [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+','-').Replace('/','_')
$key
```

کلید را در Plesk و در تنظیمات Authentication بخش GPT Action وارد کنید. آن را در پیام چت نفرستید و در Git commit نکنید.

## API

- `GET /api/assistant/context` — نام شرکت متصل و قواعد فاکتور
- `GET /api/assistant/parties?query=...` — جست‌وجوی مشتری/تأمین‌کننده فعال
- `GET /api/assistant/items?query=...&kind=Sales` — جست‌وجوی کالا/خدمت و قیمت ثبت‌شده
- `POST /api/assistant/invoices/drafts` — ساخت پیش‌نویس فقط

## OpenAPI

فایل `docs/chatgpt-accounting-bridge.openapi.json` را در سازنده GPT سفارشی، بخش Actions، وارد کنید و مقدار `servers[0].url` را با دامنه واقعی سایت جایگزین کنید. Authentication را روی API Key، مکان Header و نام `X-Ghoghnoos-Assistant-Key` بگذارید.

محدودیت مهم محصول: طبق مستندات فعلی ChatGPT، Custom GPT Actions در Voice Mode اجرا نمی‌شوند. بنابراین این API و OpenAPI برای اجرای Action در گفت‌وگوی متنی مناسب‌اند، اما به‌تنهایی فرمان صوتی در Voice Mode اپ ChatGPT را فعال نمی‌کنند. همچنین ساخت GPT جدید در حساب‌های شخصی فعلاً در دسترس نیست. برای فرمان صوتی واقعی، مسیر قابل‌اتکاتر این است که رابط صوتی داخل خود سایت ققنوس، متن گفتار را به دستیار هوش مصنوعی سرور بفرستد و پس از تأیید کاربر پیش‌نویس بسازد.

## انتشار

این تغییر در شاخه `feature/chatgpt-accounting-bridge` نگهداری می‌شود تا قبل از ادغام و انتشار روی هاست، دامنه واقعی، شناسه شرکت و کلید محرمانه تنظیم شوند. پس از ادغام باید برنامه .NET در Plesk بازنشر/راه‌اندازی مجدد شود.
