using System.Security.Claims;
using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CineCatalog_API.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        public const string AccessTokenCookieName = "__Host-CineCatalog.AccessToken";
        public const string RefreshTokenCookieName = "__Host-CineCatalog.RefreshToken";

        private readonly IAuthService _authService;
        private readonly IValidator<UserRegisterRequest> _registerValidator;
        private readonly IValidator<UserLoginRequest> _loginValidator;
        private readonly IValidator<UserUpdateProfileRequest> _profileValidator;
        private readonly IValidator<ChangePasswordRequest> _changePasswordValidator;

        public AuthController(
            IAuthService authService,
            IValidator<UserRegisterRequest> registerValidator,
            IValidator<UserLoginRequest> loginValidator,
            IValidator<UserUpdateProfileRequest> profileValidator,
            IValidator<ChangePasswordRequest> changePasswordValidator)
        {
            _authService = authService;
            _registerValidator = registerValidator;
            _loginValidator = loginValidator;
            _profileValidator = profileValidator;
            _changePasswordValidator = changePasswordValidator;
        }

        /// <summary>Cadastra um novo usuário no sistema.</summary>
        [HttpPost("register")]
        [AllowAnonymous]
        [EnableRateLimiting("auth-limiter")]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(UserResponse))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Register([FromBody] UserRegisterRequest request)
        {
            var validationResult = await _registerValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return BadRequest(validationResult.ToDictionary());
            }

            var response = await _authService.RegisterAsync(request);
            return CreatedAtAction(nameof(Register), new { id = response.Id }, response);
        }

        /// <summary>Autentica e cria uma sessão em cookies seguros.</summary>
        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting("auth-limiter")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(SessionResponse))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Login([FromBody] UserLoginRequest request)
        {
            var validationResult = await _loginValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return BadRequest(validationResult.ToDictionary());
            }

            var tokens = await _authService.LoginAsync(request);
            WriteSessionCookies(tokens);
            return Ok(ToSessionResponse(tokens));
        }

        /// <summary>Renova a sessão usando o refresh token HttpOnly.</summary>
        [HttpPost("refresh")]
        [AllowAnonymous]
        [EnableRateLimiting("auth-limiter")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(SessionResponse))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        public async Task<IActionResult> Refresh()
        {
            var refreshToken = Request.Cookies[RefreshTokenCookieName] ?? string.Empty;
            var tokens = await _authService.RefreshTokenAsync(refreshToken);
            WriteSessionCookies(tokens);
            return Ok(ToSessionResponse(tokens));
        }

        /// <summary>Revoga a sessão no servidor e remove os cookies de autenticação.</summary>
        [HttpPost("logout")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Logout()
        {
            await _authService.RevokeSessionAsync(Request.Cookies[RefreshTokenCookieName]);
            DeleteSessionCookies();
            SetNoStoreHeaders();
            return NoContent();
        }

        /// <summary>Retorna os dados do usuário autenticado.</summary>
        [HttpGet("me")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserResponse))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetProfile()
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized("Usuário não autenticado ou inválido.");
            }

            return Ok(await _authService.GetProfileAsync(userId));
        }

        /// <summary>Atualiza nome, e-mail e avatar do usuário autenticado.</summary>
        [RequiresScreen("settings")]
        [HttpPut("me")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserResponse))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UpdateProfile([FromBody] UserUpdateProfileRequest request)
        {
            var validationResult = await _profileValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return BadRequest(validationResult.ToDictionary());
            }

            if (!TryGetUserId(out var userId))
            {
                return Unauthorized("Usuário não autenticado ou inválido.");
            }

            // Compatibilidade com clientes antigos sem contornar a permissão da nova tela.
            if (request.ShareFavorites.HasValue && !await HttpContext.RequestServices
                .GetRequiredService<CineCatalog_API.Application.Ports.IScreenAccess>()
                .AllowsAsync(userId,"preferences",HttpContext.RequestAborted)) return Forbid();
            return Ok(await _authService.UpdateProfileAsync(userId, request));
        }

        /// <summary>Altera a senha e encerra a sessão atual.</summary>
        [RequiresScreen("settings")]
        [HttpPut("change-password")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            var validationResult = await _changePasswordValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return BadRequest(validationResult.ToDictionary());
            }

            if (!TryGetUserId(out var userId))
            {
                return Unauthorized("Usuário não autenticado ou inválido.");
            }

            await _authService.ChangePasswordAsync(userId, request);
            DeleteSessionCookies();
            return Ok(new { message = "Senha alterada com sucesso. Faça login novamente." });
        }

        /// <summary>Exclui a conta do usuário autenticado.</summary>
        [HttpDelete("me")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> DeleteAccount()
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized("Usuário não autenticado ou inválido.");
            }

            await _authService.DeleteAccountAsync(userId);
            DeleteSessionCookies();
            return Ok(new { message = "Conta excluída com sucesso." });
        }

        private bool TryGetUserId(out Guid userId)
        {
            var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(value, out userId);
        }

        private void WriteSessionCookies(TokenResponse tokens)
        {
            Response.Cookies.Append(
                AccessTokenCookieName,
                tokens.AccessToken,
                CreateCookieOptions(tokens.AccessTokenExpiresAt));

            Response.Cookies.Append(
                RefreshTokenCookieName,
                tokens.RefreshToken,
                CreateCookieOptions(tokens.RefreshTokenExpiresAt));

            SetNoStoreHeaders();
        }

        private void DeleteSessionCookies()
        {
            var options = CreateCookieOptions(DateTimeOffset.UnixEpoch.UtcDateTime);
            Response.Cookies.Delete(AccessTokenCookieName, options);
            Response.Cookies.Delete(RefreshTokenCookieName, options);
        }

        private static CookieOptions CreateCookieOptions(DateTime expiresAt)
        {
            return new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                Expires = new DateTimeOffset(DateTime.SpecifyKind(expiresAt, DateTimeKind.Utc)),
                IsEssential = true
            };
        }

        private static SessionResponse ToSessionResponse(TokenResponse tokens)
        {
            return new SessionResponse
            {
                AccessTokenExpiresAt = tokens.AccessTokenExpiresAt,
                RefreshTokenExpiresAt = tokens.RefreshTokenExpiresAt
            };
        }

        private void SetNoStoreHeaders()
        {
            Response.Headers.CacheControl = "no-store";
            Response.Headers.Pragma = "no-cache";
        }
    }
}
