namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Grava a devolução do cadastro que passou pelas conferências sob os bloqueios.</summary>
public sealed class GravacaoDaDevolucao(IAvaliacoesDaConvocacaoRepository avaliacoes, IUnitOfWork unidade)
{
    private const string ParecerJaDevolvido = "ux_devolucoes_da_avaliacao_parecer";
    private const string VotacaoJaDevolvida = "ux_devolucoes_da_avaliacao_votacao";

    internal async Task<Result<CadastroDevolvidoDto>> GravarAsync(DevolucaoLiberada liberada, PessoaDaBanca quemDevolve,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<DevolucaoDaAvaliacao> devolvida = liberada.Avaliacao.Devolver(
            liberada.Preparada.DevolucaoId, quemDevolve, liberada.Preparada.Justificativa, instante, liberada.Decidida);
        return devolvida.IsFailure
            ? Result<CadastroDevolvidoDto>.Failure(devolvida.Error!)
            : await SalvarAsync(liberada, devolvida.Value!, cancellationToken).ConfigureAwait(false);
    }

    // A rota tem chave de idempotência: o conflito vira recusa aqui, e o que não se salvou é descartado para a gravação
    // automática não o repetir (ADR-0119).
    private async Task<Result<CadastroDevolvidoDto>> SalvarAsync(
        DevolucaoLiberada liberada, DevolucaoDaAvaliacao devolucao, CancellationToken cancellationToken)
    {
        avaliacoes.AdicionarDevolucao(devolucao);
        // A devolução sem parecer não muda valor nenhum da avaliação, e o pedido feito antes dela continuaria em dia.
        avaliacoes.RenovarVersaoDaLinha(liberada.Avaliacao);
        try
        {
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result<CadastroDevolvidoDto>.Success(Devolvido(liberada, devolucao));
        }
        catch (Exception excecao) when (AlteradoAoMesmoTempo(excecao))
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result<CadastroDevolvidoDto>.Failure(AvaliacaoDaConvocacaoErrors.PrecondicaoFalhou());
        }
    }

    private static bool AlteradoAoMesmoTempo(Exception excecao) => OptimisticConcurrencyViolation.Is(excecao) ||
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) is ParecerJaDevolvido or VotacaoJaDevolvida;

    // O devolvido volta à análise nos dois modos de decidir. A situação da entidade é a do ato individual, que daria como
    // disponível o cadastro da banca que vota, onde ninguém o assume.
    private CadastroDevolvidoDto Devolvido(DevolucaoLiberada liberada, DevolucaoDaAvaliacao devolucao) =>
        new(liberada.Avaliacao.Id, devolucao.Id, devolucao.DevolvidaEm, SituacaoDoCadastroNaBanca.EmAnalise.Codigo(),
            RevisaoDoCadastro.ETagDe(avaliacoes.ObterVersaoDaLinha(liberada.Avaliacao),
                liberada.Documentos.ComprovantesDaRevisao, liberada.Documentos.EscolhaDaListaId));
}
