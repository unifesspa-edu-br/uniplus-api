namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reabre a pré-análise sob as travas do cadastro: confere o estado e grava a reabertura com o rascunho dela.</summary>
public sealed class ReaberturaDaPreAnaliseDoCadastro(PreparoDaReaberturaDaPreAnalise preparo,
    ConferenciaDoEstadoDoCadastro conferencia, GravacaoDaReaberturaDaPreAnalise gravacao, EnviosDaInscricao envios,
    TravasDoCadastro travas, AutoriaDoAto autoria, IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    internal async Task<Result<PreAnaliseReabertaDto>> ReabrirAsync(
        ReabrirPreAnaliseCommand command, CadastroLidoAntesDasTravas lido, CancellationToken cancellationToken)
    {
        ReaberturaPreparada? preparada = await preparo.PrepararAsync(lido, cancellationToken).ConfigureAwait(false);
        PessoaDaBanca pessoa = autoria.Autora();
        await travas.TomarAsync(command.AtoAutorizado, command.ProcessoSeletivoId, command.AvaliacaoId, pessoa, cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset instante = autoria.Agora();
        Result<CadastroLiberado> liberado = await ConferirAsync(command, lido, preparada, (pessoa, instante), cancellationToken)
            .ConfigureAwait(false);
        return liberado.IsFailure
            ? Result<PreAnaliseReabertaDto>.ValidationFailure(liberado.Errors)
            : await GravarAsync(liberado.Value!, lido, (preparada!, instante), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroLiberado>> ConferirAsync(ReabrirPreAnaliseCommand command, CadastroLidoAntesDasTravas lido,
        ReaberturaPreparada? preparada, (PessoaDaBanca Pessoa, DateTimeOffset Instante) ato, CancellationToken cancellationToken)
    {
        DomainError? encerrada = await preparo.RecusaDaEncerradaAsync(lido, cancellationToken).ConfigureAwait(false);
        IReadOnlyCollection<FormularioConferido>? paraRever = encerrada is null
            ? await preparo.LerParaReverAsync(lido, preparada, ato.Instante, cancellationToken).ConfigureAwait(false)
            : null;
        return await conferencia.ConferirAsync(
            new(command.ProcessoSeletivoId, command.AtoAutorizado, command.AvaliacaoId, command.Precondicao, VersaoDasMarcacoes: null),
            new(lido.Encaminhamento, await lido.RelerAsync(envios, cancellationToken).ConfigureAwait(false), null),
            ato.Pessoa, ato.Instante, cancellationToken,
            cadastro => encerrada is not null
                ? [encerrada]
                : cadastro.Avaliacao.RecusasParaReabrir(cadastro.Designacao.Id, paraRever)).ConfigureAwait(false);
    }

    private async Task<Result<PreAnaliseReabertaDto>> GravarAsync(CadastroLiberado cadastro, CadastroLidoAntesDasTravas lido,
        (ReaberturaPreparada Preparada, DateTimeOffset Instante) ato, CancellationToken cancellationToken)
    {
        Result<ReaberturaDaPreAnalise> reaberta = cadastro.Avaliacao.Reabrir(cadastro.Designacao, ato.Preparada.Ultima, ato.Instante);
        Result<ReaberturaDaPreAnalise> gravada = reaberta.IsFailure
            ? reaberta
            : await gravacao.GravarAsync(cadastro.Avaliacao, reaberta.Value!, ato.Preparada, cancellationToken).ConfigureAwait(false);
        return gravada.IsFailure
            ? Result<PreAnaliseReabertaDto>.ValidationFailure(gravada.Errors)
            : Result<PreAnaliseReabertaDto>.Success(new(cadastro.Avaliacao.Id, cadastro.Avaliacao.Situacao.Codigo(),
                gravada.Value!.ReabertaEm,
                RevisaoDoCadastro.ETagDe(avaliacoes.ObterVersaoDaLinha(cadastro.Avaliacao), lido.Documentos!.ComprovantesDaRevisao,
                    lido.Documentos.Conteudo.EscolhaDaListaId)));
    }
}
