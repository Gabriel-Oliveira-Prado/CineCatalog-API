using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Application.DTOs.Administration;

/// <summary>Nova função da conta indicada na rota. O autor da operação vem da sessão.</summary>
public sealed record ChangeAccountRoleRequest([Required] string Role);
