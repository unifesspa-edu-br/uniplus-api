namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Commands.AnaliseDosCadastros;
using Commands.ComposicaoDasBancas;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Bancas;
using Domain.ValueObjects;

using DTOs.AnaliseDosCadastros;

using Kernel.Results;

using Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Prepara o parecer com o que se leu do cadastro, trava processo, banca, designação e cadastro, confere o estado e grava. A recusa do
/// conteúdo do pedido só é respondida depois das recusas pelo estado.
/// </summary>
public sealed class ConclusaoDoParecer(ConferenciaDoEstadoParaOParecer conferencia, PreparoDoParecer preparo, GravacaoDoParecer gravacao,
    IAvaliacoesDaConvocacaoRepository avaliacoes, EnviosDaInscricao envios, TravasDoCadastro travas, AutoriaDoAto autoria)
{
    internal async Task<Result<ParecerRegistradoDto>> ConcluirAsync(
        RegistrarParecerDaBancaCommand command, CadastroLidoAntesDasTravas lido, CancellationToken cancellationToken)
    {
        PessoaDaBanca pessoa = autoria.Autora();
        Result<ParecerPreparado>? preparado = lido.Documentos is { } documentos
            ? await PrepararAsync(command, lido.Avaliacao, documentos, cancellationToken).ConfigureAwait(false)
            : null;
        await travas.TomarAsync(command.AtoAutorizado, command.ProcessoSeletivoId, command.AvaliacaoId, pessoa, cancellationToken)
            .ConfigureAwait(false);
        return await ConferirAsync(command, lido, preparado, pessoa, autoria.Agora(), cancellationToken).ConfigureAwait(false);
    }

    // Os documentos só são lidos quando o cadastro está com quem pede: a designação do cadastro é a dessa pessoa.
    private Task<Result<ParecerPreparado>> PrepararAsync(RegistrarParecerDaBancaCommand command, AvaliacaoDaConvocacao avaliacao,
        DocumentosDoParecer documentos, CancellationToken cancellationToken) => preparo.PrepararAsync(command.Parecer,
        new(avaliacao, avaliacao.DesignacaoId!.Value, documentos.Itens, documentos.ItensSemAcesso, documentos.Arquivos, documentos.Conteudo),
        cancellationToken);

    private async Task<Result<ParecerRegistradoDto>> ConferirAsync(RegistrarParecerDaBancaCommand command, CadastroLidoAntesDasTravas lido,
        Result<ParecerPreparado>? preparado, PessoaDaBanca pessoa, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<CadastroLiberado> liberado = await conferencia.ConferirAsync(
            new(command.ProcessoSeletivoId, command.AtoAutorizado, command.AvaliacaoId, command.Precondicao, command.VersaoDasMarcacoes),
            new(lido.Encaminhamento, await RelidosAsync(lido, cancellationToken).ConfigureAwait(false), null),
            pessoa, instante, cancellationToken).ConfigureAwait(false);
        if (liberado.IsFailure) return Result<ParecerRegistradoDto>.ValidationFailure(liberado.Errors);
        // A conferência só libera o cadastro cujos documentos foram lidos, e com eles o parecer foi preparado.
        return preparado!.IsFailure
            ? Result<ParecerRegistradoDto>.ValidationFailure(preparado.Errors)
            : await GravarAsync(liberado.Value!, preparado.Value!, lido.Documentos!, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<DocumentosRelidos?> RelidosAsync(CadastroLidoAntesDasTravas lido, CancellationToken cancellationToken)
    {
        if (lido is not { Documentos: { } documentos, Envios: { } vistos })
        {
            return null;
        }

        bool chegouOutro = await envios.ChegouOutroDepoisAsync(vistos, cancellationToken).ConfigureAwait(false);
        return new(documentos.Itens, documentos.ComprovantesDaRevisao, documentos.Conteudo.EscolhaDaListaId,
            documentos.Conteudo.Documentos.EnviadoEm is not null, EnvioDepoisDaLeitura: chegouOutro);
    }

    private async Task<Result<ParecerRegistradoDto>> GravarAsync(CadastroLiberado cadastro, ParecerPreparado preparado,
        DocumentosDoParecer documentos, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ParecerDaBanca> gravado = await gravacao.GravarAsync(
            cadastro, preparado, documentos.ComprovantesDaRevisao, instante, cancellationToken).ConfigureAwait(false);
        return gravado.IsFailure
            ? Result<ParecerRegistradoDto>.ValidationFailure(gravado.Errors)
            : Result<ParecerRegistradoDto>.Success(Registrado(cadastro.Avaliacao, gravado.Value!, documentos));
    }

    private ParecerRegistradoDto Registrado(AvaliacaoDaConvocacao avaliacao, ParecerDaBanca parecer, DocumentosDoParecer documentos) =>
        new(avaliacao.Id, parecer.Id, parecer.Numero, parecer.RegistradoEm, avaliacao.Situacao.Codigo(),
            RevisaoDoCadastro.ETagDe(
                avaliacoes.ObterVersaoDaLinha(avaliacao), documentos.ComprovantesDaRevisao, documentos.Conteudo.EscolhaDaListaId));
}
