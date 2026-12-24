namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>Uma análise que o resultado espera da pessoa.</summary>
/// <param name="Lugar">A fase ou a etapa da análise, de onde vêm os motivos dela.</param>
/// <param name="ParecerVigenteId">Nulo enquanto a análise não tem parecer que vale, tenha a pessoa ido à banca ou não.</param>
internal sealed record AnaliseDoConvocado(Guid InscricaoId, TipoDeBanca Tipo, LugarDaDecisao Lugar, Guid? ParecerVigenteId);

/// <summary>
/// As análises de mérito que o resultado espera de cada pessoa, na versão que a chamada fixou. A regra de quem passa por cada lugar é a de
/// <see cref="PassagemDoConvocadoPelosLugares"/>, a mesma do encaminhamento. As respostas, quando uma condição as cita, são lidas uma vez
/// por modalidade, e nunca uma vez por pessoa.
/// </summary>
public sealed class AnalisesDosConvocados(IAvaliacoesDaConvocacaoRepository avaliacoes, PassagemDoConvocadoPelosLugares passagem)
{
    /// <remarks>
    /// Entra a análise por que a pessoa passa, a que ela já foi e a que os dados não permitem decidir: nesta, dizer que falta é mais seguro
    /// do que dar a pessoa como avaliada.
    /// </remarks>
    internal async Task<Result<ILookup<Guid, AnaliseDoConvocado>>> ListarAsync(
        ChamadaLocalizada chamada, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        LugarQueRecebeConvocados[] lugares = LugaresDoResultado(chamada);
        Dictionary<(Guid, Guid), Guid?> pareceres = (await avaliacoes
                .ListarDasInscricoesAsync(chamada.Avaliada, inscricaoIds, cancellationToken).ConfigureAwait(false))
            .ToDictionary(static feita => (feita.ConvocacaoId, feita.PrimeiraBancaDaAnaliseId), static feita => feita.ParecerVigenteId);
        List<AnaliseDoConvocado> analises = [];
        foreach (IGrouping<string, ConvocacaoView> daModalidade in PorModalidade(chamada, inscricaoIds))
        {
            Result<IEnumerable<AnaliseDoConvocado>> esperadas =
                await EsperadasAsync(chamada, lugares, daModalidade, pareceres, cancellationToken).ConfigureAwait(false);
            if (esperadas.IsFailure) return Result<ILookup<Guid, AnaliseDoConvocado>>.Failure(esperadas.Error!);
            analises.AddRange(esperadas.Value!);
        }

        return Result<ILookup<Guid, AnaliseDoConvocado>>.Success(analises.ToLookup(static analise => analise.InscricaoId));
    }

    // A análise que não julga o mérito, como a que só confere e pede reenvio, e a de outra etapa ficam fora do resultado.
    private static LugarQueRecebeConvocados[] LugaresDoResultado(ChamadaLocalizada chamada)
    {
        HashSet<Guid> deMerito = [.. chamada.Produto.BancasDeMeritoIds];
        return [.. LugarQueRecebeConvocados.Da(chamada.Item.Fase, chamada.Versao.Lida.Configuracao)
            .Select(lugar => lugar with { Analises = [.. lugar.Analises.Where(analise => analise.Bancas.Any(banca => deMerito.Contains(banca.Id)))] })
            .Where(static lugar => lugar.Analises.Count > 0)];
    }

    private static IEnumerable<IGrouping<string, ConvocacaoView>> PorModalidade(ChamadaLocalizada chamada, IReadOnlyCollection<Guid> inscricaoIds)
    {
        HashSet<Guid> daPagina = [.. inscricaoIds];
        return chamada.Convocados.Where(convocado => daPagina.Contains(convocado.InscricaoId))
            .GroupBy(static convocado => convocado.GrupoDeVagasDeOrigem.ModalidadeCodigo, StringComparer.Ordinal);
    }

    private async Task<Result<IEnumerable<AnaliseDoConvocado>>> EsperadasAsync(ChamadaLocalizada chamada, LugarQueRecebeConvocados[] lugares,
        IGrouping<string, ConvocacaoView> daModalidade, Dictionary<(Guid, Guid), Guid?> pareceres, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<Guid, IReadOnlyList<Ternario>>> passagens = await passagem.ApurarAsync(
            chamada.Origem.ProcessoId, chamada.Versao.Congelada.NumeroVersao, lugares,
            (daModalidade.Key, [.. daModalidade.Select(static convocado => convocado.InscricaoId).Distinct()]), cancellationToken).ConfigureAwait(false);

        return passagens.IsFailure
            ? Result<IEnumerable<AnaliseDoConvocado>>.Failure(passagens.Error!)
            : Result<IEnumerable<AnaliseDoConvocado>>.Success(daModalidade.SelectMany(convocado =>
                Esperadas(chamada, convocado, lugares.Zip(passagens.Value![convocado.InscricaoId]), pareceres)));
    }

    private static IEnumerable<AnaliseDoConvocado> Esperadas(ChamadaLocalizada chamada, ConvocacaoView convocado,
        IEnumerable<(LugarQueRecebeConvocados Lugar, Ternario Passa)> lugares, Dictionary<(Guid, Guid), Guid?> pareceres) =>
        from par in lugares
        from analise in DaPessoa(par.Lugar, convocado.GrupoDeVagasDeOrigem.ModalidadeCodigo)
        let foiABanca = analise.PrimeiraBancaId is { } banca && pareceres.ContainsKey((convocado.Id, banca))
        where foiABanca || par.Passa != Ternario.Falso
        select new AnaliseDoConvocado(convocado.InscricaoId, analise.Tipo, Lugar(chamada, par.Lugar),
            analise.PrimeiraBancaId is { } daAnalise ? pareceres.GetValueOrDefault((convocado.Id, daAnalise)) : null);

    // A análise que o edital deixou sem banca para a modalidade também é esperada: a pendência continua enquanto ninguém a puder fazer.
    private static IEnumerable<(TipoDeBanca Tipo, Guid? PrimeiraBancaId)> DaPessoa(LugarQueRecebeConvocados lugar, string modalidade)
    {
        AnalisesDaModalidade analises = lugar.DaModalidade(modalidade);

        return analises.ComBanca.Select(static analise => (analise.Tipo.Codigo, (Guid?)analise.PrimeiraBancaId))
            .Concat(analises.SemBanca.Select(static tipo => (tipo.Codigo, (Guid?)null)));
    }

    private static LugarDaDecisao Lugar(ChamadaLocalizada chamada, LugarQueRecebeConvocados lugar) => lugar.EtapaId is { } etapaId
        ? LugarDaDecisao.DaEtapa(etapaId)
        : LugarDaDecisao.DaFase(chamada.Item.Fase.TipoFaseOrigemId);
}
