namespace Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class DefinirPrazoDaManifestacaoCommandHandler
{
    /// <summary>
    /// Bloqueia o processo antes de ler: a retificação que muda a declaração ou a fase espera. A permissão é conferida de novo
    /// depois do bloqueio, porque uma retificação pode ter trocado a unidade da fase enquanto o pedido esperava.
    /// </summary>
    public static async Task<Result> Handle(
        DefinirPrazoDaManifestacaoCommand command,
        IProcessoSeletivoRepository processos,
        IVerificadorDeAcesso verificador,
        IUnidadeDaFaseNaVersaoVigente fases,
        DefinicaoDoPrazoDaManifestacao definicao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(definicao);

        await processos.TravarParaLeituraAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        ResultadoDoAcesso acesso = await AcessoAoProcesso.ExigirNaFaseAsync(
            verificador, fases, command.ProcessoSeletivoId, command.FaseId,
            PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo.Requisito, cancellationToken).ConfigureAwait(false);

        return acesso == ResultadoDoAcesso.Permitido
            ? await definicao.DefinirAsync(command, cancellationToken).ConfigureAwait(false)
            : Result.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, AcessoAoProcesso.NaoEncontrado()));
    }
}
