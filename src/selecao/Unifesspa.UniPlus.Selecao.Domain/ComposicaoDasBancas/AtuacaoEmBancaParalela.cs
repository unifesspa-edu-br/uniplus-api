namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Se a pessoa que entra como substituta já atua, no período da substituição, em outra banca paralela. Duas bancas são
/// paralelas quando são do mesmo lugar (a mesma fase ou a mesma etapa), do mesmo tipo e da mesma competência. Atuar é ser
/// titular vigente de outra banca paralela ou substituir nela.
/// </summary>
internal static class AtuacaoEmBancaParalela
{
    /// <summary>
    /// Uma banca com o lugar, o tipo e as modalidades que atende, lidos da configuração publicada, e a composição que ela
    /// declara; sem a regra de deliberação publicada, a composição é nula.
    /// </summary>
    internal sealed record BancaResolvida(Guid BancaId, Guid FaseId, Guid? EtapaId, TipoDeBanca Tipo, FiltroDeModalidades Filtro,
        ComposicaoDeclarada? Composicao = null);

    /// <summary>Um período em que a pessoa atua numa banca; sem fim, a atuação não tem data de término.</summary>
    internal sealed record Atuacao(BancaResolvida Banca, DateTimeOffset Inicio, DateTimeOffset? Fim);

    /// <summary>A banca da substituição e o que a pessoa substituta faz nas outras bancas.</summary>
    internal sealed record Contexto(BancaResolvida Atual, IReadOnlyList<Atuacao> EmOutrasBancas);

    /// <summary>Uma pessoa titular de uma banca, com o período em que é titular.</summary>
    internal sealed record AtuacaoDeTitular(PessoaDaBanca Pessoa, Atuacao Atuacao);

    /// <summary>A banca que se confirma e as titularidades das pessoas dela nas outras bancas do processo.</summary>
    internal sealed record ContextoDosTitulares(BancaResolvida Atual, IReadOnlyList<AtuacaoDeTitular> EmOutrasBancas);

    internal static bool EstaNoPeriodo(Contexto contexto, PeriodoDaSubstituicao periodo)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(periodo);
        return contexto.EmOutrasBancas.Any(atuacao =>
            EhParalela(contexto.Atual, atuacao.Banca) && Sobrepoe(atuacao, periodo.Inicio, periodo.Fim));
    }

    /// <summary>Se a pessoa já é titular, no período dado, de outra banca paralela à que se confirma.</summary>
    internal static bool TitularEmOutraParalela(ContextoDosTitulares contexto, PessoaDaBanca pessoa, DateTimeOffset inicio, DateTimeOffset? fim)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(pessoa);
        return contexto.EmOutrasBancas.Any(titular => MesmaPessoa(titular.Pessoa, pessoa) &&
            EhParalela(contexto.Atual, titular.Atuacao.Banca) && Sobrepoe(titular.Atuacao, inicio, fim));
    }

    internal static bool MesmaPessoa(PessoaDaBanca a, PessoaDaBanca b) =>
        string.Equals(a.Emissor, b.Emissor, StringComparison.Ordinal) && string.Equals(a.ContaId, b.ContaId, StringComparison.Ordinal);

    private static bool EhParalela(BancaResolvida atual, BancaResolvida outra) =>
        outra.BancaId != atual.BancaId && outra.FaseId == atual.FaseId && outra.EtapaId == atual.EtapaId &&
        outra.Tipo == atual.Tipo && outra.Filtro.MesmaCompetencia(atual.Filtro);

    private static bool Sobrepoe(Atuacao atuacao, DateTimeOffset inicio, DateTimeOffset? fim) =>
        (atuacao.Fim is null || !PeriodoDaSubstituicao.Reconstituir(atuacao.Inicio, atuacao.Fim.Value).EstaVazio) &&
        (fim is null || atuacao.Inicio < fim) && (atuacao.Fim is null || inicio < atuacao.Fim);
}
