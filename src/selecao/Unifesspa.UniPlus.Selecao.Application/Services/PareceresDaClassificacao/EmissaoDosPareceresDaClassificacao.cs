namespace Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ClassificacaoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class EmissaoDosPareceresDaClassificacao(ConferenciaDaVersaoDoAto conferenciaDaVersao, ConferenciaDoParecer conferencia,
    IVerificadorDeAcesso verificador, GravacaoDosPareceres gravacao) : IEmissaoDosPareceresDaClassificacao
{
    public async Task<Result<ReciboDosPareceresDto>> EmitirAsync(EmitirPareceresDaClassificacaoCommand command, DateTimeOffset instante, CancellationToken ct)
    {
        List<FieldError> recusas = RecusasDaDeclaracao(command);
        if (command.Pedido.Inscricoes.Ids.Count > InscricoesDoPedidoDeParecer.Limite)
            return Result<ReciboDosPareceresDto>.ValidationFailure(recusas);
        ParecerConferido? conferido = await ConferirAsync(command, instante, recusas, ct).ConfigureAwait(false);
        await ConferirDesignacaoAsync(command, recusas, ct).ConfigureAwait(false);
        return recusas.Count > 0 || conferido is null
            ? Result<ReciboDosPareceresDto>.ValidationFailure(recusas)
            : Result<ReciboDosPareceresDto>.Success(await gravacao.GravarAsync(command, conferido, instante, ct).ConfigureAwait(false));
    }

    private static List<FieldError> RecusasDaDeclaracao(EmitirPareceresDaClassificacaoCommand command) =>
        command.CalculoId == Guid.Empty
            ? [.. command.Pedido.RecusasDaDeclaracao(), ConferenciaDoCalculoDaBanca.InformadoInvalido]
            : [.. command.Pedido.RecusasDaDeclaracao()];

    // Com outra versão em vigor, o cálculo, o motivo e as inscrições seriam conferidos contra um edital que não é o do acesso decidido.
    private async Task<ParecerConferido?> ConferirAsync(
        EmitirPareceresDaClassificacaoCommand command, DateTimeOffset instante, List<FieldError> recusas, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> versao = await conferenciaDaVersao
            .ConferirAsync(command.AtoAutorizado, command.ProcessoSeletivoId, instante, ct).ConfigureAwait(false);
        if (versao.IsFailure)
        {
            recusas.Add(new(null, versao.Error!));
            return null;
        }
        ParecerConferido conferido = await conferencia.ConferirAsync(command, versao.Value!, ct).ConfigureAwait(false);
        recusas.AddRange(conferido.Recusas);
        return conferido;
    }

    private async Task ConferirDesignacaoAsync(EmitirPareceresDaClassificacaoCommand command, List<FieldError> recusas, CancellationToken ct)
    {
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, command.AtoAutorizado, command.ProcessoSeletivoId,
            PermissaoSelecao.InscricoesEmitirParecerDeClassificacao.Requisito, ct).ConfigureAwait(false))
            recusas.Add(new(null, AtoAutorizadoDaBanca.DesignacaoMudou));
    }
}
