namespace CineCatalog_API.Domain.Entities;

// Estes valores são persistidos na tabela Users. Não dependem da ordem dos itens.
public enum AccountLevel : byte
{
    Standard = 1,
    Administrator = 2
}
