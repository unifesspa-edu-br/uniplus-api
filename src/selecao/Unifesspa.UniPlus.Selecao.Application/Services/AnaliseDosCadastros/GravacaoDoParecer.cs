namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Grava o parecer preparado no cadastro que passou pelas conferências sob os bloqueios.</summary>
public sealed class GravacaoDoParecer(
    IAvaliacoesDaConvocacaoRepository avaliacoes, IRascunhosDaConferenciaRepository rascunhos, IUnitOfWork unidade)
{
    private const string NumeroJaUsado = "ux_pareceres_da_banca_avaliacao_numero";
    private const string ParecerJaSubstituido = "ux_pareceres_da_banca_substituido";

    /// <param name="cadastro">O cadastro que passou pelas conferências.</param>
    /// <param name="preparado">O parecer já conferido e cifrado.</param>
    /// <param name="comprovantes">Os comprovantes de todos os envios de que a leitura do cadastro saiu.</param>
    /// <param name="instante">O instante do registro.</param>
    /// <param name="cancellationToken">Interrompe a gravação.</param>
    internal async Task<Result<ParecerDaBanca>> GravarAsync(CadastroLiberado cadastro, ParecerPreparado preparado,
        IReadOnlyCollection<Guid> comprovantes, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (preparado.RepeteOVigente)
        {
            return Result<ParecerDaBanca>.Failure(ParecerDaBancaErrors.Repetido());
        }

        Result<ParecerDaBanca> concluido = cadastro.Avaliacao.Concluir(
            cadastro.Designacao, preparado.Conferido, preparado.Cifrado, comprovantes, preparado.UltimoParecer, instante);
        return concluido.IsFailure ? concluido : await SalvarAsync(concluido.Value!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A versão das marcações salvas de quem está com o cadastro; nula quando não há marcação salva.</summary>
    internal async Task<string?> VersaoDasMarcacoesAsync(Guid? atribuicaoId, CancellationToken cancellationToken) =>
        atribuicaoId is { } atribuicao ? (await rascunhos.LerAsync(atribuicao, cancellationToken).ConfigureAwait(false))?.Versao : null;

    // A rota tem chave de idempotência: o conflito vira recusa aqui, e o que não se salvou é descartado para a gravação
    // automática não o repetir (ADR-0119).
    internal async Task<Result<ParecerDaBanca>> SalvarAsync(ParecerDaBanca parecer, CancellationToken cancellationToken)
    {
        avaliacoes.AdicionarParecer(parecer);
        try
        {
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            // O parecer passa a ser o registro das marcações: o que foi salvo aos poucos deixa de existir na mesma transação.
            await rascunhos.ApagarDaAvaliacaoAsync(parecer.AvaliacaoId, cancellationToken).ConfigureAwait(false);
            return Result<ParecerDaBanca>.Success(parecer);
        }
        catch (Exception excecao) when (AlteradoAoMesmoTempo(excecao))
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result<ParecerDaBanca>.Failure(AvaliacaoDaConvocacaoErrors.PrecondicaoFalhou());
        }
    }

    private static bool AlteradoAoMesmoTempo(Exception excecao) => OptimisticConcurrencyViolation.Is(excecao) ||
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) is NumeroJaUsado or ParecerJaSubstituido;
}
