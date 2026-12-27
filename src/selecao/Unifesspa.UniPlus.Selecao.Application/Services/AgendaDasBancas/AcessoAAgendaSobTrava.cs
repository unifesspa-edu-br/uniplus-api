namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Confere, com os bloqueios já tomados (<see cref="TravasDaAgenda"/>), se o acesso que a rota deu ainda vale para gravar: primeiro a
/// permissão que deu o acesso, depois a versão vigente da configuração e, por último, se a banca não foi encerrada. A
/// primeira recusa interrompe o pedido.
/// </summary>
public sealed class AcessoAAgendaSobTrava(
    IVerificadorDeAcesso verificador, IProcessoSeletivoRepository processos, ICadastroDaBancaRepository cadastros)
{
    internal async Task<DomainError?> RecusaAsync(
        AcessoAAgendaDasBancas acesso, Guid processoId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, acesso.Ato, processoId, acesso.Decisao.Requisito, cancellationToken).ConfigureAwait(false))
        {
            return acesso.ComoBanca ? AtoAutorizadoDaBanca.DesignacaoMudou : new DomainError(
                AtoDaBancaErrorCodes.DesignacaoMudou, "O seu acesso a esta banca mudou antes de a operação ser registrada.");
        }

        return await ConfiguracaoDaBancaDoAto.RecusaDaVersaoAsync(processos, acesso.Ato, processoId, instante, cancellationToken).ConfigureAwait(false)
            ?? await RecusaDaBancaEncerrada.LerAsync(cadastros, processoId, acesso.Ato.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
    }
}
