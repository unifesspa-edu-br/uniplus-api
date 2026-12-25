namespace Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// O começo de toda mudança na composição de uma banca: confere a permissão antes de ler, abre a composição com a banca bloqueada até o fim
/// da transação e recusa a banca encerrada.
/// </summary>
/// <remarks>
/// O encerramento bloqueia a mesma banca. Por isso a situação dela é lida depois do bloqueio: quem esperou um encerramento já o encontra.
/// </remarks>
public sealed class ComposicaoDaBancaSobTrava(IVerificadorDeAcesso verificador, IUnidadeDasBancasNaVersaoVigente fases,
    BloqueioDasBancasParalelas paralelas, IComposicaoDaBancaRepository composicoes, ICadastroDaBancaRepository cadastros)
{
    /// <summary>Abre a composição para incluir ou retirar quem ainda está em montagem.</summary>
    /// <param name="naoEncontrado">A recusa de quem não tem a permissão ou informa uma banca que não está no lugar.</param>
    internal Task<Result<ComposicaoDaBanca>> AbrirEmMontagemAsync(BancaNoLugar banca, DomainError naoEncontrado, CancellationToken cancellationToken) =>
        AbrirAsync(banca, naoEncontrado, () => composicoes.ObterParaAlterarComposicaoEmMontagemAsync(
            banca.ProcessoId, banca.FaseId, banca.EtapaId, banca.BancaId, cancellationToken), cancellationToken);

    /// <summary>Abre a composição para mudar as designações e as substituições registradas.</summary>
    /// <param name="naoEncontrado">A recusa de quem não tem a permissão ou informa uma banca que não está no lugar.</param>
    internal Task<Result<ComposicaoDaBanca>> AbrirDesignacoesAsync(BancaNoLugar banca, DomainError naoEncontrado, CancellationToken cancellationToken) =>
        AbrirAsync(banca, naoEncontrado, () => ObterDesignacoesAsync(banca, cancellationToken), cancellationToken);

    /// <summary>Abre a composição com a banca e as paralelas a ela bloqueadas, para conferir o que as mesmas pessoas fazem nas outras.</summary>
    /// <param name="naoEncontrado">A recusa de quem não tem a permissão ou informa uma banca que não está no lugar.</param>
    internal Task<Result<ComposicaoDaBanca>> AbrirDesignacoesComAsParalelasAsync(
        BancaNoLugar banca, DomainError naoEncontrado, CancellationToken cancellationToken) =>
        AbrirAsync(banca, naoEncontrado, async () =>
        {
            await paralelas.BloquearAsync(banca.ProcessoId, banca.BancaId, cancellationToken).ConfigureAwait(false);
            return await ObterDesignacoesAsync(banca, cancellationToken).ConfigureAwait(false);
        }, cancellationToken);

    private Task<ComposicaoDaBanca?> ObterDesignacoesAsync(BancaNoLugar banca, CancellationToken cancellationToken) =>
        composicoes.ObterParaAlterarDesignacoesESubstituicoesAsync(
            banca.ProcessoId, banca.FaseId, banca.EtapaId, banca.BancaId, cancellationToken);

    private async Task<Result<ComposicaoDaBanca>> AbrirAsync(BancaNoLugar banca, DomainError naoEncontrado,
        Func<Task<ComposicaoDaBanca?>> obterComBloqueio, CancellationToken cancellationToken)
    {
        Result permitido = await AcessoAoProcesso.ExigirNaBancaAsync((verificador, fases), banca.ParaOAcesso(), PermissaoSelecao.BancasDesignar,
            naoEncontrado, cancellationToken).ConfigureAwait(false);
        if (permitido.IsFailure) { return Result<ComposicaoDaBanca>.Failure(permitido.Error!); }

        ComposicaoDaBanca? composicao = await obterComBloqueio().ConfigureAwait(false);
        if (composicao is null) { return Result<ComposicaoDaBanca>.Failure(naoEncontrado); }

        DomainError? encerrada = await RecusaDaBancaEncerrada
            .LerAsync(cadastros, banca.ProcessoId, banca.BancaId, cancellationToken).ConfigureAwait(false);
        return encerrada is null ? Result<ComposicaoDaBanca>.Success(composicao) : Result<ComposicaoDaBanca>.Failure(encerrada);
    }
}
