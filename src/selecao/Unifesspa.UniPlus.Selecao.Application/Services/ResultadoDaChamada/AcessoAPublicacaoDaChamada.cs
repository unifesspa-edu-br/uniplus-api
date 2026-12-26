namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Decide quem publica o resultado de uma chamada: quem tem a permissão de publicar os documentos da fase na unidade que a conduz na
/// versão vigente (ADR-0159). O item é o da versão que a chamada fixou, e a fase dele se encontra na vigente pela chave do item.
/// </summary>
/// <remarks>
/// O processo, a chamada ou o item que não existe, a fase que a versão vigente não tem e a falta de permissão têm a mesma recusa, para a
/// resposta não dizer a quem não pode publicar o que existe.
/// </remarks>
public sealed class AcessoAPublicacaoDaChamada(ItemDaChamada itens, IUnidadeDaFaseNaVersaoVigente fases, IVerificadorDeAcesso verificador)
{
    /// <summary>Decide o pedido e registra a negativa pela política de registro de acessos.</summary>
    /// <returns>A fase da versão vigente em que o acesso foi decidido.</returns>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal async Task<Result<Guid>> ExigirAsync(Guid processoId, Guid chamadaId, Guid produtoId, CancellationToken cancellationToken)
    {
        // Sem fase não há unidade em que decidir, e nada se consulta nem se registra.
        if (await FaseAsync(processoId, chamadaId, produtoId, cancellationToken).ConfigureAwait(false) is not { } fase)
        {
            return Result<Guid>.Failure(ResultadoDaChamadaErrors.NaoEncontrado());
        }

        ResultadoDoAcesso acesso = await verificador
            .ExigirAsync(PermissaoSelecao.DocumentosDaFasePublicar.Requisito, AcessoAoProcesso.ResourceDaFase(fase, processoId), cancellationToken)
            .ConfigureAwait(false);

        return acesso == ResultadoDoAcesso.Permitido
            ? Result<Guid>.Success(fase.FaseId)
            : Result<Guid>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, ResultadoDaChamadaErrors.NaoEncontrado()));
    }

    private async Task<UnidadeDaFase?> FaseAsync(Guid processoId, Guid chamadaId, Guid produtoId, CancellationToken cancellationToken)
    {
        Result<IdentidadeDoItemDoEdital?> item = await itens.LocalizarAsync(processoId, chamadaId, produtoId, cancellationToken).ConfigureAwait(false);
        if (item.IsFailure)
        {
            // Responder que não existe esconderia o defeito de uma versão que existe.
            throw new InvalidOperationException($"A versão do edital fixada na chamada {chamadaId} não pôde ser lida ({item.Error!.Code}).");
        }

        return item.Value is { } identidade
            ? NaVigente(await fases.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false), identidade)
            : null;
    }

    private static UnidadeDaFase? NaVigente(IReadOnlyList<FaseDaVersaoPublicada> daVigente, IdentidadeDoItemDoEdital item) =>
        daVigente.FirstOrDefault(fase => fase.ContemOLugarDe(item.Chave)) is { } fase ? UnidadeDaFase.Da(fase) : null;
}
