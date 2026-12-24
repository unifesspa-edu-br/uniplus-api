namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Confere, com os bloqueios já tomados (<see cref="TravasDaAgenda"/>), se o acesso que a rota deu ainda vale para gravar: primeiro a
/// designação na banca, para quem depende dela, e depois a versão vigente da configuração. A primeira recusa interrompe o pedido.
/// </summary>
/// <remarks>Quem entrou por agendar pela unidade e indicar a banca não depende de designação, e só a versão é conferida.</remarks>
public sealed class AcessoAAgendaSobTrava(IVerificadorDeAcesso verificador, IProcessoSeletivoRepository processos)
{
    internal async Task<DomainError?> RecusaAsync(
        AcessoAAgendaDasBancas acesso, Guid processoId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        await AindaDesignadaAsync(acesso, processoId, cancellationToken).ConfigureAwait(false)
            ? await ConfiguracaoDaBancaDoAto.RecusaDaVersaoAsync(processos, acesso.Ato, processoId, instante, cancellationToken).ConfigureAwait(false)
            : AtoAutorizadoDaBanca.DesignacaoMudou;

    private async Task<bool> AindaDesignadaAsync(AcessoAAgendaDasBancas acesso, Guid processoId, CancellationToken cancellationToken) =>
        acesso.PermissaoPelaDesignacao is not { } permissao || await DesignacaoSobTrava
            .ConferirAsync(verificador, acesso.Ato, processoId, permissao, cancellationToken).ConfigureAwait(false);
}
