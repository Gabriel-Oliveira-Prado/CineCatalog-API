using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Contracts.Activity;

/// <summary>Termo a guardar no histórico privado da conta autenticada.</summary>
public sealed record RecordSearchRequest([Required, MaxLength(200)] string Term);
