namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Errors;
using Domain.ValueObjects;

using Kernel.Results;

using Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>Monta a exigência documental a partir dos dados informados.</summary>
internal sealed class MontagemDoDocumentoExigido(ContextoDaMontagemDasExigencias contexto)
{
    private const string CampoDoTipo = "tipoDocumento.id";

    /// <param name="VinculoDoTipo">Recusa do tipo de documento como vínculo novo; não impede a montagem, para que a conferência dos dados da mesma exigência rode junto.</param>
    internal sealed record Partes(
        TipoDocumentoView Tipo, IReadOnlyList<CondicaoGatilho> Condicoes, RequisitosDoDocumento Requisitos, Result VinculoDoTipo);

    public async Task<Result<Partes>> ConferirReferenciasAsync(
        ItemDocumentoExigidoInput documento, RepeticaoDaRegra repeticao, CancellationToken cancellationToken)
    {
        Result<TipoDocumentoView> tipo = await TipoDeDocumentoAsync(documento, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<CondicaoGatilho>> condicoes = repeticao.Recusada
            ? Result<IReadOnlyList<CondicaoGatilho>>.Success([]) : Condicoes(documento, repeticao.Grupo);
        EscritaDasRestricoesDoDocumento restricoes = EscritaDasRestricoesDoDocumento.Resolver(documento);
        return Reunir(tipo, condicoes, restricoes, RecusasDaExigenciaDeEnvio(documento));
    }

    private Result<Partes> Reunir(Result<TipoDocumentoView> tipo, Result<IReadOnlyList<CondicaoGatilho>> condicoes,
        EscritaDasRestricoesDoDocumento restricoes, IEnumerable<FieldError> recusasDaExigenciaDeEnvio)
    {
        PadraoDeArquivoDoTipo? padrao = tipo.Value is { } cadastrado ? CopiaDosCadastrosDasVagas.PadraoDeArquivo(cadastrado) : null;
        Result<RequisitosDoDocumento>? requisitos = padrao is not null && !restricoes.FormatosInvalidos
            ? restricoes.Requisitos(padrao) : null;
        List<FieldError> demais = [.. condicoes.Errors, .. restricoes.Recusas,
            .. (requisitos?.Errors ?? []).Select(erro => erro.NoCaminhoDoItem("requisitos")),
            .. RequisitosDoDocumento.RecusasDoTamanhoQuandoOsFormatosForamRecusados(restricoes.FormatosInvalidos, restricoes.Arquivo.TamanhoMaximoBytes, padrao)
                .Select(erro => erro.NoCaminhoDoItem("requisitos")),
            .. recusasDaExigenciaDeEnvio];
        return tipo.Errors.Count + demais.Count > 0
            ? Result<Partes>.ValidationFailure([.. tipo.Errors, .. VinculoRecusadoDoTipo(tipo), .. demais])
            : Result<Partes>.Success(new(tipo.Value!, condicoes.Value!, requisitos!.Value!, VinculoDoTipo(tipo.Value!)));
    }

    private static IEnumerable<FieldError> RecusasDaExigenciaDeEnvio(ItemDocumentoExigidoInput documento) =>
        documento.ExigenciaDeEnvioChave is { } chave
            ? ChaveLocal.Criar(chave).Errors.Select(static recusa => recusa.NoCaminhoDoItem(ItemDocumentoExigidoInput.CaminhoDaExigenciaDeEnvio))
            : [];

    // Quando outra referência da mesma exigência é recusada, a recusa do vínculo novo do tipo vai junto, para a pessoa
    // ver todas as causas de uma vez.
    private IReadOnlyList<FieldError> VinculoRecusadoDoTipo(Result<TipoDocumentoView> tipo) =>
        tipo.IsSuccess ? VinculoDoTipo(tipo.Value!).Errors : [];

    public Result<DocumentoExigido> Criar(ItemDocumentoExigidoInput documento, Partes partes)
    {
        Result<IReadOnlyList<DocumentoExigidoBaseLegal>> bases = BasesLegais(documento);
        return bases.IsFailure ? Result<DocumentoExigido>.ValidationFailure(bases.Errors)
            : CriarDocumento(documento, partes, bases.Value!);
    }

    private async Task<Result<TipoDocumentoView>> TipoDeDocumentoAsync(ItemDocumentoExigidoInput documentoInformado, CancellationToken cancellationToken)
    {
        if (documentoInformado.TipoDocumentoId() is not { } tipoId)
        {
            return Result<TipoDocumentoView>.ValidationFailure([new FieldError(CampoDoTipo, new DomainError(
                CodigosDeValidacao.Obrigatorio, "A exigência deve indicar o tipo de documento exigido."))]);
        }

        TipoDocumentoView? tipo = await contexto.TiposDeDocumento.ObterPorIdAsync(tipoId, cancellationToken).ConfigureAwait(false);
        return tipo is null
            ? Result<TipoDocumentoView>.Failure(new DomainError(
                "DocumentoExigido.TipoDocumentoNaoEncontrado",
                "O tipo de documento não foi encontrado ou não está mais disponível."))
            : Result<TipoDocumentoView>.Success(tipo);
    }

    // O tipo sem a proteção aprovada só continua onde o processo já o exige: o vínculo novo é recusado, e
    // a publicação barra o que ficou pendente depois de vinculado (ADR-0153).
    private Result VinculoDoTipo(TipoDocumentoView tipo) =>
        !tipo.Protecao.Aprovada && contexto.Processo.DocumentosExigidos.All(d => d.TipoDocumentoOrigemId != tipo.Id)
            ? Result.Failure(new DomainError(
                ProcessoSeletivoErrorCodes.TipoDocumentoNoVinculoComProtecaoPendente,
                $"O tipo de documento '{tipo.Nome}' aguarda a aprovação do Representante do controlador e não pode ser exigido agora. "
                + "Escolha outro tipo de documento ou retire a exigência, ou peça ao administrador do catálogo que envie a solicitação de aprovação, se ainda não a enviou."))
            : Result.Success();

    private Result<IReadOnlyList<CondicaoGatilho>> Condicoes(ItemDocumentoExigidoInput documentoInformado, string? grupoDaRepeticao) =>
        contexto.Dados is { } dados
            ? ConferenciaDasCondicoesDaExigencia.Resolver(documentoInformado, contexto.Processo, dados, grupoDaRepeticao, contexto.ListasVaziasJaGravadas)
            : Result<IReadOnlyList<CondicaoGatilho>>.Success([]);

    private static Result<IReadOnlyList<DocumentoExigidoBaseLegal>> BasesLegais(ItemDocumentoExigidoInput documentoInformado) =>
        EscritaDasBasesLegais.Resolver(
            documentoInformado.BasesLegais(),
            static b => DocumentoExigidoBaseLegal.ValidarFormaBasica(b.Referencia, EscritaDasBasesLegais.Abrangencia(b), EscritaDasBasesLegais.Situacao(b)),
            static b => DocumentoExigidoBaseLegal.Criar(b.Referencia!, EscritaDasBasesLegais.Abrangencia(b), EscritaDasBasesLegais.Situacao(b), b.Observacao).Value!);

    private Result<DocumentoExigido> CriarDocumento(
        ItemDocumentoExigidoInput documentoInformado, Partes partes, IReadOnlyList<DocumentoExigidoBaseLegal> basesLegais)
    {
        TipoDocumentoView tipo = partes.Tipo;
        // A forma da exigência já recusou o código do formulário ausente ou fora do formato.
        DocumentoExigidoDeclarado declarado = new(
            CopiaDosCadastrosDasVagas.TipoDeDocumento(tipo),
            new MomentoDaExigencia(documentoInformado.FaseId()!.Value, documentoInformado.EtapaId(), EscritaDaExigencia.FormularioDoCodigo(documentoInformado.FormularioCodigo())!),
            new AplicabilidadeDaExigencia(EscritaDaExigencia.AplicabilidadeDoToken(documentoInformado.Aplicabilidade()), partes.Condicoes),
            new IndeferimentoDoDocumento(documentoInformado.Obrigatorio(), documentoInformado.ConsequenciaDoDescumprimento(), basesLegais),
            partes.Requisitos,
            documentoInformado.DadosComprovados,
            documentoInformado.ExigenciaDeEnvioChave is { } envio ? ChaveLocal.Criar(envio).Value : null);
        return contexto.Reconhecimento.Criar(documentoInformado.Chave, tipo.Codigo, declarado);
    }

}
