namespace Unifesspa.UniPlus.Selecao.Application.Services.ApontamentosDaClassificacao;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ClassificacaoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class RegistroDoApontamentoDeErro(ConferenciaDaVersaoDoAto conferenciaDaVersao, ConferenciaDoApontamento conferencia,
    IVerificadorDeAcesso verificador, GravacaoDoApontamento gravacao) : IRegistroDoApontamentoDeErro
{
    public async Task<Result<ReciboDoApontamentoDto>> RegistrarAsync(ApontarErroNaClassificacaoCommand command, DateTimeOffset instante, CancellationToken ct)
    {
        List<FieldError> recusas = RecusasDaDeclaracao(command);
        CalculoDaClassificacao? calculo = await ConferirAsync(command, instante, recusas, ct).ConfigureAwait(false);
        await ConferirDesignacaoAsync(command, recusas, ct).ConfigureAwait(false);
        return recusas.Count > 0 || calculo is null
            ? Result<ReciboDoApontamentoDto>.ValidationFailure(recusas)
            : Result<ReciboDoApontamentoDto>.Success(await gravacao.GravarAsync(command, calculo, instante, ct).ConfigureAwait(false));
    }

    private static List<FieldError> RecusasDaDeclaracao(ApontarErroNaClassificacaoCommand command) =>
        command.CalculoId == Guid.Empty
            ? [.. command.Pedido.RecusasDaDeclaracao(), ConferenciaDoCalculoDaBanca.InformadoInvalido]
            : [.. command.Pedido.RecusasDaDeclaracao()];

    // Com outra versão em vigor, o cálculo e a pessoa seriam conferidos contra um edital que não é o do acesso decidido.
    private async Task<CalculoDaClassificacao?> ConferirAsync(
        ApontarErroNaClassificacaoCommand command, DateTimeOffset instante, List<FieldError> recusas, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> versao = await conferenciaDaVersao
            .ConferirAsync(command.AtoAutorizado, command.ProcessoSeletivoId, instante, ct).ConfigureAwait(false);
        if (versao.IsFailure)
        {
            recusas.Add(new(null, versao.Error!));
            return null;
        }
        ApontamentoConferido conferido = await conferencia.ConferirAsync(command, versao.Value!, ct).ConfigureAwait(false);
        recusas.AddRange(conferido.Recusas);
        return conferido.Calculo;
    }

    private async Task ConferirDesignacaoAsync(ApontarErroNaClassificacaoCommand command, List<FieldError> recusas, CancellationToken ct)
    {
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, command.AtoAutorizado, command.ProcessoSeletivoId,
            PermissaoSelecao.InscricoesEmitirParecerDeClassificacao.Requisito, ct).ConfigureAwait(false))
            recusas.Add(new(null, AtoAutorizadoDaBanca.DesignacaoMudou));
    }
}
