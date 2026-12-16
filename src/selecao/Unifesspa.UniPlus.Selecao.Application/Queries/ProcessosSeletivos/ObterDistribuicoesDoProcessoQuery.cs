namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Wolverine.Attributes;

public sealed record ObterDistribuicoesDoProcessoQuery(Guid ProcessoSeletivoId) : IQuery<Result<DistribuicoesDoProcessoDto>>;

public static class ObterDistribuicoesDoProcessoQueryHandler
{
    [NonTransactional]
    public static async Task<Result<DistribuicoesDoProcessoDto>> Handle(
        ObterDistribuicoesDoProcessoQuery consulta, AcessoAoAcompanhamentoDoProcesso acesso,
        LeituraDaGradeDoProcesso leituraDaGrade, IDistribuicoesDoProcessoReader leitor,
        IOfertaCursoReader ofertas, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        ValidarDependencias(acesso, leituraDaGrade, leitor, ofertas, relogio);
        Result<EstadoDoProcesso> estado = await acesso.ObterEstadoPermitidoAsync(consulta.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (estado.IsFailure)
            return Result<DistribuicoesDoProcessoDto>.Failure(estado.Error!);
        Result<GradeDeInscricoesDoProcesso> grade = await leituraDaGrade.LerAsync(consulta.ProcessoSeletivoId, estado.Value!, cancellationToken).ConfigureAwait(false);
        if (grade.IsFailure)
            return Result<DistribuicoesDoProcessoDto>.Failure(grade.Error!);
        return await MontarRespostaAsync(consulta.ProcessoSeletivoId, estado.Value!, grade.Value!, leitor, ofertas, relogio, cancellationToken).ConfigureAwait(false);
    }

    private static void ValidarDependencias(AcessoAoAcompanhamentoDoProcesso acesso, LeituraDaGradeDoProcesso grade,
        IDistribuicoesDoProcessoReader leitor, IOfertaCursoReader ofertas, TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(grade);
        ArgumentNullException.ThrowIfNull(leitor);
        ArgumentNullException.ThrowIfNull(ofertas);
        ArgumentNullException.ThrowIfNull(relogio);
    }

    private static async Task<Result<DistribuicoesDoProcessoDto>> MontarRespostaAsync(
        Guid id, EstadoDoProcesso estado, GradeDeInscricoesDoProcesso grade, IDistribuicoesDoProcessoReader leitor,
        IOfertaCursoReader ofertas, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ContagensDasDistribuicoes contagens = estado.SemVersaoPublicada
            ? new ContagensDasDistribuicoes(0, [])
            : await leitor.LerAsync(id, cancellationToken).ConfigureAwait(false);
        Guid[] ids = [.. grade.Ofertas.Select(oferta => oferta.OfertaCursoOrigemId)];
        IReadOnlyList<IdentificacaoAtualDaOferta> identificacoes = await ofertas
            .ListarIdentificacoesAtuaisPorIdsAsync(ids, cancellationToken).ConfigureAwait(false);
        return Result<DistribuicoesDoProcessoDto>.Success(
            MontadorDaDistribuicaoDasInscricoes.Montar(grade, contagens, identificacoes, id, relogio.GetUtcNow()));
    }
}
