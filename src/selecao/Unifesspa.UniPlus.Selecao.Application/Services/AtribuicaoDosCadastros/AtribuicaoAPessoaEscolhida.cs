namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Passa os cadastros à pessoa que a condução da banca escolheu, todos ou nenhum, com os bloqueios já tomados
/// (<see cref="TravasDoCadastro"/>).
/// </summary>
public sealed class AtribuicaoAPessoaEscolhida(IVerificadorDeAcesso verificador, ConferenciaDaAtribuicao conferencia,
    IAvaliacoesDaConvocacaoRepository avaliacoes, IUnitOfWork unidade)
{
    internal async Task<Result<CadastrosAtribuidosDto>> AtribuirAsync(AtribuirCadastrosCommand command, AtribuicaoPreparada preparada,
        PessoaDaBanca pessoa, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, command.AtoAutorizado, command.ProcessoSeletivoId,
            PermissaoSelecao.AvaliacoesConduzir.Requisito, cancellationToken).ConfigureAwait(false))
        {
            return Result<CadastrosAtribuidosDto>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
        }

        AtribuicaoConferida conferida = await conferencia.ConferirAsync(command, preparada, instante, cancellationToken).ConfigureAwait(false);
        return conferida is { Recusas.Count: 0, Destino: { } destino } && preparada.Justificativa is { } justificativa
            ? await GravarAsync(conferida.Avaliacoes, avaliacao => avaliacao.Atribuir(destino, pessoa, justificativa, instante),
                cancellationToken).ConfigureAwait(false)
            : Result<CadastrosAtribuidosDto>.ValidationFailure(conferida.Recusas);
    }

    private async Task<Result<CadastrosAtribuidosDto>> GravarAsync(IReadOnlyList<AvaliacaoDaConvocacao> conferidas,
        Func<AvaliacaoDaConvocacao, Result<AtribuicaoDaAvaliacao>> atribuir, CancellationToken cancellationToken)
    {
        AtribuicaoDaAvaliacao[] atribuicoes = [.. conferidas.Select(avaliacao => atribuir(avaliacao).Value
            ?? throw new InvalidOperationException("A atribuição conferida é inválida."))];
        foreach (AtribuicaoDaAvaliacao atribuicao in atribuicoes) avaliacoes.Adicionar(atribuicao);
        try { await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false); }
        catch (Exception excecao) when (DisputaPeloCadastro.Perdida(excecao))
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result<CadastrosAtribuidosDto>.Failure(AvaliacaoDaConvocacaoErrors.AtribuicaoMudou());
        }

        return Result<CadastrosAtribuidosDto>.Success(new(atribuicoes[0].AtribuidaEm,
            [.. atribuicoes.Select(static atribuicao => new CadastroAtribuidoDto(atribuicao.AvaliacaoId, atribuicao.Id))]));
    }
}
