namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

/// <summary>Como o nome das pessoas sai nas listas públicas. O número de inscrição sai sempre (ADR-0082).</summary>
public abstract record FormaDoNomePublico
{
    /// <param name="divulgacao">A configuração de divulgação da versão publicada; nula quando ela não declara nenhuma.</param>
    /// <param name="regraNomeAbreviado">A regra de abreviação congelada na versão publicada.</param>
    /// <exception cref="ArgumentException">O nome sai abreviado e a regra de abreviação não é conhecida.</exception>
    public static FormaDoNomePublico De(ConfiguracaoDivulgacao? divulgacao, string? regraNomeAbreviado)
    {
        IReadOnlyList<string> campos = divulgacao?.CamposPublicos ?? [];
        if (campos.Contains(ConfiguracaoDivulgacao.Nome, StringComparer.Ordinal))
            return new NomeCompleto();
        if (!campos.Contains(ConfiguracaoDivulgacao.NomeAbreviado, StringComparer.Ordinal))
            return new SemNome();
        return regraNomeAbreviado is not null && RegrasDeNomeAbreviado.EhConhecida(regraNomeAbreviado)
            ? new NomeAbreviado(regraNomeAbreviado)
            : throw new ArgumentException("O nome abreviado precisa de uma regra de abreviação conhecida.", nameof(regraNomeAbreviado));
    }

    /// <returns>O nome como sai nas listas; nulo quando o nome não é publicado.</returns>
    /// <exception cref="ArgumentException">O nome é publicado e não foi informado.</exception>
    internal abstract string? NomePublico(string? nomeDeExibicao);

    private protected static string Exigir(string? nomeDeExibicao) => !string.IsNullOrWhiteSpace(nomeDeExibicao)
        ? nomeDeExibicao
        : throw new ArgumentException("Falta o nome de exibição de uma inscrição do cálculo.", nameof(nomeDeExibicao));
}
