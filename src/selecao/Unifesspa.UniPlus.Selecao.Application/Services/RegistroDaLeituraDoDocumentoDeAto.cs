namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Registra quem abre o documento de ato enviado para publicação, com a permissão exercida, o documento e o instante. Vale para
/// o documento enviado para uma fase e para o enviado para o processo. O PDF e o anexo do edital são feitos para o público e não
/// registram.
/// </summary>
public sealed class RegistroDaLeituraDoDocumentoDeAto(
    IVerificadorDeAcesso verificador, IUnidadeDonaDoProcesso donos, IUnidadeDaFaseNaVersaoVigente fases)
{
    /// <summary>Decide a leitura e a registra. Quem chama só emite o endereço do arquivo se o resultado for de sucesso.</summary>
    /// <param name="documento">O documento já conferido no alcance da rota.</param>
    /// <param name="faseDaRota">A fase da rota; nula na rota do processo.</param>
    /// <param name="cancellationToken">Cancela a decisão e o registro.</param>
    /// <returns>A recusa de quem não tem mais a permissão da rota.</returns>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro não foi gravado, e o endereço não pode ser emitido.</exception>
    internal async Task<Result> RegistrarAsync(DocumentoAPublicar documento, Guid? faseDaRota, CancellationToken cancellationToken)
    {
        if (documento.Finalidade != FinalidadeDoDocumento.DocumentoDeAto)
        {
            return Result.Success();
        }

        DecisaoDeAcesso? decisao = await DecidirAsync(documento.ProcessoSeletivoId, faseDaRota, cancellationToken).ConfigureAwait(false);
        if (decisao is not DecisaoPermitida permitida)
        {
            return Result.Failure(await RecusarAsync(decisao, cancellationToken).ConfigureAwait(false));
        }

        await verificador.RegistrarParaCadaAsync(permitida, ResourceTiposSelecao.DocumentoAPublicar, [documento.Id], cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private Task<DecisaoDeAcesso?> DecidirAsync(Guid processoId, Guid? faseDaRota, CancellationToken cancellationToken) =>
        faseDaRota is { } faseId
            ? DecidirNaUnidadeDaFaseAsync(processoId, faseId, cancellationToken)
            : DecidirNaUnidadeDonaAsync(processoId, cancellationToken);

    // O arquivo do ato pode trazer dado de pessoa, por isso o recurso é tratado como dado pessoal.
    private async Task<DecisaoDeAcesso?> DecidirNaUnidadeDaFaseAsync(Guid processoId, Guid faseId, CancellationToken cancellationToken) =>
        await fases.DaFaseAsync(processoId, faseId, cancellationToken).ConfigureAwait(false) is { } fase
            ? await verificador.AvaliarAsync(
                PermissaoSelecao.DocumentosDaFasePublicar.Requisito,
                AcessoAoProcesso.ResourceDaFase(fase, processoId).ComSensibilidade(ClassificacaoDeProtecao.Pessoal),
                cancellationToken).ConfigureAwait(false)
            : null;

    // O recurso mantém a classe que a permissão de publicar o processo alcança.
    private async Task<DecisaoDeAcesso?> DecidirNaUnidadeDonaAsync(Guid processoId, CancellationToken cancellationToken) =>
        await donos.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false) is { } dona
            ? await verificador.AvaliarAsync(
                PermissaoSelecao.ProcessosPublicar.Requisito, AcessoAoProcesso.ResourceDoProcesso(dona, processoId), cancellationToken).ConfigureAwait(false)
            : null;

    // Sem decisão não há unidade em que decidir: a resposta é a do processo inexistente, e não há o que registrar.
    private async Task<DomainError> RecusarAsync(DecisaoDeAcesso? decisao, CancellationToken cancellationToken)
    {
        if (decisao is null)
        {
            return AcessoAoProcesso.NaoEncontrado();
        }

        await verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        return AcessoAoProcesso.RecusaOuNaoEncontrado(decisao.Resultado, AcessoAoProcesso.NaoEncontrado());
    }
}
