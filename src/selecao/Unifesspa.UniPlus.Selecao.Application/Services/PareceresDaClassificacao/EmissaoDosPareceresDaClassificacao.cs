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
        if (command.Pedido.Inscricoes.Ids.Count > InscricoesDoPedidoDeParecer.Limite)
            return Result<ReciboDosPareceresDto>.ValidationFailure(RecusasDaDeclaracao(command));
        // Quem deixou de integrar a banca não recebe mais nada sobre o cálculo nem sobre as inscrições.
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, command.AtoAutorizado, command.ProcessoSeletivoId,
            PermissaoSelecao.InscricoesEmitirParecerDeClassificacao.Requisito, ct).ConfigureAwait(false))
            return Result<ReciboDosPareceresDto>.ValidationFailure([new(null, AtoAutorizadoDaBanca.DesignacaoMudou)]);
        List<FieldError> recusas = RecusasDaDeclaracao(command);
        ParecerDaClassificacaoConferido? conferido = await ConferirAsync(command, instante, recusas, ct).ConfigureAwait(false);
        return recusas.Count > 0 || conferido is null
            ? Result<ReciboDosPareceresDto>.ValidationFailure(recusas)
            : Result<ReciboDosPareceresDto>.Success(await gravacao.GravarAsync(command, conferido, instante, ct).ConfigureAwait(false));
    }

    private static List<FieldError> RecusasDaDeclaracao(EmitirPareceresDaClassificacaoCommand command) =>
        command.CalculoId == Guid.Empty
            ? [.. command.Pedido.RecusasDaDeclaracao(), ConferenciaDoCalculoDaBanca.InformadoInvalido]
            : [.. command.Pedido.RecusasDaDeclaracao()];

    // Com outra versão em vigor, o cálculo, o motivo e as inscrições seriam conferidos contra um edital que não é o do acesso decidido.
    private async Task<ParecerDaClassificacaoConferido?> ConferirAsync(
        EmitirPareceresDaClassificacaoCommand command, DateTimeOffset instante, List<FieldError> recusas, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> versao = await conferenciaDaVersao
            .ConferirAsync(command.AtoAutorizado, command.ProcessoSeletivoId, instante, ct).ConfigureAwait(false);
        if (versao.IsFailure)
        {
            recusas.Add(new(null, versao.Error!));
            return null;
        }
        ParecerDaClassificacaoConferido conferido = await conferencia.ConferirAsync(command, versao.Value!, ct).ConfigureAwait(false);
        recusas.AddRange(conferido.Recusas);
        return conferido;
    }
}
