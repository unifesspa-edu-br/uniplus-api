namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Passa o cadastro à pessoa designada que o assume, com os bloqueios já tomados (<see cref="TravasDoCadastro"/>).</summary>
public sealed class AssuncaoDoCadastro(IVerificadorDeAcesso verificador, IDesignacoesDeQuemAvaliaRepository designacoes,
    ConferenciaDaAssuncao conferencia, IAvaliacoesDaConvocacaoRepository avaliacoes, IUnitOfWork unidade)
{
    private const string PrimeiraAtribuicao = "ux_atribuicoes_da_avaliacao_primeira";

    public async Task<Result<CadastroAssumidoDto>> AssumirAsync(AssumirCadastroCommand pedido, PessoaDaBanca pessoa,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        DesignacaoNaBanca? designacao = await DesignacaoConferidaAsync(pedido, pessoa, instante, cancellationToken).ConfigureAwait(false);
        if (designacao is null)
        {
            return Result<CadastroAssumidoDto>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
        }

        AssuncaoConferida conferida = await conferencia.ConferirAsync(pedido, designacao, instante, cancellationToken).ConfigureAwait(false);
        return conferida is { Recusas.Count: 0, Avaliacao: { } avaliacao }
            ? await GravarAsync(avaliacao, designacao, instante, cancellationToken).ConfigureAwait(false)
            : Result<CadastroAssumidoDto>.ValidationFailure(conferida.Recusas);
    }

    private async Task<DesignacaoNaBanca?> DesignacaoConferidaAsync(AssumirCadastroCommand pedido, PessoaDaBanca pessoa,
        DateTimeOffset instante, CancellationToken cancellationToken) =>
        await DesignacaoSobTrava.ConferirAsync(verificador, pedido.AtoAutorizado, pedido.ProcessoSeletivoId,
            PermissaoSelecao.AvaliacoesAvaliar.Requisito, cancellationToken).ConfigureAwait(false)
            ? await designacoes.ObterEmExercicioAsync(pedido.AtoAutorizado.Vinculos.BancaId, pessoa, instante, cancellationToken).ConfigureAwait(false)
            : null;

    private async Task<Result<CadastroAssumidoDto>> GravarAsync(AvaliacaoDaConvocacao avaliacao, DesignacaoNaBanca designacao,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<AtribuicaoDaAvaliacao> assumida = avaliacao.Assumir(designacao, instante);
        if (assumida.IsFailure) return Result<CadastroAssumidoDto>.Failure(assumida.Error!);
        AtribuicaoDaAvaliacao atribuicao = assumida.Value!;
        avaliacoes.Adicionar(atribuicao);
        try { await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false); }
        catch (Exception excecao) when (OutraPessoaAssumiu(excecao))
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result<CadastroAssumidoDto>.Failure(AvaliacaoDaConvocacaoErrors.JaAtribuida());
        }
        return Result<CadastroAssumidoDto>.Success(new(avaliacao.Id, atribuicao.Id, atribuicao.AtribuidaEm));
    }

    // A avaliação só muda quando passa a alguém: a versão da linha alterada e a segunda primeira atribuição são a mesma disputa perdida.
    private static bool OutraPessoaAssumiu(Exception excecao) => OptimisticConcurrencyViolation.Is(excecao) ||
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) == PrimeiraAtribuicao;
}
