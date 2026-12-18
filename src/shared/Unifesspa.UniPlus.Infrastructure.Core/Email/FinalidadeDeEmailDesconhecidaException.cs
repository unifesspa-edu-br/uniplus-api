namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

internal sealed class FinalidadeDeEmailDesconhecidaException()
    : ArgumentException("Há finalidades de e-mail fora do catálogo.", "emails");
