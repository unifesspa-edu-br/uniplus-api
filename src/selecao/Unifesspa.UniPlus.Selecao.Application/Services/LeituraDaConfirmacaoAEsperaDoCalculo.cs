namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Acha a confirmação do fim da importação das notas que ainda não tem o cálculo que ela inicia.</summary>
/// <remarks>
/// Só o item do primeiro resultado é calculado pela confirmação. Ela espera quando vale, é da versão vigente, nada impedia o cálculo quando
/// foi feita, o resultado não foi publicado e o último cálculo, se houver, é anterior a ela e partiu de outros dados. O prazo da espera é de
/// quem pergunta. Não autoriza e não trava.
/// </remarks>
public sealed class LeituraDaConfirmacaoAEsperaDoCalculo(
    LeituraDaConfirmacaoDaImportacaoDasNotas confirmacoes, LeituraDaOcorrenciaDoItem ocorrencias)
{
    /// <param name="produtoId">O item, na versão dada.</param>
    /// <param name="item">A identidade do mesmo item entre versões.</param>
    /// <param name="ultimo">O último cálculo do item; nulo quando não há nenhum.</param>
    internal async Task<Result<ConfirmacaoDaImportacaoDasNotas?>> ObterAsync(ConfiguracaoVigente vigente, Guid produtoId,
        OcorrenciaDoItemDoEdital item, UltimoCalculoDaClassificacao? ultimo, CancellationToken cancellationToken)
    {
        ConfirmacaoDaImportacaoDasNotas? confirmacao = await ObterSemCalculoAsync(
            vigente, produtoId, item.ProcessoSeletivoId, ultimo, cancellationToken).ConfigureAwait(false);
        if (confirmacao is null) return Result<ConfirmacaoDaImportacaoDasNotas?>.Success(null);
        Result<bool> publicado = await ocorrencias.JaPublicadoAsync(
            item.ProcessoSeletivoId, produtoId, vigente, cancellationToken).ConfigureAwait(false);
        return publicado.IsSuccess
            ? Result<ConfirmacaoDaImportacaoDasNotas?>.Success(publicado.Value ? null : confirmacao)
            : Result<ConfirmacaoDaImportacaoDasNotas?>.Failure(publicado.Error!);
    }

    private async Task<ConfirmacaoDaImportacaoDasNotas?> ObterSemCalculoAsync(ConfiguracaoVigente vigente, Guid produtoId,
        Guid processoSeletivoId, UltimoCalculoDaClassificacao? ultimo, CancellationToken cancellationToken)
    {
        if (PublicacaoDoResultadoDaClassificacao.ItemDoPrimeiroResultado(vigente.Configuracao) != produtoId
            || LeituraDaConfirmacaoDaImportacaoDasNotas.ExigidaEm(vigente) is not { } exigencia)
        {
            return null;
        }

        ConfirmacaoDaImportacaoDasNotas? confirmacao = await confirmacoes.ObterAQueValeAsync(
            processoSeletivoId, exigencia.EtapaProcessoId, exigencia.FimDasInscricoes, cancellationToken).ConfigureAwait(false);
        return confirmacao is { ResumoDasEntradas: not null } && confirmacao.VersaoConfiguracaoId == vigente.VersaoConfiguracaoId
            && AindaSemCalculo(confirmacao, ultimo)
            ? confirmacao
            : null;
    }

    // O cálculo gravado no instante da confirmação ou depois dela já é a resposta a ela, mesmo com outros dados; o anterior só o é quando
    // partiu dos mesmos.
    private static bool AindaSemCalculo(ConfirmacaoDaImportacaoDasNotas confirmacao, UltimoCalculoDaClassificacao? ultimo) =>
        ultimo is null || (ultimo.CalculadoEm < confirmacao.ConfirmadaEm
            && !string.Equals(ultimo.ResumoDasEntradas, confirmacao.ResumoDasEntradas, StringComparison.Ordinal));
}
