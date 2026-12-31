namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Se a pessoa atuaria em duas bancas paralelas ao mesmo tempo. Duas bancas são paralelas quando fazem a mesma análise: são do mesmo
/// lugar (a mesma fase ou a mesma etapa), do mesmo tipo e atendem os mesmos candidatos. Atuar é ser titular vigente da banca ou
/// substituir nela. A pessoa pode atuar nas duas se os horários de trabalho delas não coincidem no período em que ela atua em ambas.
/// </summary>
internal static class AtuacaoEmBancaParalela
{
    /// <summary>
    /// Uma banca com o lugar, o tipo e as modalidades que atende, lidos da configuração publicada, e a composição que ela
    /// declara; sem a regra de deliberação publicada, a composição é nula.
    /// </summary>
    internal sealed record BancaResolvida(Guid BancaId, Guid FaseId, Guid? EtapaId, TipoDeBanca Tipo, FiltroDeModalidades Filtro,
        ComposicaoDeclarada? Composicao = null)
    {
        /// <summary>A chave da banca no edital; a que a unidade cadastrou repete a da banca do edital ao lado da qual foi criada.</summary>
        internal ChaveLocal? Chave { get; init; }

        /// <summary>Os códigos das categorias de documento que a banca atende, em ordem; vazio quando atende todos os candidatos.</summary>
        internal IReadOnlyList<string> Categorias { get; init; } = [];
    }

    /// <summary>Um período em que a pessoa atua numa banca; sem fim, a atuação não tem data de término.</summary>
    internal sealed record Atuacao(BancaResolvida Banca, DateTimeOffset Inicio, DateTimeOffset? Fim);

    /// <summary>A banca da substituição e o que a pessoa substituta faz nas outras bancas.</summary>
    internal sealed record Contexto(BancaResolvida Atual, IReadOnlyList<Atuacao> EmOutrasBancas)
    {
        /// <summary>Os horários de trabalho da banca e das outras.</summary>
        internal HorariosDeTrabalhoDasBancas Horarios { get; init; } = HorariosDeTrabalhoDasBancas.NaoInformados;
    }

    /// <summary>Uma pessoa titular ou substituta de uma banca, com o período em que atua nela.</summary>
    internal sealed record AtuacaoDeTitular(PessoaDaBanca Pessoa, Atuacao Atuacao);

    /// <summary>A banca que se confere e o que as pessoas dela fazem nas outras bancas do processo.</summary>
    internal sealed record ContextoDosTitulares(BancaResolvida Atual, IReadOnlyList<AtuacaoDeTitular> EmOutrasBancas)
    {
        /// <summary>Os horários de trabalho da banca e das outras.</summary>
        internal HorariosDeTrabalhoDasBancas Horarios { get; init; } = HorariosDeTrabalhoDasBancas.NaoInformados;
        /// <summary>Os nomes das outras bancas, por identificador.</summary>
        internal IReadOnlyDictionary<Guid, string> Nomes { get; init; } = new Dictionary<Guid, string>();
    }

    /// <summary>Se a pessoa substituta, no período da substituição, já atua em outra banca paralela no mesmo horário.</summary>
    internal static bool EstaNoPeriodo(Contexto contexto, PeriodoDaSubstituicao periodo)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(periodo);
        Atuacao substituicao = new(contexto.Atual, periodo.Inicio, periodo.Fim);
        return contexto.EmOutrasBancas.Any(outra => AoMesmoTempo(substituicao, outra, contexto.Horarios));
    }

    /// <summary>Se a pessoa, entre o início e o fim dados, já atua em outra banca paralela no mesmo horário da que se confere.</summary>
    internal static bool TitularEmOutraParalela(ContextoDosTitulares contexto, PessoaDaBanca pessoa, DateTimeOffset inicio, DateTimeOffset? fim)
        => AtuacoesDaTitular(contexto, pessoa, inicio, fim).Any();

    /// <summary>Os nomes das bancas paralelas em que a titular atua no mesmo horário.</summary>
    internal static IReadOnlyList<string> BancasDaTitular(ContextoDosTitulares contexto, PessoaDaBanca pessoa, DateTimeOffset inicio, DateTimeOffset? fim) =>
        [.. AtuacoesDaTitular(contexto, pessoa, inicio, fim).Select(titular => contexto.Nomes[titular.Atuacao.Banca.BancaId]).Distinct(StringComparer.Ordinal)];

    private static IEnumerable<AtuacaoDeTitular> AtuacoesDaTitular(ContextoDosTitulares contexto, PessoaDaBanca pessoa, DateTimeOffset inicio, DateTimeOffset? fim)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(pessoa);
        Atuacao naBanca = new(contexto.Atual, inicio, fim);
        return contexto.EmOutrasBancas.Where(titular => titular.Pessoa.EhAMesmaPessoaQue(pessoa) && AoMesmoTempo(naBanca, titular.Atuacao, contexto.Horarios));
    }

    /// <summary>
    /// Se as duas bancas fazem a mesma análise. Sem modalidades declaradas não se sabe quem a banca atende, e ela só é paralela às que
    /// a unidade cadastrou ao lado dela.
    /// </summary>
    internal static bool EhParalela(BancaResolvida atual, BancaResolvida outra) =>
        outra.BancaId != atual.BancaId && EstaoNoMesmoLugar(atual, outra) && outra.Tipo == atual.Tipo && AtendemOsMesmos(atual, outra);

    private static bool EstaoNoMesmoLugar(BancaResolvida atual, BancaResolvida outra) =>
        outra.FaseId == atual.FaseId && outra.EtapaId == atual.EtapaId;

    private static bool AtendemOsMesmos(BancaResolvida atual, BancaResolvida outra) =>
        outra.Categorias.SequenceEqual(atual.Categorias, StringComparer.Ordinal) &&
        BancaDaAnalise.AtendemOsMesmosCandidatos((atual.Chave, atual.Filtro), (outra.Chave, outra.Filtro));

    private static bool AoMesmoTempo(Atuacao naBanca, Atuacao naOutra, HorariosDeTrabalhoDasBancas horarios) =>
        EhParalela(naBanca.Banca, naOutra.Banca) && Sobrepoe(naOutra, naBanca.Inicio, naBanca.Fim) &&
        horarios.Coincidem(naBanca.Banca.BancaId, naOutra.Banca.BancaId,
            naBanca.Inicio > naOutra.Inicio ? naBanca.Inicio : naOutra.Inicio, PrimeiroFim(naBanca.Fim, naOutra.Fim));

    private static DateTimeOffset? PrimeiroFim(DateTimeOffset? fim, DateTimeOffset? outro) => fim is null || outro < fim ? outro : fim;

    private static bool Sobrepoe(Atuacao atuacao, DateTimeOffset inicio, DateTimeOffset? fim) =>
        (atuacao.Fim is null || !PeriodoDaSubstituicao.Reconstituir(atuacao.Inicio, atuacao.Fim.Value).EstaVazio) &&
        (fim is null || atuacao.Inicio < fim) && (atuacao.Fim is null || inicio < atuacao.Fim);
}
