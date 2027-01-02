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
    /// <remarks>Recebe as portas prontas, para o filtro da rota decidir sem construir o serviço.</remarks>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public static async Task<ResultadoDoAcesso> DecidirAsync(IVerificadorDeAcesso verificador, ItemDaChamada itens,
        IUnidadeDaFaseNaVersaoVigente fases, Guid processoId, Guid chamadaId, Guid produtoId, CancellationToken cancellationToken) =>
        (await AvaliarAsync(verificador, itens, fases, processoId, chamadaId, produtoId, cancellationToken).ConfigureAwait(false)).Acesso;

    /// <summary>A mesma decisão de <see cref="DecidirAsync"/>, com a recusa que o comando devolve.</summary>
    /// <returns>A fase da versão vigente em que o acesso foi decidido.</returns>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal async Task<Result<Guid>> ExigirAsync(Guid processoId, Guid chamadaId, Guid produtoId, CancellationToken cancellationToken)
    {
        (UnidadeDaFase? fase, ResultadoDoAcesso acesso) = await AvaliarAsync(
            verificador, itens, fases, processoId, chamadaId, produtoId, cancellationToken).ConfigureAwait(false);

        return acesso == ResultadoDoAcesso.Permitido
            ? Result<Guid>.Success(fase!.FaseId)
            : Result<Guid>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, ResultadoDaChamadaErrors.NaoEncontrado()));
    }

    // Sem fase não há unidade em que decidir, e o verificador não é consultado nem registra.
    private static async Task<(UnidadeDaFase? Fase, ResultadoDoAcesso Acesso)> AvaliarAsync(IVerificadorDeAcesso verificador,
        ItemDaChamada itens, IUnidadeDaFaseNaVersaoVigente fases, Guid processoId, Guid chamadaId, Guid produtoId, CancellationToken cancellationToken)
    {
        UnidadeDaFase? fase = await FaseAsync(itens, fases, processoId, chamadaId, produtoId, cancellationToken).ConfigureAwait(false);
        ResultadoDoAcesso acesso = await AcessoAoProcesso.ExigirNaUnidadeDaFaseAsync(
            verificador, fase, processoId, PermissaoSelecao.DocumentosDaFasePublicar.Requisito, cancellationToken).ConfigureAwait(false);

        return (fase, acesso);
    }

    private static async Task<UnidadeDaFase?> FaseAsync(ItemDaChamada itens, IUnidadeDaFaseNaVersaoVigente fases,
        Guid processoId, Guid chamadaId, Guid produtoId, CancellationToken cancellationToken)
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
