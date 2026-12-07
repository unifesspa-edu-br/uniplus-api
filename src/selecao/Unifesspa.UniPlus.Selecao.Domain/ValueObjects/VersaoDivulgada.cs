namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Versão de configuração e documento divulgados ao público.</summary>
public sealed record VersaoDivulgada(
    int NumeroVersao, Guid AtoCriadorId, string HashConfiguracao, string VersaoProjecao,
    string DocumentoPublico, DateTimeOffset DivulgadoEm);
