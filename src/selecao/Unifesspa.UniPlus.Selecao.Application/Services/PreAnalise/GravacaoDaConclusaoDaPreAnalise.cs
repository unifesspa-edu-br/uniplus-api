namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class GravacaoDaConclusaoDaPreAnalise(
    IAvaliacoesDaConvocacaoRepository avaliacoes, IRascunhosDaConferenciaRepository rascunhos, IUnitOfWork unidade)
{
    private const string NumeroJaUsado = "ux_conclusoes_da_pre_analise_numero";

    internal async Task<string?> VersaoDasMarcacoesAsync(AvaliacaoDaConvocacao avaliacao, CancellationToken cancellationToken) =>
        (await rascunhos.LerAsync(avaliacao.AtribuicaoVigenteId!.Value, cancellationToken).ConfigureAwait(false))?.Versao;

    internal async Task<Result<ConclusaoDaPreAnalise>> GravarAsync(CadastroLiberado cadastro, ConclusaoPreparada preparada,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ConclusaoDaPreAnalise? ultima = await avaliacoes
            .ObterUltimaConclusaoAsync(cadastro.Avaliacao.Id, cancellationToken).ConfigureAwait(false);
        Result<ConclusaoDaPreAnalise> concluida = cadastro.Avaliacao.ConcluirPreAnalise(
            cadastro.Designacao, preparada.Cifrada, preparada.Comprovantes, ultima, instante);
        return concluida.IsFailure ? concluida : await SalvarAsync(concluida.Value!, cancellationToken).ConfigureAwait(false);
    }

    // A rota tem chave de idempotência: o conflito vira recusa aqui, e o que não se salvou é descartado para a gravação
    // automática não o repetir (ADR-0119).
    private async Task<Result<ConclusaoDaPreAnalise>> SalvarAsync(ConclusaoDaPreAnalise conclusao, CancellationToken cancellationToken)
    {
        avaliacoes.AdicionarConclusao(conclusao);
        try
        {
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            // A conclusão passa a ser o registro do que se salvou aos poucos, que deixa de existir na mesma transação.
            await rascunhos.ApagarDaAvaliacaoAsync(conclusao.AvaliacaoId, cancellationToken).ConfigureAwait(false);
            return Result<ConclusaoDaPreAnalise>.Success(conclusao);
        }
        catch (Exception excecao) when (AlteradoAoMesmoTempo(excecao))
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result<ConclusaoDaPreAnalise>.Failure(AvaliacaoDaConvocacaoErrors.PrecondicaoFalhou());
        }
    }

    private static bool AlteradoAoMesmoTempo(Exception excecao) => OptimisticConcurrencyViolation.Is(excecao) ||
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) is NumeroJaUsado;
}
