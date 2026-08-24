using System.Reflection;
using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Controllers;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Moq;
using Xunit;

namespace CineCatalog.Tests.Controllers
{
    public class AuthControllerSecurityTests
    {
        private readonly Mock<IAuthService> _authService = new();
        private readonly Mock<IValidator<UserRegisterRequest>> _registerValidator = ValidValidator<UserRegisterRequest>();
        private readonly Mock<IValidator<UserLoginRequest>> _loginValidator = ValidValidator<UserLoginRequest>();
        private readonly Mock<IValidator<UserUpdateProfileRequest>> _profileValidator = ValidValidator<UserUpdateProfileRequest>();
        private readonly Mock<IValidator<ChangePasswordRequest>> _passwordValidator = ValidValidator<ChangePasswordRequest>();

        [Fact]
        public async Task Login_ShouldSetHardenedHttpOnlyCookies_WithoutReturningTokens()
        {
            var now = DateTime.UtcNow;
            _authService.Setup(service => service.LoginAsync(It.IsAny<UserLoginRequest>()))
                .ReturnsAsync(new TokenResponse
                {
                    AccessToken = "secret-access-token",
                    RefreshToken = "secret-refresh-token",
                    AccessTokenExpiresAt = now.AddMinutes(15),
                    RefreshTokenExpiresAt = now.AddDays(7)
                });
            var controller = CreateController();

            var result = await controller.Login(new UserLoginRequest
            {
                Email = "user@example.com",
                Password = "Password123!"
            });

            var cookies = controller.Response.Headers["Set-Cookie"].ToArray();
            cookies.Should().HaveCount(2);
            cookies.Should().OnlyContain(cookie =>
                cookie!.Contains("path=/", StringComparison.OrdinalIgnoreCase)
                && cookie.Contains("secure", StringComparison.OrdinalIgnoreCase)
                && cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase)
                && cookie.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase));
            cookies.Should().Contain(cookie => cookie!.StartsWith(AuthController.AccessTokenCookieName + "="));
            cookies.Should().Contain(cookie => cookie!.StartsWith(AuthController.RefreshTokenCookieName + "="));

            var body = result.Should().BeOfType<OkObjectResult>().Subject.Value;
            body.Should().BeOfType<SessionResponse>();
            body!.GetType().GetProperty("AccessToken").Should().BeNull();
            body.GetType().GetProperty("RefreshToken").Should().BeNull();
            controller.Response.Headers.CacheControl.ToString().Should().Be("no-store");
        }

        [Fact]
        public async Task Logout_ShouldRevokeRefreshTokenAndExpireBothCookies()
        {
            var controller = CreateController();
            controller.Request.Headers.Cookie = $"{AuthController.RefreshTokenCookieName}=raw-refresh-token";

            var result = await controller.Logout();

            result.Should().BeOfType<NoContentResult>();
            _authService.Verify(service => service.RevokeSessionAsync("raw-refresh-token"), Times.Once);
            var cookies = controller.Response.Headers["Set-Cookie"].ToArray();
            cookies.Should().HaveCount(2);
            cookies.Should().OnlyContain(cookie =>
                cookie!.Contains("expires=", StringComparison.OrdinalIgnoreCase)
                && cookie.Contains("secure", StringComparison.OrdinalIgnoreCase)
                && cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase)
                && cookie.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void EveryControllerEndpoint_ShouldBeProtectedUnlessExplicitlyPublic()
        {
            var publicActions = new HashSet<string>
            {
                $"{nameof(AuthController)}.{nameof(AuthController.Register)}",
                $"{nameof(AuthController)}.{nameof(AuthController.Login)}",
                $"{nameof(AuthController)}.{nameof(AuthController.Refresh)}",
                $"{nameof(AuthController)}.{nameof(AuthController.Logout)}",
                $"{nameof(MoviesController)}.{nameof(MoviesController.Get)}",
                $"{nameof(MoviesController)}.{nameof(MoviesController.GetTrending)}",
                $"{nameof(MoviesController)}.{nameof(MoviesController.GetById)}",
                $"{nameof(MoviesController)}.{nameof(MoviesController.GetStreamingPlatforms)}",
                $"{nameof(MoviesController)}.{nameof(MoviesController.GetReviews)}",
                $"{nameof(GenresController)}.{nameof(GenresController.GetAll)}",
                $"{nameof(GenresController)}.{nameof(GenresController.GetById)}"
            };

            var controllerTypes = new[]
            {
                typeof(AuthController),
                typeof(FavoritesController),
                typeof(MoviesController),
                typeof(GenresController)
            };

            foreach (var controllerType in controllerTypes)
            {
                var controllerIsProtected = controllerType.GetCustomAttribute<AuthorizeAttribute>() != null;
                foreach (var action in controllerType.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                             .Where(method => method.GetCustomAttribute<HttpMethodAttribute>() != null))
                {
                    var actionName = $"{controllerType.Name}.{action.Name}";
                    var allowsAnonymous = action.GetCustomAttribute<AllowAnonymousAttribute>() != null;
                    var actionIsProtected = action.GetCustomAttribute<AuthorizeAttribute>() != null;

                    if (publicActions.Contains(actionName))
                    {
                        allowsAnonymous.Should().BeTrue($"{actionName} is intentionally public");
                    }
                    else
                    {
                        allowsAnonymous.Should().BeFalse($"{actionName} mutates or exposes private user data");
                        (controllerIsProtected || actionIsProtected).Should().BeTrue($"{actionName} must be enforced by the backend");
                    }
                }
            }
        }

        private AuthController CreateController()
        {
            return new AuthController(
                _authService.Object,
                _registerValidator.Object,
                _loginValidator.Object,
                _profileValidator.Object,
                _passwordValidator.Object)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
            };
        }

        private static Mock<IValidator<T>> ValidValidator<T>()
        {
            var validator = new Mock<IValidator<T>>();
            validator
                .Setup(instance => instance.ValidateAsync(It.IsAny<T>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ValidationResult());
            return validator;
        }
    }
}
