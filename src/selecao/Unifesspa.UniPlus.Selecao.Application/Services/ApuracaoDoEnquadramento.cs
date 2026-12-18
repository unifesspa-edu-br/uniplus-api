namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Apura o enquadramento das condições da regra de homologação sobre as inscrições enviadas, em memória: agrupa as inscrições
/// pela versão do formulário e pelas opções de curso, resolve o contexto da versão uma vez por grupo e lê só as respostas de
/// que o enquadramento depende, cem inscrições por leitura. Não grava: o dado calculado que a inscrição ainda não tem volta
/// para quem efetiva a decisão gravá-lo (ADR-0181).
/// </summary>
public sealed class ApuracaoDoEnquadramento(
    ContextoDaVersaoFixadaResolver contextos, ILeitorDasRespostasDoEnquadramento leitor,
    DatasDeReferenciaDasVersoesDivulgadas versoes, IResolvedorFusoInstitucional fuso)
{
    private const int InscricoesPorLeitura = 100;

    /// <returns>Por inscrição, o enquadramento, ou a recusa do contexto da versão dela, que só impede o enquadramento.</returns>
    internal async Task<Result<Dictionary<Guid, Result<EnquadramentoDaInscricao>>>> ApurarAsync(
        HomologacaoResolvida homologacao, IReadOnlyList<ResumoDaInscricaoDoProcesso> inscricoes, CancellationToken cancellationToken)
    {
        if (EnquadramentoNaVersaoFixada.DadosCitados(homologacao.Regra).Length == 0) return Result<Dictionary<Guid, Result<EnquadramentoDaInscricao>>>.Success(
            inscricoes.ToDictionary(static inscricao => inscricao.Id, _ => Result<EnquadramentoDaInscricao>.Success(EnquadramentoDaInscricao.TodasSeAplicam(homologacao.Regra))));
        Result<TimeZoneInfo> zona = fuso.Resolver();
        if (zona.IsFailure) return Result<Dictionary<Guid, Result<EnquadramentoDaInscricao>>>.Failure(zona.Error!);
        ApuracaoEmCurso emCurso = new(homologacao, zona.Value!, versoes);
        Dictionary<Guid, Result<EnquadramentoDaInscricao>> apurados = [];
        foreach (ResumoDaInscricaoDoProcesso[] grupo in inscricoes.GroupBy(static inscricao => (inscricao.VersaoFormularioId, inscricao.OfertaCursoId, inscricao.OfertaCursoSegundaOpcaoId)).Select(static grupo => grupo.ToArray()))
        {
            foreach ((Guid id, Result<EnquadramentoDaInscricao> apurado) in await ApurarGrupoAsync(emCurso, grupo, cancellationToken).ConfigureAwait(false)) apurados[id] = apurado;
        }
        return Result<Dictionary<Guid, Result<EnquadramentoDaInscricao>>>.Success(apurados);
    }

    private async Task<IEnumerable<(Guid, Result<EnquadramentoDaInscricao>)>> ApurarGrupoAsync(
        ApuracaoEmCurso emCurso, ResumoDaInscricaoDoProcesso[] grupo, CancellationToken cancellationToken)
    {
        ResumoDaInscricaoDoProcesso primeira = grupo[0];
        Result<ContextoDaVersaoFixada> contexto = await contextos.ResolverAsync(primeira.VersaoFormularioId,
            emCurso.Homologacao.Ocorrencia.ProcessoSeletivoId, primeira.OfertaCursoId, primeira.OfertaCursoSegundaOpcaoId, cancellationToken).ConfigureAwait(false);
        if (contexto.IsFailure) return Recusadas(grupo, contexto.Error!);
        EnquadramentoNaVersaoFixada enquadramento = new(contexto.Value!, emCurso.Homologacao.Regra);
        Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>> datas = enquadramento.CalculaDadoDeData
            ? await emCurso.DatasAsync(primeira.VersaoFormularioId, cancellationToken).ConfigureAwait(false) : Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>.Success([]);
        return datas.IsFailure ? Recusadas(grupo, datas.Error!) : await AvaliarAsync(enquadramento, emCurso.Fuso, datas.Value!, grupo, cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<(Guid, Result<EnquadramentoDaInscricao>)>> AvaliarAsync(EnquadramentoNaVersaoFixada enquadramento, TimeZoneInfo zona,
        IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas, ResumoDaInscricaoDoProcesso[] grupo, CancellationToken cancellationToken)
    {
        List<(Guid, Result<EnquadramentoDaInscricao>)> apurados = [];
        foreach (ResumoDaInscricaoDoProcesso[] parte in grupo.Chunk(InscricoesPorLeitura))
        {
            IReadOnlyList<RespostasLidasParaOEnquadramento> lidas = await leitor.LerAsync([.. parte.Select(static inscricao => inscricao.Id)], enquadramento.Pedidas, cancellationToken).ConfigureAwait(false);
            Dictionary<Guid, RespostasLidasParaOEnquadramento> porId = lidas.ToDictionary(static lida => lida.InscricaoId);
            apurados.AddRange(parte.Select(inscricao => (inscricao.Id, Result<EnquadramentoDaInscricao>.Success(
                enquadramento.Avaliar(Lida(porId, inscricao.Id), Envio(inscricao, zona), datas)))));
        }
        return apurados;
    }

    private static RespostasLidasParaOEnquadramento Lida(Dictionary<Guid, RespostasLidasParaOEnquadramento> porId, Guid id) =>
        porId.TryGetValue(id, out RespostasLidasParaOEnquadramento? lida) ? lida
            : throw new InvalidOperationException($"A inscrição enviada {id} não foi lida para apurar o enquadramento.");

    private static EnvioDasRespostas? Envio(ResumoDaInscricaoDoProcesso inscricao, TimeZoneInfo zona) =>
        inscricao.EnviadaEm is { } instante ? new(instante, zona) : null;

    private static IEnumerable<(Guid, Result<EnquadramentoDaInscricao>)> Recusadas(ResumoDaInscricaoDoProcesso[] grupo, DomainError erro) =>
        grupo.Select(inscricao => (inscricao.Id, Result<EnquadramentoDaInscricao>.Failure(erro)));

    /// <summary>A homologação apurada, o fuso do envio e as datas das versões divulgadas, lidas uma vez só se algum grupo precisar.</summary>
    private sealed class ApuracaoEmCurso(HomologacaoResolvida homologacao, TimeZoneInfo fuso, DatasDeReferenciaDasVersoesDivulgadas versoes)
    {
        private DatasIntroduzidasPelasVersoes? _datas;

        internal HomologacaoResolvida Homologacao => homologacao;
        internal TimeZoneInfo Fuso => fuso;

        internal async Task<Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>> DatasAsync(Guid versaoFixadaId, CancellationToken cancellationToken)
        {
            _datas ??= await versoes.LerAsync(homologacao.Ocorrencia.ProcessoSeletivoId, homologacao.Configuracao.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
            return _datas.ParaAInscricaoFixadaEm(versaoFixadaId);
        }
    }
}
