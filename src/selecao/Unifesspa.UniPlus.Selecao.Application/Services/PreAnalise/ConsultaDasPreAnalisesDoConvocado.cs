namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// As pré-análises da pessoa convocada, com o que impede devolver cada uma agora. Não traz o que foi conferido, o que foi pedido nem
/// quem pré-analisou.
/// </summary>
public sealed class ConsultaDasPreAnalisesDoConvocado(PreAnalisesDoConvocado preAnalises,
    ConferenciaDaDevolucaoDaPreAnalise conferencia, FormulariosDaPreAnaliseParaDevolver formularios, TimeProvider relogio)
{
    internal async Task<Result<IReadOnlyList<PreAnaliseDoConvocadoDto>>> ListarAsync(
        ListarPreAnalisesDoConvocadoQuery query, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<PreAnaliseDoConvocadoEncontrada>> lidas = await preAnalises.ListarAsync(
            query.AtoAutorizado, query.ProcessoSeletivoId, query.AvaliacaoId, cancellationToken).ConfigureAwait(false);
        return lidas.IsFailure
            ? Result<IReadOnlyList<PreAnaliseDoConvocadoDto>>.ValidationFailure(lidas.Errors)
            : await DescreverAsync(query.AtoAutorizado, lidas.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<PreAnaliseDoConvocadoDto>>> DescreverAsync(AtoAutorizadoDaBanca ato,
        IReadOnlyList<PreAnaliseDoConvocadoEncontrada> lidas, CancellationToken cancellationToken)
    {
        DateTimeOffset instante = relogio.GetUtcNow();
        List<PreAnaliseDoConvocadoDto> itens = [];
        foreach (PreAnaliseDoConvocadoEncontrada preAnalise in lidas)
        {
            Result<PreAnaliseDoConvocadoDto> item = await ItemAsync(ato, preAnalise, instante, cancellationToken).ConfigureAwait(false);
            if (item.IsFailure)
            {
                return Result<IReadOnlyList<PreAnaliseDoConvocadoDto>>.Failure(item.Error!);
            }

            itens.Add(item.Value!);
        }

        return Result<IReadOnlyList<PreAnaliseDoConvocadoDto>>.Success(itens);
    }

    private async Task<Result<PreAnaliseDoConvocadoDto>> ItemAsync(AtoAutorizadoDaBanca ato,
        PreAnaliseDoConvocadoEncontrada preAnalise, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<SituacaoDaPreAnaliseParaDevolver> situacao = await conferencia
            .LerAsync(ato, preAnalise, instante, cancellationToken).ConfigureAwait(false);
        if (situacao.IsFailure)
        {
            return Result<PreAnaliseDoConvocadoDto>.Failure(situacao.Error!);
        }

        DomainError? encerrada = await conferencia.RecusaDaEncerradaAsync(ato, preAnalise, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FormularioDaDevolucaoDto> conferidos = await formularios.DescreverAsync(
            situacao.Value!.Formularios, preAnalise.Cadastro.Encaminhamento, instante, cancellationToken).ConfigureAwait(false);
        return Result<PreAnaliseDoConvocadoDto>.Success(Item(
            preAnalise, situacao.Value, encerrada is null ? situacao.Value.Recusas : [encerrada], conferidos));
    }

    private static PreAnaliseDoConvocadoDto Item(PreAnaliseDoConvocadoEncontrada preAnalise, SituacaoDaPreAnaliseParaDevolver situacao,
        IReadOnlyList<DomainError> recusas, IReadOnlyList<FormularioDaDevolucaoDto> conferidos) =>
        new(preAnalise.Cadastro.Avaliacao.Id,
            preAnalise.BancaNome,
            RevisaoDoCadastro.ETagDe(preAnalise.Cadastro.VersaoDaAvaliacao, [], escolhaDaListaId: null),
            [.. recusas.Select(static recusa => new ImpedimentoDoAtoDto(recusa.Code, recusa.Message))],
            conferidos)
        {
            Situacao = situacao.Conclusao is null ? null : SituacaoDaPreAnalise.Concluida.Codigo(),
            ConcluidaEm = situacao.Conclusao?.ConcluidaEm,
        };
}
