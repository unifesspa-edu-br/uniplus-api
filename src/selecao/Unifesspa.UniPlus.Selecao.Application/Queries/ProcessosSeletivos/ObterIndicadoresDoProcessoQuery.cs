namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;

using DTOs;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

using Wolverine.Attributes;

public sealed record ObterIndicadoresDoProcessoQuery(Guid ProcessoSeletivoId) : IQuery<Result<IndicadoresDoProcessoDto>>;

public static class ObterIndicadoresDoProcessoQueryHandler
{
    [NonTransactional]
    public static async Task<Result<IndicadoresDoProcessoDto>> Handle(
        ObterIndicadoresDoProcessoQuery consulta,
        AcessoAoAcompanhamentoDoProcesso acessoAoProcesso,
        IIndicadoresDoProcessoReader leitor,
        DescricaoDosRascunhos descricaoDosRascunhos,
        TimeProvider relogio,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        ValidarDependencias(acessoAoProcesso, leitor, descricaoDosRascunhos, relogio);

        Result<EstadoDoProcesso> estado = await acessoAoProcesso.ObterEstadoPermitidoAsync(
            consulta.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (estado.IsFailure)
            return Result<IndicadoresDoProcessoDto>.Failure(estado.Error!);

        return await MontarRespostaAsync(
            consulta.ProcessoSeletivoId, estado.Value!, leitor, descricaoDosRascunhos, relogio.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);
    }

    private static void ValidarDependencias(
        AcessoAoAcompanhamentoDoProcesso acessoAoProcesso,
        IIndicadoresDoProcessoReader leitor,
        DescricaoDosRascunhos descricaoDosRascunhos,
        TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(acessoAoProcesso);
        ArgumentNullException.ThrowIfNull(leitor);
        ArgumentNullException.ThrowIfNull(descricaoDosRascunhos);
        ArgumentNullException.ThrowIfNull(relogio);
    }

    private static async Task<Result<IndicadoresDoProcessoDto>> MontarRespostaAsync(
        Guid processoSeletivoId,
        EstadoDoProcesso estado,
        IIndicadoresDoProcessoReader leitor,
        DescricaoDosRascunhos descricaoDosRascunhos,
        DateTimeOffset consultadoEm,
        CancellationToken cancellationToken)
    {
        ContagensDoProcesso contagens = estado.EstaEmRascunho
            ? new ContagensDoProcesso(0, 0, 0)
            : await leitor.LerAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);

        Result<string> descricao = await descricaoDosRascunhos
            .ObterAsync(processoSeletivoId, estado.EstaEmRascunho, consultadoEm, cancellationToken).ConfigureAwait(false);
        return descricao.IsFailure
            ? Result<IndicadoresDoProcessoDto>.Failure(descricao.Error!)
            : Result<IndicadoresDoProcessoDto>.Success(CriarDto(processoSeletivoId, consultadoEm, contagens, descricao.Value!));
    }

    private static IndicadoresDoProcessoDto CriarDto(
        Guid processoSeletivoId,
        DateTimeOffset consultadoEm,
        ContagensDoProcesso contagens,
        string descricaoRascunhos)
    {
        IndicadorDoProcessoDto[] itens =
        [
            CriarIndicador(CodigoIndicadorDoProcesso.Inscricoes, contagens.Inscricoes),
            CriarIndicador(CodigoIndicadorDoProcesso.Inscritos, contagens.Inscritos),
            CriarIndicador(CodigoIndicadorDoProcesso.Rascunhos, contagens.Rascunhos, descricaoRascunhos),
        ];
        return new(processoSeletivoId, consultadoEm, itens, null!);
    }

    private static IndicadorDoProcessoDto CriarIndicador(CodigoIndicadorDoProcesso indicador, long valor, string? descricao = null) =>
        new(indicador.Codigo(), valor, indicador.Rotulo(), descricao ?? indicador.Descricao()!);
}
