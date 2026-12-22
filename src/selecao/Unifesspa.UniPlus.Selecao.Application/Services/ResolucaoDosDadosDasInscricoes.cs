namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

/// <summary>Uma inscrição enviada com o que escolhe a configuração em que ela é avaliada: a versão que ela fixou e as opções de curso.</summary>
internal sealed record InscricaoNaVersaoFixada(Guid Id, Guid VersaoFormularioId, Guid? OfertaCursoId, Guid? OfertaCursoSegundaOpcaoId, DateTimeOffset? EnviadaEm);

/// <param name="NumeroDaVersaoQueRege">A versão cujas regras citam os dados: nenhuma data de referência posterior a ela vale.</param>
internal sealed record PedidoDeDadosDasInscricoes(
    Guid ProcessoSeletivoId, int NumeroDaVersaoQueRege, IReadOnlyCollection<string> DadosCitados, IReadOnlyList<InscricaoNaVersaoFixada> Inscricoes);

/// <summary>
/// Resolve, em memória, os dados que as regras de uma versão citam sobre as inscrições enviadas: agrupa as inscrições pela
/// versão do formulário e pelas opções de curso, resolve o contexto da versão uma vez por grupo e lê só as respostas de que os
/// dados dependem, cem inscrições por leitura. Não grava: o dado calculado que a inscrição ainda não tem volta para quem
/// efetiva o ato gravá-lo (ADR-0181).
/// </summary>
public sealed class ResolucaoDosDadosDasInscricoes(
    ContextoDaVersaoFixadaResolver contextos, ILeitorDasRespostasDasInscricoes leitor,
    DatasDeReferenciaDasVersoesDivulgadas versoes, IResolvedorFusoInstitucional fuso)
{
    private const int InscricoesPorLeitura = 100;

    /// <returns>Por inscrição, os dados resolvidos, ou a recusa do contexto da versão dela, que não impede as demais.</returns>
    internal async Task<Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>>> ResolverAsync(PedidoDeDadosDasInscricoes pedido, CancellationToken cancellationToken)
    {
        Result<TimeZoneInfo> zona = fuso.Resolver();
        if (zona.IsFailure) return Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>>.Failure(zona.Error!);
        ResolucaoEmCurso emCurso = new(pedido, zona.Value!, versoes);
        Dictionary<Guid, Result<DadosResolvidosDaInscricao>> resolvidos = [];
        foreach (InscricaoNaVersaoFixada[] grupo in pedido.Inscricoes.GroupBy(static inscricao => (inscricao.VersaoFormularioId, inscricao.OfertaCursoId, inscricao.OfertaCursoSegundaOpcaoId)).Select(static grupo => grupo.ToArray()))
        {
            foreach ((Guid id, Result<DadosResolvidosDaInscricao> resolvido) in await ResolverGrupoAsync(emCurso, grupo, cancellationToken).ConfigureAwait(false)) resolvidos[id] = resolvido;
        }
        return Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>>.Success(resolvidos);
    }

    private async Task<IEnumerable<(Guid, Result<DadosResolvidosDaInscricao>)>> ResolverGrupoAsync(
        ResolucaoEmCurso emCurso, InscricaoNaVersaoFixada[] grupo, CancellationToken cancellationToken)
    {
        InscricaoNaVersaoFixada primeira = grupo[0];
        Result<ContextoDaVersaoFixada> contexto = await contextos.ResolverAsync(primeira.VersaoFormularioId,
            emCurso.Pedido.ProcessoSeletivoId, primeira.OfertaCursoId, primeira.OfertaCursoSegundaOpcaoId, cancellationToken).ConfigureAwait(false);
        if (contexto.IsFailure) return Recusadas(grupo, contexto.Error!);
        DadosCitadosNaVersaoFixada citados = new(contexto.Value!, emCurso.Pedido.DadosCitados);
        Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>> datas = citados.CalculaDadoDeData
            ? await emCurso.DatasAsync(primeira.VersaoFormularioId, cancellationToken).ConfigureAwait(false) : Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>.Success([]);
        return datas.IsFailure ? Recusadas(grupo, datas.Error!) : await LerEResolverAsync(citados, emCurso.Fuso, datas.Value!, grupo, cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<(Guid, Result<DadosResolvidosDaInscricao>)>> LerEResolverAsync(DadosCitadosNaVersaoFixada citados, TimeZoneInfo zona,
        IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas, InscricaoNaVersaoFixada[] grupo, CancellationToken cancellationToken)
    {
        List<(Guid, Result<DadosResolvidosDaInscricao>)> resolvidos = [];
        foreach (InscricaoNaVersaoFixada[] parte in grupo.Chunk(InscricoesPorLeitura))
        {
            IReadOnlyList<RespostasLidas> lidas = await leitor.LerAsync([.. parte.Select(static inscricao => inscricao.Id)], citados.Pedidas, cancellationToken).ConfigureAwait(false);
            Dictionary<Guid, RespostasLidas> porId = lidas.ToDictionary(static lida => lida.InscricaoId);
            resolvidos.AddRange(parte.Select(inscricao => (inscricao.Id, Result<DadosResolvidosDaInscricao>.Success(
                citados.Resolver(Lida(porId, inscricao.Id), Envio(inscricao, zona), datas)))));
        }
        return resolvidos;
    }

    private static RespostasLidas Lida(Dictionary<Guid, RespostasLidas> porId, Guid id) =>
        porId.TryGetValue(id, out RespostasLidas? lida) ? lida
            : throw new InvalidOperationException($"As respostas da inscrição enviada {id} não foram lidas.");

    private static EnvioDasRespostas? Envio(InscricaoNaVersaoFixada inscricao, TimeZoneInfo zona) =>
        inscricao.EnviadaEm is { } instante ? new(instante, zona) : null;

    private static IEnumerable<(Guid, Result<DadosResolvidosDaInscricao>)> Recusadas(InscricaoNaVersaoFixada[] grupo, DomainError erro) =>
        grupo.Select(inscricao => (inscricao.Id, Result<DadosResolvidosDaInscricao>.Failure(erro)));

    /// <summary>O pedido, o fuso do envio e as datas das versões divulgadas, lidas uma vez só se algum grupo precisar.</summary>
    private sealed class ResolucaoEmCurso(PedidoDeDadosDasInscricoes pedido, TimeZoneInfo fuso, DatasDeReferenciaDasVersoesDivulgadas versoes)
    {
        private DatasIntroduzidasPelasVersoes? _datas;

        internal PedidoDeDadosDasInscricoes Pedido => pedido;
        internal TimeZoneInfo Fuso => fuso;

        internal async Task<Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>> DatasAsync(Guid versaoFixadaId, CancellationToken cancellationToken)
        {
            _datas ??= await versoes.LerAsync(pedido.ProcessoSeletivoId, pedido.NumeroDaVersaoQueRege, cancellationToken).ConfigureAwait(false);
            return _datas.ParaAInscricaoFixadaEm(versaoFixadaId);
        }
    }
}
