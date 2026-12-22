namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Percorre as inscrições enviadas de um processo para um ato avaliá-las, em memória: agrupa as inscrições pela versão do
/// formulário e pelas opções de curso, resolve o contexto da versão uma vez por grupo e lê só as respostas de que a avaliação
/// depende, cem inscrições por leitura. Não autoriza nem grava: quem chama já decidiu a permissão.
/// </summary>
public sealed class ApuracaoPorVersaoDoFormulario(
    ContextoDaVersaoFixadaResolver contextos, ILeitorDasRespostasDoEnquadramento leitor,
    DatasDeReferenciaDasVersoesDivulgadas versoes, IResolvedorFusoInstitucional fuso)
{
    private const int InscricoesPorLeitura = 100;

    /// <param name="numeroDaVersaoQueRege">A versão divulgada que rege o ato: as datas de referência vêm dela e das anteriores.</param>
    /// <param name="naVersao">Cria a avaliação do ato para a versão do formulário e as opções de curso de um grupo.</param>
    /// <returns>Por inscrição, o que se apurou, ou a recusa do contexto da versão dela, que não impede as demais.</returns>
    internal async Task<Result<Dictionary<Guid, Result<TApurado>>>> ApurarAsync<TApurado>(Guid processoSeletivoId, int numeroDaVersaoQueRege,
        IReadOnlyList<ResumoDaInscricaoDoProcesso> inscricoes, Func<ContextoDaVersaoFixada, IAvaliacaoNaVersaoFixada<TApurado>> naVersao, CancellationToken cancellationToken)
    {
        Result<TimeZoneInfo> zona = fuso.Resolver();
        if (zona.IsFailure) return Result<Dictionary<Guid, Result<TApurado>>>.Failure(zona.Error!);
        AtoEmApuracao<TApurado> ato = new(processoSeletivoId, naVersao, zona.Value!, new(versoes, processoSeletivoId, numeroDaVersaoQueRege));
        Dictionary<Guid, Result<TApurado>> apurados = [];
        foreach (ResumoDaInscricaoDoProcesso[] grupo in inscricoes.GroupBy(static inscricao => (inscricao.VersaoFormularioId, inscricao.OfertaCursoId, inscricao.OfertaCursoSegundaOpcaoId)).Select(static grupo => grupo.ToArray()))
        {
            foreach ((Guid id, Result<TApurado> apurado) in await ApurarGrupoAsync(ato, grupo, cancellationToken).ConfigureAwait(false)) apurados[id] = apurado;
        }
        return Result<Dictionary<Guid, Result<TApurado>>>.Success(apurados);
    }

    private async Task<IEnumerable<(Guid, Result<TApurado>)>> ApurarGrupoAsync<TApurado>(
        AtoEmApuracao<TApurado> ato, ResumoDaInscricaoDoProcesso[] grupo, CancellationToken cancellationToken)
    {
        ResumoDaInscricaoDoProcesso primeira = grupo[0];
        Result<ContextoDaVersaoFixada> contexto = await contextos.ResolverAsync(primeira.VersaoFormularioId,
            ato.ProcessoSeletivoId, primeira.OfertaCursoId, primeira.OfertaCursoSegundaOpcaoId, cancellationToken).ConfigureAwait(false);
        if (contexto.IsFailure) return Recusadas<TApurado>(grupo, contexto.Error!);
        IAvaliacaoNaVersaoFixada<TApurado> avaliacao = ato.NaVersao(contexto.Value!);
        Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>> datas = avaliacao.CalculaDadoDeData
            ? await ato.Datas.ParaAInscricaoFixadaEmAsync(primeira.VersaoFormularioId, cancellationToken).ConfigureAwait(false) : Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>.Success([]);
        return datas.IsFailure ? Recusadas<TApurado>(grupo, datas.Error!) : await AvaliarAsync(avaliacao, ato.Fuso, datas.Value!, grupo, cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<(Guid, Result<TApurado>)>> AvaliarAsync<TApurado>(IAvaliacaoNaVersaoFixada<TApurado> avaliacao, TimeZoneInfo zona,
        IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas, ResumoDaInscricaoDoProcesso[] grupo, CancellationToken cancellationToken)
    {
        List<(Guid, Result<TApurado>)> apurados = [];
        foreach (ResumoDaInscricaoDoProcesso[] parte in grupo.Chunk(InscricoesPorLeitura))
        {
            IReadOnlyList<RespostasLidasParaOEnquadramento> lidas = await leitor.LerAsync([.. parte.Select(static inscricao => inscricao.Id)], avaliacao.Pedidas, cancellationToken).ConfigureAwait(false);
            Dictionary<Guid, RespostasLidasParaOEnquadramento> porId = lidas.ToDictionary(static lida => lida.InscricaoId);
            apurados.AddRange(parte.Select(inscricao => (inscricao.Id, Result<TApurado>.Success(
                avaliacao.Avaliar(Lida(porId, inscricao.Id), Envio(inscricao, zona), datas)))));
        }
        return apurados;
    }

    private static RespostasLidasParaOEnquadramento Lida(Dictionary<Guid, RespostasLidasParaOEnquadramento> porId, Guid id) =>
        porId.TryGetValue(id, out RespostasLidasParaOEnquadramento? lida) ? lida
            : throw new InvalidOperationException($"As respostas da inscrição enviada {id} não foram lidas para a apuração.");

    private static EnvioDasRespostas? Envio(ResumoDaInscricaoDoProcesso inscricao, TimeZoneInfo zona) =>
        inscricao.EnviadaEm is { } instante ? new(instante, zona) : null;

    private static IEnumerable<(Guid, Result<TApurado>)> Recusadas<TApurado>(ResumoDaInscricaoDoProcesso[] grupo, DomainError erro) =>
        grupo.Select(inscricao => (inscricao.Id, Result<TApurado>.Failure(erro)));

    private sealed record AtoEmApuracao<TApurado>(Guid ProcessoSeletivoId, Func<ContextoDaVersaoFixada, IAvaliacaoNaVersaoFixada<TApurado>> NaVersao,
        TimeZoneInfo Fuso, DatasDoAto Datas);

    /// <summary>As datas das versões divulgadas até a que rege o ato, lidas uma vez só e só se algum grupo precisar.</summary>
    private sealed class DatasDoAto(DatasDeReferenciaDasVersoesDivulgadas versoes, Guid processoSeletivoId, int numeroDaVersaoQueRege)
    {
        private DatasIntroduzidasPelasVersoes? _lidas;

        internal async Task<Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>> ParaAInscricaoFixadaEmAsync(Guid versaoFixadaId, CancellationToken cancellationToken)
        {
            _lidas ??= await versoes.LerAsync(processoSeletivoId, numeroDaVersaoQueRege, cancellationToken).ConfigureAwait(false);
            return _lidas.ParaAInscricaoFixadaEm(versaoFixadaId);
        }
    }
}
