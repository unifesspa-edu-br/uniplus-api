namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Como uma pessoa é identificada nas listas públicas.</summary>
/// <param name="Nome">Nulo quando o nome não é publicado.</param>
public sealed record IdentificacaoPublica(string NumeroInscricao, string? Nome)
{
    /// <summary>Sem o número nem o nome, que não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => "Identificação pública";
}
