using System.Security.Claims;
using System.Security.Cryptography;
using CarTransport.Web.Data;
using CarTransport.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CarTransport.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountController(
    CarTransportDbContext database, IPasswordHasher<CustomerAccount> passwordHasher,
    IDataProtectionProvider dataProtection) : Controller
{
    [HttpGet]
    public IActionResult Register(string? returnUrl) =>
        User.IsInRole(PortalAuthentication.CustomerRole)
            ? RedirectToAction("Index", "Bookings")
            : View(new RegisterCustomerInput { ReturnUrl = returnUrl });

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("customer-account")]
    public async Task<IActionResult> Register(RegisterCustomerInput input, CancellationToken cancellationToken)
    {
        if (User.IsInRole(PortalAuthentication.CustomerRole))
        {
            return RedirectToAction("Index", "Bookings");
        }
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        var email = input.Email.Trim();
        var account = new CustomerAccount
        {
            NormalizedEmail = email.ToUpperInvariant(),
            ProtectedNrc = dataProtection.CreateProtector("CarTransport.CustomerNrc.v1").Protect(input.Nrc.Trim()),
            Address = input.Address.Trim(),
            Customer = new Customer { FullName = input.FullName.Trim(), Phone = input.Phone.Trim(), Email = email }
        };
        account.PasswordHash = passwordHasher.HashPassword(account, input.Password);
        database.CustomerAccounts.Add(account);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(input.Email), "An account already exists for this email. Sign in to continue.");
            return View(input);
        }

        return await SignInCustomerAsync(account, input.ReturnUrl, cancellationToken);
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl) =>
        User.IsInRole(PortalAuthentication.CustomerRole)
            ? RedirectToAction("Index", "Bookings")
            : View(new CustomerLoginInput { ReturnUrl = returnUrl });

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("customer-account")]
    public async Task<IActionResult> Login(CustomerLoginInput input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        var email = input.Email.Trim().ToUpperInvariant();
        var account = await database.CustomerAccounts.Include(row => row.Customer)
            .SingleOrDefaultAsync(row => row.NormalizedEmail == email, cancellationToken);
        if (account is not null)
        {
            var result = passwordHasher.VerifyHashedPassword(account, account.PasswordHash, input.Password);
            if (result != PasswordVerificationResult.Failed)
            {
                if (result == PasswordVerificationResult.SuccessRehashNeeded)
                {
                    account.PasswordHash = passwordHasher.HashPassword(account, input.Password);
                    await database.SaveChangesAsync(cancellationToken);
                }
                return await SignInCustomerAsync(account, input.ReturnUrl, cancellationToken);
            }
        }

        ModelState.AddModelError(string.Empty, "The email or password is incorrect.");
        return View(input);
    }

    [Authorize(Roles = PortalAuthentication.CustomerRole), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(PortalAuthentication.CustomerScheme);
        return RedirectToAction("Index", "Home");
    }

    private async Task<IActionResult> SignInCustomerAsync(CustomerAccount account, string? returnUrl,
        CancellationToken cancellationToken)
    {
        if (ReadGuestAccess() is Guid guestId)
        {
            // Only move a guest booking that this browser already controlled and that matches the new account.
            await database.Bookings.Where(row => row.CustomerAccessId == guestId
                    && (row.Customer.Email != null && row.Customer.Email.ToUpper() == account.NormalizedEmail
                        || row.Customer.Email == null && row.Customer.Phone == account.Customer.Phone))
                .ExecuteUpdateAsync(update => update
                    .SetProperty(row => row.CustomerId, account.CustomerId)
                    .SetProperty(row => row.CustomerAccessId, (Guid?)null), cancellationToken);
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, account.CustomerId.ToString()),
             new Claim(ClaimTypes.Name, account.Customer.FullName),
             new Claim(ClaimTypes.Role, PortalAuthentication.CustomerRole)],
            PortalAuthentication.CustomerScheme);
        await HttpContext.SignInAsync(PortalAuthentication.CustomerScheme, new ClaimsPrincipal(identity));

        return Url.IsLocalUrl(returnUrl) && !PortalAuthentication.IsStaffPath(returnUrl!.TrimStart('~'))
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Bookings");
    }

    private Guid? ReadGuestAccess()
    {
        if (!Request.Cookies.TryGetValue("CarTransport.Customer", out var cookie))
        {
            return null;
        }

        try
        {
            var value = dataProtection.CreateProtector("CarTransport.CustomerBookingAccess").Unprotect(cookie);
            return Guid.TryParse(value, out var id) ? id : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
