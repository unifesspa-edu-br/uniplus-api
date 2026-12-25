namespace Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

/// <summary>
/// Conta, na chamada inteira, os convocados para a avaliação biopsicossocial e quantos informaram cada tipo de deficiência. Lê a
/// deficiência de todos, e por isso registra o pedido antes; não lê número nem nome.
/// </summary>
public sealed class ResumoDosConvocadosDaBiopsicossocial(AcessoAosConvocadosDaBiopsicossocial acesso,
    ApuracaoDosConvocadosDaBiopsicossocial apuracao, DadosDasPessoasNaAnalise dados)
{
    internal async Task<Result<ResumoDosConvocadosDaBiopsicossocialDto>> ResumirAsync(
        ChamadaDaBiopsicossocial chamada, CancellationToken cancellationToken)
    {
        Result<DecisaoPermitida> decisao = await acesso
            .DecidirERegistrarAsync(chamada.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (decisao.IsFailure) return Result<ResumoDosConvocadosDaBiopsicossocialDto>.Failure(decisao.Error!);
        IReadOnlyList<ConvocacaoNaAnalise> linhas = await apuracao
            .ApurarAsync(chamada, modalidade: null, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>> informadas = await dados
            .DeficienciasAsync([.. linhas.Select(static linha => linha.NaVersao)], cancellationToken).ConfigureAwait(false);
        ResumoDasConvocacoesDaAnaliseDto opcoes = ResumoDosConvocadosDaAnalise.De(chamada.Analises, linhas);
        return Result<ResumoDosConvocadosDaBiopsicossocialDto>.Success(
            new(linhas.Count, Contar(opcoes.TiposDeDeficiencia!, informadas.Values), opcoes.Modalidades));
    }

    // Quem informou mais de um tipo conta uma vez em cada um.
    private static QuantidadePorDeficienciaDto[] Contar(IReadOnlyList<TipoDeDeficienciaNaAnaliseDto> doEdital,
        IEnumerable<IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>> informadas)
    {
        Dictionary<string, int> quantidades = informadas
            .SelectMany(static daPessoa => daPessoa.Select(static tipo => tipo.Codigo).Distinct(StringComparer.Ordinal))
            .CountBy(static codigo => codigo, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);
        return [.. doEdital.Select(tipo => new QuantidadePorDeficienciaDto(tipo.Codigo, tipo.Nome, quantidades.GetValueOrDefault(tipo.Codigo)))];
    }
}
