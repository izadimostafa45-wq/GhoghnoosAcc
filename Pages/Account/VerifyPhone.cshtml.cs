using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using GhoghnoosAcc.Models;
using GhoghnoosAcc.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Caching.Memory;

namespace GhoghnoosAcc.Pages.Account;

[Authorize]
public sealed class VerifyPhoneModel(
    UserManager<ApplicationUser> userManager,
    IMemoryCache cache,
    IIpPanelSmsService sms) : PageModel
{
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SendCooldown = TimeSpan.FromSeconds(60);
    private const int MaxAttempts = 5;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? CurrentPhone { get; private set; }
    public bool IsPhoneConfirmed { get; private set; }

    public sealed class InputModel
    {
        [Required]
        [RegularExpression(@"^\+989\d{9}$", ErrorMessage = "شماره را با قالب +989xxxxxxxxx وارد کنید.")]
        public string PhoneNumber { get; set; } = "";

        [StringLength(6, MinimumLength = 6, ErrorMessage = "کد تأیید باید ۶ رقم باشد.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "کد تأیید باید فقط شامل ۶ رقم باشد.")]
        public string? Code { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        CurrentPhone = user.PhoneNumber;
        IsPhoneConfirmed = user.PhoneNumberConfirmed;
        Input.PhoneNumber = user.PhoneNumber ?? "";
        return Page();
    }

    public async Task<IActionResult> OnPostSendAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        Input.PhoneNumber = Input.PhoneNumber.Trim();
        if (!new RegularExpressionAttribute(@"^\+989\d{9}$").IsValid(Input.PhoneNumber))
        {
            ModelState.AddModelError("Input.PhoneNumber", "شماره را با قالب +989xxxxxxxxx وارد کنید.");
            await LoadStatusAsync(user);
            return Page();
        }

        var cooldownKey = $"sms-phone-verify-cooldown:{user.Id}";
        if (cache.TryGetValue(cooldownKey, out _))
        {
            ModelState.AddModelError(string.Empty, "برای ارسال کد جدید، حداقل ۶۰ ثانیه صبر کنید.");
            await LoadStatusAsync(user);
            return Page();
        }

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var challenge = new OtpChallenge
        {
            PhoneNumber = Input.PhoneNumber,
            CodeHash = HashCode(code),
            Attempts = 0
        };

        cache.Set(cooldownKey, true, SendCooldown);
        cache.Set($"sms-phone-verify:{user.Id}", challenge, CodeLifetime);

        var result = await sms.SendAsync(
            Input.PhoneNumber,
            $"کد تأیید شماره موبایل شما در سامانه ققنوس: {code} - اعتبار: ۵ دقیقه",
            HttpContext.RequestAborted);

        if (!result.Success)
        {
            cache.Remove($"sms-phone-verify:{user.Id}");
            ModelState.AddModelError(string.Empty, result.Message);
        }
        else
        {
            TempData["StatusMessage"] = "کد تأیید ارسال شد؛ تا ۵ دقیقه فرصت دارید آن را وارد کنید.";
        }

        await LoadStatusAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostVerifyAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        Input.PhoneNumber = Input.PhoneNumber.Trim();
        var key = $"sms-phone-verify:{user.Id}";
        if (!cache.TryGetValue(key, out OtpChallenge? challenge) || challenge is null)
        {
            ModelState.AddModelError(string.Empty, "کد تأیید منقضی شده یا وجود ندارد؛ کد جدید درخواست کنید.");
            await LoadStatusAsync(user);
            return Page();
        }

        if (!string.Equals(challenge.PhoneNumber, Input.PhoneNumber, StringComparison.Ordinal))
        {
            ModelState.AddModelError(string.Empty, "شماره موبایل با شماره‌ای که کد برای آن ارسال شده مطابقت ندارد.");
            await LoadStatusAsync(user);
            return Page();
        }

        if (challenge.Attempts >= MaxAttempts)
        {
            cache.Remove(key);
            ModelState.AddModelError(string.Empty, "تعداد تلاش‌های مجاز تمام شده است؛ کد جدید درخواست کنید.");
            await LoadStatusAsync(user);
            return Page();
        }

        challenge.Attempts++;
        if (string.IsNullOrWhiteSpace(Input.Code) ||
            !CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(challenge.CodeHash),
                Convert.FromHexString(HashCode(Input.Code.Trim()))))
        {
            if (challenge.Attempts >= MaxAttempts) cache.Remove(key);
            else cache.Set(key, challenge, CodeLifetime);
            ModelState.AddModelError("Input.Code", "کد تأیید صحیح نیست.");
            await LoadStatusAsync(user);
            return Page();
        }

        user.PhoneNumber = challenge.PhoneNumber;
        user.PhoneNumberConfirmed = true;
        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "ذخیره شماره تأییدشده انجام نشد. دوباره تلاش کنید.");
            await LoadStatusAsync(user);
            return Page();
        }

        cache.Remove(key);
        cache.Remove($"sms-phone-verify-cooldown:{user.Id}");
        TempData["StatusMessage"] = "شماره موبایل با موفقیت تأیید شد.";
        return RedirectToPage();
    }

    private async Task LoadStatusAsync(ApplicationUser user)
    {
        CurrentPhone = user.PhoneNumber;
        IsPhoneConfirmed = user.PhoneNumberConfirmed;
        if (string.IsNullOrWhiteSpace(Input.PhoneNumber))
            Input.PhoneNumber = user.PhoneNumber ?? "";
        await Task.CompletedTask;
    }

    private static string HashCode(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    private sealed class OtpChallenge
    {
        public required string PhoneNumber { get; init; }
        public required string CodeHash { get; init; }
        public int Attempts { get; set; }
    }
}
