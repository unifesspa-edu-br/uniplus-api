namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Restringe as convocações pelo tipo de deficiência e pelo texto procurado, que dependem de ler dados da inscrição. Não confere acesso
/// nem registra: quem chama já autorizou e, quando a leitura alcança quem a resposta não mostra, já registrou o pedido.
/// </summary>
internal static class ProcuraNasConvocacoes
{
    // A deficiência se confere antes do nome: a busca decifra o de menos pessoas.
    internal static async Task<IReadOnlyList<ConvocacaoNaAnalise>> ProcurarAsync(DadosDasPessoasNaAnalise dados,
        IReadOnlyList<ConvocacaoNaAnalise> linhas, string? tipoDeDeficiencia, TermoDaBuscaNosCadastros? termo, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoNaAnalise> comADeficiencia = await ComADeficienciaAsync(dados, linhas, tipoDeDeficiencia, cancellationToken)
            .ConfigureAwait(false);
        return await QueCasamComABuscaAsync(dados, comADeficiencia, termo, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Se a procura lê o nome ou a deficiência de todos, e não só de quem a resposta mostra: nesse caso o pedido é registrado antes.
    /// </summary>
    internal static bool LeDadoDeTodos(string? tipoDeDeficiencia, TermoDaBuscaNosCadastros? termo) =>
        tipoDeDeficiencia is not null || termo is { TrechoDoNumero: null };

    internal static Guid[] Inscricoes(IReadOnlyList<ConvocacaoNaAnalise> linhas) =>
        [.. linhas.Select(static linha => linha.Convocado.Convocacao.InscricaoId).Distinct()];

    private static async Task<IReadOnlyList<ConvocacaoNaAnalise>> ComADeficienciaAsync(DadosDasPessoasNaAnalise dados,
        IReadOnlyList<ConvocacaoNaAnalise> linhas, string? tipo, CancellationToken cancellationToken)
    {
        if (tipo is null) return linhas;
        IReadOnlyDictionary<Guid, IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>> deficiencias = await dados
            .DeficienciasAsync([.. linhas.Select(static linha => linha.NaVersao)], cancellationToken).ConfigureAwait(false);
        return [.. linhas.Where(linha => deficiencias[linha.IdDaLinha]
            .Any(informada => string.Equals(informada.Codigo, tipo, StringComparison.Ordinal)))];
    }

    // Com algarismo no texto, procura no número da inscrição e não lê nome.
    private static async Task<IReadOnlyList<ConvocacaoNaAnalise>> QueCasamComABuscaAsync(DadosDasPessoasNaAnalise dados,
        IReadOnlyList<ConvocacaoNaAnalise> linhas, TermoDaBuscaNosCadastros? termo, CancellationToken cancellationToken)
    {
        if (termo is null || linhas.Count == 0) return linhas;
        Guid processoId = linhas[0].Convocado.Convocacao.ProcessoSeletivoId;
        Guid[] inscricoes = Inscricoes(linhas);
        if (termo.TrechoDoNumero is { } trecho)
        {
            IReadOnlyDictionary<Guid, string> numeros = await dados.NumerosAsync(processoId, inscricoes, cancellationToken).ConfigureAwait(false);
            return Casando(linhas, numeros, numero => FormaParaComparacao.De(numero).Contains(trecho, StringComparison.Ordinal));
        }

        IReadOnlyDictionary<Guid, string> nomes = await dados.NomesAsync(processoId, inscricoes, cancellationToken).ConfigureAwait(false);
        return Casando(linhas, nomes, termo.ApareceNoNome);
    }

    private static ConvocacaoNaAnalise[] Casando(
        IReadOnlyList<ConvocacaoNaAnalise> linhas, IReadOnlyDictionary<Guid, string> daInscricao, Func<string, bool> casa) =>
        [.. linhas.Where(linha => daInscricao.TryGetValue(linha.Convocado.Convocacao.InscricaoId, out string? texto) && casa(texto))];
}
