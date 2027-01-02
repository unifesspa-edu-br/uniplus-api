namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using AvaliacaoDaConvocacao = Unifesspa.UniPlus.Selecao.Domain.Entities.AvaliacaoDaConvocacao;

/// <summary>
/// Cifra a justificativa e prepara o rascunho, trava processo, bancas, designação de quem devolve e pré-análise, confere o estado e
/// grava a devolução.
/// </summary>
public sealed class DevolucaoDaPreAnalise(PreparoDaDevolucaoDaPreAnalise preparo, TravasDoCadastro travas,
    IVerificadorDeAcesso verificador, ConferenciaDaDevolucaoDaPreAnalise conferencia, GravacaoDaReaberturaDaPreAnalise gravacao,
    IAvaliacoesDaConvocacaoRepository avaliacoes, AutoriaDoAto autoria)
{
    internal async Task<Result<PreAnaliseDevolvidaDto>> DevolverAsync(
        DevolverPreAnaliseCommand command, PreAnaliseDoConvocadoEncontrada preAnalise, CancellationToken cancellationToken)
    {
        DevolucaoDaPreAnalisePreparada preparada = await preparo
            .PrepararAsync(preAnalise.Cadastro.Avaliacao, command.Justificativa, cancellationToken).ConfigureAwait(false);
        PessoaDaBanca pessoa = autoria.Autora();
        await travas.TomarDaPreAnaliseAsync(command.AtoAutorizado,
            (command.ProcessoSeletivoId, preAnalise.Banca.Id, command.PreAnaliseId), pessoa, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = autoria.Agora();
        Result<AvaliacaoDaConvocacao> liberada = await ConferirAsync(
            command, preAnalise, (preparada.Justificativa, instante), cancellationToken).ConfigureAwait(false);
        return liberada.IsFailure
            ? Result<PreAnaliseDevolvidaDto>.ValidationFailure(liberada.Errors)
            : await GravarAsync(liberada.Value!, preparada, (pessoa, instante), cancellationToken).ConfigureAwait(false);
    }

    // A designação que mudou, a banca encerrada e o cadastro não encontrado impedem o resto e saem sozinhos.
    private async Task<Result<AvaliacaoDaConvocacao>> ConferirAsync(DevolverPreAnaliseCommand command,
        PreAnaliseDoConvocadoEncontrada preAnalise, (Result<DevolucaoPreparada> Justificativa, DateTimeOffset Instante) ato,
        CancellationToken cancellationToken)
    {
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, command.AtoAutorizado, command.ProcessoSeletivoId,
            PermissaoSelecao.AvaliacoesConduzir.Requisito, cancellationToken).ConfigureAwait(false))
        {
            return Result<AvaliacaoDaConvocacao>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
        }

        DomainError? encerrada = await conferencia
            .RecusaDaEncerradaAsync(command.AtoAutorizado, preAnalise, cancellationToken).ConfigureAwait(false);
        return encerrada is null
            ? await ConferirSituacaoAsync(command, preAnalise, ato, cancellationToken).ConfigureAwait(false)
            : Result<AvaliacaoDaConvocacao>.Failure(encerrada);
    }

    // A pré-análise se relê depois do bloqueio, para valer o que mudou durante a espera.
    private async Task<Result<AvaliacaoDaConvocacao>> ConferirSituacaoAsync(DevolverPreAnaliseCommand command,
        PreAnaliseDoConvocadoEncontrada preAnalise, (Result<DevolucaoPreparada> Justificativa, DateTimeOffset Instante) ato,
        CancellationToken cancellationToken)
    {
        CadastroNaBanca? cadastro = await avaliacoes
            .ObterNaBancaAsync(command.PreAnaliseId, preAnalise.Banca.Id, cancellationToken).ConfigureAwait(false);
        if (cadastro is null)
        {
            return Result<AvaliacaoDaConvocacao>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        }

        PreAnaliseDoConvocadoEncontrada relida = preAnalise with { Cadastro = preAnalise.Cadastro with { Avaliacao = cadastro.Avaliacao } };
        Result<SituacaoDaPreAnaliseParaDevolver> situacao = await conferencia
            .LerAsync(command.AtoAutorizado, relida, ato.Instante, cancellationToken).ConfigureAwait(false);
        return situacao.IsFailure
            ? Result<AvaliacaoDaConvocacao>.Failure(situacao.Error!)
            : Decidir(command, cadastro.Avaliacao, situacao.Value!.Recusas, ato.Justificativa);
    }

    private Result<AvaliacaoDaConvocacao> Decidir(DevolverPreAnaliseCommand command, AvaliacaoDaConvocacao avaliacao,
        IReadOnlyList<DomainError> daSituacao, Result<DevolucaoPreparada> justificativa)
    {
        DomainError? daVersao = RevisaoDoCadastro.RecusaDaPrecondicao(
            command.Precondicao, avaliacoes.ObterVersaoDaLinha(avaliacao), [], escolhaDaListaId: null);
        FieldError[] recusas =
        [
            .. daSituacao.Append(daVersao).OfType<DomainError>().Select(static recusa => new FieldError(null, recusa)),
            .. justificativa.Errors,
        ];
        return recusas.Length == 0
            ? Result<AvaliacaoDaConvocacao>.Success(avaliacao)
            : Result<AvaliacaoDaConvocacao>.ValidationFailure(recusas);
    }

    // Sem recusa, há conclusão em vigor desde a leitura que a versão informada confere, e o rascunho dela foi preparado.
    private async Task<Result<PreAnaliseDevolvidaDto>> GravarAsync(AvaliacaoDaConvocacao avaliacao,
        DevolucaoDaPreAnalisePreparada preparada, (PessoaDaBanca Pessoa, DateTimeOffset Instante) ato,
        CancellationToken cancellationToken)
    {
        DevolucaoPreparada devolucao = preparada.Justificativa.Value!;
        Result<ReaberturaDaPreAnalise> devolvida = avaliacao.DevolverPreAnalise(
            preparada.Rascunho!.Ultima, ato.Pessoa, (devolucao.DevolucaoId, devolucao.Justificativa), ato.Instante);
        Result<ReaberturaDaPreAnalise> gravada = devolvida.IsFailure
            ? devolvida
            : await gravacao.GravarAsync(avaliacao, devolvida.Value!, preparada.Rascunho, cancellationToken).ConfigureAwait(false);
        return gravada.IsFailure
            ? Result<PreAnaliseDevolvidaDto>.ValidationFailure(gravada.Errors)
            : Result<PreAnaliseDevolvidaDto>.Success(new(avaliacao.Id, gravada.Value!.ReabertaEm,
                RevisaoDoCadastro.ETagDe(avaliacoes.ObterVersaoDaLinha(avaliacao), [], escolhaDaListaId: null)));
    }
}
