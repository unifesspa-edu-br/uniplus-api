namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// Os prazos de recurso que dizem respeito à pessoa. O prazo a que ela não tem direito não aparece (UNI-REQ-0270), a não ser que
/// ela já tenha recorrido nele; o que o sistema ainda não sabe responder aparece com o impedimento.
/// </summary>
public sealed class ListaDosRecursosDaInscricao(
    LeituraDosResultadosRecorriveis resultados, IRecursosApresentados recursos, DireitoDaPessoaDeRecorrer direito, TimeProvider relogio)
{
    public async Task<Result<IReadOnlyList<RecursoDaInscricaoDto>>> ListarAsync(Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        Result<IReadOnlyList<ResultadoRecorrivel>> recorriveis = await resultados
            .ListarAsync(inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (recorriveis.IsFailure)
        {
            return Result<IReadOnlyList<RecursoDaInscricaoDto>>.Failure(recorriveis.Error!);
        }

        return Result<IReadOnlyList<RecursoDaInscricaoDto>>.Success(
            await DaPessoaAsync(inscricao, recorriveis.Value!, cancellationToken).ConfigureAwait(false));
    }

    private async Task<List<RecursoDaInscricaoDto>> DaPessoaAsync(
        Inscricao inscricao, IReadOnlyList<ResultadoRecorrivel> recorriveis, CancellationToken cancellationToken)
    {
        Dictionary<Guid, RecursoApresentado> apresentados = (await recursos.ListarDaInscricaoAsync(inscricao.Id, cancellationToken).ConfigureAwait(false))
            .ToDictionary(static recurso => recurso.PrazoDeRecursoId);
        List<RecursoDaInscricaoDto> lista = [];
        foreach (ResultadoRecorrivel resultado in recorriveis)
        {
            Result<IReadOnlyList<DecisaoContestada>> contestaveis = await direito.ConferirAsync(resultado, inscricao, cancellationToken).ConfigureAwait(false);
            RecursoApresentado? apresentado = apresentados.GetValueOrDefault(resultado.Prazo.Id);
            if (apresentado is not null || !SemDireito(contestaveis))
            {
                lista.Add(Montar(resultado, apresentado, contestaveis, relogio.GetUtcNow()));
            }
        }

        return lista;
    }

    private static bool SemDireito(Result<IReadOnlyList<DecisaoContestada>> contestaveis) =>
        contestaveis.Error?.Code is RecursoErrorCodes.NaoParticipouDoResultado or RecursoErrorCodes.ResultadoNaoDesfavoravel;

    private static RecursoDaInscricaoDto Montar(
        ResultadoRecorrivel resultado, RecursoApresentado? apresentado, Result<IReadOnlyList<DecisaoContestada>> contestaveis, DateTimeOffset agora)
    {
        DomainError? impedimento = RecusasDoRecursoApresentado.DoPrazo(resultado.Prazo, agora).Select(static recusa => recusa.Error).FirstOrDefault() ?? contestaveis.Error;

        return new RecursoDaInscricaoDto(
            resultado.Prazo.Id,
            new(resultado.Ato.TipoCodigo, resultado.Ato.TipoNome, resultado.Ato.CicloDaPublicacao, resultado.Ato.PublicadoEm),
            resultado.PrazoParaExibir(),
            Decisoes(resultado, contestaveis.IsSuccess ? contestaveis.Value! : [], apresentado?.DecisoesAtuais() ?? []),
            apresentado is null ? null : new(apresentado.VersaoAtual.Numero, apresentado.ApresentadoEm, apresentado.VersaoAtual.ApresentadaEm),
            PodeApresentar: impedimento is null && apresentado is null,
            PodeAlterar: impedimento is null && apresentado is not null,
            impedimento is null ? null : new(impedimento.Code, impedimento.Message));
    }

    private static IReadOnlyList<DecisaoContestavelDto> Decisoes(
        ResultadoRecorrivel resultado, IReadOnlyList<DecisaoContestada> contestaveis, IReadOnlyList<DecisaoContestada> contestadas) =>
    [
        .. contestaveis.Union(contestadas).Select(decisao => new DecisaoContestavelDto(
            ProjecaoDoRecurso.Decisao(decisao), decisao.TipoDeDecisao.Rotulo(), resultado.NomeDo(decisao.Lugar), contestadas.Contains(decisao))),
    ];
}
