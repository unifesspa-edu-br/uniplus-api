namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>O cadastro lido antes dos bloqueios, com os envios contados de novo depois deles.</summary>
/// <param name="Encaminhamento">A convocação que a banca recebeu.</param>
/// <param name="Documentos">Os documentos lidos, com a informação de se chegou um envio depois.</param>
internal sealed record CadastroRelidoParaADevolucao(EncaminhamentoDaConvocacao Encaminhamento, DocumentosRelidos Documentos);

/// <summary>O cadastro que pode ser devolvido, com o que se grava e o que se leu dele.</summary>
internal sealed record DevolucaoLiberada(AvaliacaoDaConvocacao Avaliacao, VotacaoDaAvaliacao? Decidida,
    DevolucaoPreparada Preparada, DocumentosRelidos Documentos);

/// <summary>
/// Confere, com os bloqueios já tomados, se o cadastro pode ser devolvido. A designação que mudou, a banca encerrada e o cadastro não
/// encontrado impedem o resto e saem sozinhos; as demais recusas saem juntas. A consulta do cadastro lê a mesma situação sem bloqueios, para
/// avisar antes. O limite de cadastros em análise de quem avalia não impede a devolução.
/// </summary>
public sealed class ConferenciaDaDevolucao(IVerificadorDeAcesso verificador, LeituraDaSituacaoDaBanca situacaoDaBanca,
    ConferenciaDaInscricaoDoCadastro inscricao, IAvaliacoesDaConvocacaoRepository avaliacoes,
    IVotacoesDaAvaliacaoRepository votacoes, ICadastroDaBancaRepository cadastros)
{
    internal async Task<Result<DevolucaoLiberada>> ConferirAsync(DevolverCadastroCommand command, CadastroRelidoParaADevolucao relido,
        Result<DevolucaoPreparada> preparada, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, command.AtoAutorizado, command.ProcessoSeletivoId,
            PermissaoSelecao.AvaliacoesConduzir.Requisito, cancellationToken).ConfigureAwait(false))
        {
            return Result<DevolucaoLiberada>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
        }

        DomainError? encerrada = await RecusaDaEncerradaAsync(command.AtoAutorizado, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return encerrada is null
            ? await BuscarEConferirAsync(command, relido, preparada, instante, cancellationToken).ConfigureAwait(false)
            : Result<DevolucaoLiberada>.Failure(encerrada);
    }

    /// <summary>A recusa quando a banca do ato está encerrada, que sai sozinha; nula quando não está.</summary>
    internal Task<DomainError?> RecusaDaEncerradaAsync(AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken cancellationToken) =>
        RecusaDaBancaEncerrada.LerAsync(cadastros, processoId, ato.Vinculos.BancaId, cancellationToken);

    private async Task<Result<DevolucaoLiberada>> BuscarEConferirAsync(DevolverCadastroCommand command, CadastroRelidoParaADevolucao relido,
        Result<DevolucaoPreparada> preparada, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        // Que a banca analisa este cadastro já se conferiu na leitura, pela versão que a chamada segue, e ela não muda.
        CadastroNaBanca? cadastro = await avaliacoes
            .ObterNaBancaAsync(command.AvaliacaoId, command.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        return cadastro is null
            ? Result<DevolucaoLiberada>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada())
            : await ConferirCadastroAsync(command, relido, preparada, cadastro.Avaliacao, instante, cancellationToken)
                .ConfigureAwait(false);
    }

    /// <summary>Falha quando a configuração ou a publicação não podem ser lidas; essa falha sai sozinha.</summary>
    internal async Task<Result<SituacaoParaADevolucao>> LerSituacaoAsync(AtoAutorizadoDaBanca ato,
        EncaminhamentoDaConvocacao encaminhamento, AvaliacaoDaConvocacao avaliacao, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        Result<SituacaoDaBancaNaChamada> daBanca = await situacaoDaBanca
            .LerAsync(ato, encaminhamento.ProcessoSeletivoId, encaminhamento.ChamadaId, instante, cancellationToken).ConfigureAwait(false);
        return daBanca.IsFailure
            ? Result<SituacaoParaADevolucao>.Failure(daBanca.Error!)
            : Result<SituacaoParaADevolucao>.Success(new(daBanca.Value!,
                await inscricao.RecusaDaCanceladaAsync(encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false),
                await DecididaSemParecerAsync(avaliacao, cancellationToken).ConfigureAwait(false)));
    }

    // Só o cadastro sem parecer depende da votação, e para isso os votos não se decifram.
    private async Task<VotacaoDaAvaliacao?> DecididaSemParecerAsync(
        AvaliacaoDaConvocacao avaliacao, CancellationToken cancellationToken)
    {
        if (avaliacao.ParecerVigenteId is not null)
        {
            return null;
        }

        IReadOnlyDictionary<Guid, VotacoesDaAvaliacao> lidas = await votacoes
            .ListarParaContarAsync([avaliacao.Id], cancellationToken).ConfigureAwait(false);
        return lidas[avaliacao.Id].Decisiva;
    }

    private async Task<Result<DevolucaoLiberada>> ConferirCadastroAsync(DevolverCadastroCommand command,
        CadastroRelidoParaADevolucao relido, Result<DevolucaoPreparada> preparada, AvaliacaoDaConvocacao avaliacao, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        Result<SituacaoParaADevolucao> situacao = await LerSituacaoAsync(
            command.AtoAutorizado, relido.Encaminhamento, avaliacao, instante, cancellationToken).ConfigureAwait(false);
        return situacao.IsFailure
            ? Result<DevolucaoLiberada>.Failure(situacao.Error!)
            : Decidir(relido, preparada, new(avaliacao, situacao.Value!.Decidida),
            [
                .. situacao.Value!.Recusas(avaliacao),
                RevisaoRelida.Recusa(relido.Documentos, command.Precondicao, avaliacoes.ObterVersaoDaLinha(avaliacao)),
            ]);
    }

    private static Result<DevolucaoLiberada> Decidir(
        CadastroRelidoParaADevolucao relido, Result<DevolucaoPreparada> preparada, CadastroADevolver cadastro,
        IReadOnlyList<DomainError?> doCadastro)
    {
        FieldError[] recusas = [.. doCadastro.OfType<DomainError>().Select(static recusa => new FieldError(null, recusa)),
            .. preparada.Errors];
        return recusas.Length == 0
            ? Result<DevolucaoLiberada>.Success(
                new(cadastro.Avaliacao, cadastro.Decidida, preparada.Value!, relido.Documentos))
            : Result<DevolucaoLiberada>.ValidationFailure(recusas);
    }

    private sealed record CadastroADevolver(AvaliacaoDaConvocacao Avaliacao, VotacaoDaAvaliacao? Decidida);
}
