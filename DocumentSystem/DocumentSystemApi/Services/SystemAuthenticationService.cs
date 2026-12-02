using DocumentSystemApi.Data;
using DocumentSystemApi.Dtos;
using DocumentSystemApi.Dtos.Auth;
using DocumentSystemApi.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;


namespace DocumentSystemApi.Services
{
    public class SystemAuthenticationService
    {
        private readonly DocumentDbContext _context;
        private readonly IPasswordHasher<User> _passwordHasher;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public SystemAuthenticationService(
            DocumentDbContext context,
            IPasswordHasher<User> passwordHasher,
            IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _httpContextAccessor = httpContextAccessor;
        }

        //Register
        public async Task<User?> RegisterAsync(RegisterDto dto)
        {
            string email = dto.Email.Trim().ToLower();
            string fullName = dto.FullName.Trim();

            if (string.IsNullOrWhiteSpace(fullName))
            {
                throw new ArgumentException(
                    "Full name is required.");
            }

            bool emailExists = await _context.Users
                .AnyAsync(u => u.Email == email);

            if (emailExists)
            {
                return null;
            }

            var user = new User
            {
                Id = Guid.NewGuid(),
                FullName = fullName,
                Email = email,
                CreatedAt = DateTimeOffset.UtcNow,
                IsActive = true
            };

            user.PasswordHash = _passwordHasher.HashPassword(
                user,
                dto.Password
            );

            _context.Users.Add(user);

            await _context.SaveChangesAsync();

            return user;
        }

        //Login
        public async Task<User?> LoginAsync(LoginDto dto)
        {
            var httpContext = _httpContextAccessor.HttpContext;

            if (httpContext == null)
            {
                throw new InvalidOperationException(
                    "HTTP context is unavailable.");
            }

            string email = dto.Email.Trim().ToLowerInvariant();

            // Find the user
            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Email == email);

            // Check if user exists and is active
            if (user == null || !user.IsActive)
            {
                return null;
            }

            // Verify password
            var result = _passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                dto.Password
            );

            // Reject incorrect passwords
            if (result == PasswordVerificationResult.Failed)
            {
                return null;
            }

            // Create identity claims
            var claims = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    user.Id.ToString()
                ),

                new Claim(
                    ClaimTypes.Name,
                    user.FullName
                ),

                new Claim(
                    ClaimTypes.Email,
                    user.Email
                )
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme
            );

            var principal = new ClaimsPrincipal(identity);

            // Create the authentication cookie
            await httpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = false
                }
            );

            return user;
        }

        //Get current user
        public CurrentUserDto? GetCurrentUser()
        {
            var httpContext = _httpContextAccessor.HttpContext;

            if (httpContext == null)
            {
                throw new InvalidOperationException(
                    "HTTP context is unavailable.");
            }

            var user = httpContext.User;

            var userId = user.FindFirstValue(
                ClaimTypes.NameIdentifier
            );

            if (userId == null)
            {
                return null;
            }

            return new CurrentUserDto
            {
                UserId = userId,
                FullName = user.Identity?.Name,
                Email = user.FindFirstValue(ClaimTypes.Email)
            };
        }

        //Logout
        public async Task LogoutAsync()
        {
            var httpContext = _httpContextAccessor.HttpContext;

            if (httpContext == null)
            {
                throw new InvalidOperationException(
                    "HTTP context is unavailable.");
            }

            await httpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme
            );
        }
    }
}