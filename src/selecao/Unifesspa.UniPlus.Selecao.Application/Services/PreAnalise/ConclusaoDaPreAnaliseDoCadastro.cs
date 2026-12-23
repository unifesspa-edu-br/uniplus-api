namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Conclui a pré-análise: prepara o conteúdo antes das travas do cadastro e, sob elas, confere o estado, responde o que o
/// conteúdo recusou e grava tudo junto.
/// </summary>
public sealed class ConclusaoDaPreAnaliseDoCadastro(ConferenciaDoEstadoDoCadastro conferencia,
    PreparoDaConclusaoDaPreAnalise preparo, GravacaoDaConclusaoDaPreAnalise gravacao, EnviosDaInscricao envios,
    TravasDoCadastro travas, AutoriaDoAto autoria, IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    internal async Task<Result<PreAnaliseConcluidaDto>> ConcluirAsync(
        ConcluirPreAnaliseCommand command, CadastroLidoAntesDasTravas lido, CancellationToken cancellationToken)
    {
        PessoaDaBanca pessoa = autoria.Autora();
        Result<ConclusaoPreparada>? preparada = await PrepararAsync(command, lido, cancellationToken).ConfigureAwait(false);
        await travas.TomarAsync(command.AtoAutorizado, command.ProcessoSeletivoId, command.AvaliacaoId, pessoa, cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset instante = autoria.Agora();
        Result<CadastroLiberado> liberado = await ConferirAsync(command, lido, pessoa, instante, cancellationToken).ConfigureAwait(false);
        return liberado.IsFailure
            ? Result<PreAnaliseConcluidaDto>.ValidationFailure(liberado.Errors)
            : await GravarAsync(lido, preparada!, (liberado.Value!, instante), cancellationToken).ConfigureAwait(false);
    }

    // Sem os documentos do cadastro não há o que preparar, e a conferência do estado recusa a conclusão.
    private async Task<Result<ConclusaoPreparada>?> PrepararAsync(
        ConcluirPreAnaliseCommand command, CadastroLidoAntesDasTravas lido, CancellationToken cancellationToken) =>
        lido.Documentos is null
            ? null
            : await preparo.PrepararAsync(command.Conclusao, lido, autoria.Agora(), cancellationToken).ConfigureAwait(false);

    private async Task<Result<CadastroLiberado>> ConferirAsync(ConcluirPreAnaliseCommand command, CadastroLidoAntesDasTravas lido,
        PessoaDaBanca pessoa, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<CadastroLiberado> liberado = await conferencia.ConferirAsync(
            new(command.ProcessoSeletivoId, command.AtoAutorizado, command.AvaliacaoId, command.Precondicao, command.VersaoDasMarcacoes),
            new(lido.Encaminhamento, await lido.RelerAsync(envios, cancellationToken).ConfigureAwait(false), null),
            pessoa, instante, cancellationToken).ConfigureAwait(false);
        if (liberado.IsFailure)
        {
            return liberado;
        }

        string? salvo = await gravacao.VersaoDasMarcacoesAsync(liberado.Value!.Avaliacao, cancellationToken).ConfigureAwait(false);
        return string.Equals(salvo, command.VersaoDasMarcacoes, StringComparison.Ordinal)
            ? liberado
            : Result<CadastroLiberado>.Failure(ConferenciaDaBancaErrors.AlteradaEmOutraAba());
    }

    private async Task<Result<PreAnaliseConcluidaDto>> GravarAsync(CadastroLidoAntesDasTravas lido,
        Result<ConclusaoPreparada> preparada, (CadastroLiberado Cadastro, DateTimeOffset Instante) ato,
        CancellationToken cancellationToken)
    {
        Result<ConclusaoPreparada> vigente = preparada.IsFailure
            ? preparada
            : await preparo.NoInstanteAsync(preparada.Value!, lido, ato.Instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result<PreAnaliseConcluidaDto>.ValidationFailure(vigente.Errors);
        }

        Result<ConclusaoDaPreAnalise> gravada = await gravacao
            .GravarAsync(ato.Cadastro, vigente.Value!, ato.Instante, cancellationToken).ConfigureAwait(false);
        return gravada.IsFailure
            ? Result<PreAnaliseConcluidaDto>.ValidationFailure(gravada.Errors)
            : Result<PreAnaliseConcluidaDto>.Success(Concluida(ato.Cadastro.Avaliacao, gravada.Value!, vigente.Value!, lido));
    }

    private PreAnaliseConcluidaDto Concluida(AvaliacaoDaConvocacao avaliacao, ConclusaoDaPreAnalise conclusao,
        ConclusaoPreparada preparada, CadastroLidoAntesDasTravas lido) =>
        new(avaliacao.Id, avaliacao.Situacao.Codigo(), conclusao.ConcluidaEm,
            [.. preparada.Conferida.NaoEntregues.Select(static pedido => new PedidoNaoEntregueDto(pedido.Item.ExigenciaId,
                pedido.Item.DadoCodigo, pedido.Item.OcorrenciaId, pedido.FormularioCodigo, PedidoNaoEntregueDto.PrazoEncerrado))],
            RevisaoDoCadastro.ETagDe(avaliacoes.ObterVersaoDaLinha(avaliacao), lido.Documentos!.ComprovantesDaRevisao,
                lido.Documentos.Conteudo.EscolhaDaListaId));
}
