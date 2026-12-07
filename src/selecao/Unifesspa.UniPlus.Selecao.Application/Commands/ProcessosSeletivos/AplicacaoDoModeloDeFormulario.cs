namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Services;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>Planeja e aplica o modelo e seus documentos, gravando somente quando ambos são aceitos.</summary>
internal sealed class AplicacaoDoModeloDeFormulario(
    ProcessoSeletivo processo,
    FormularioProcesso formulario,
    ModeloFormularioView modelo,
    CadastrosDaAplicacaoDoModelo cadastros,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<AplicacaoDeModeloDto>> AplicarAsync(CancellationToken cancellationToken)
    {
        ContextoDoCatalogo contexto = await LerContextoAsync(cancellationToken).ConfigureAwait(false);
        Result<PlanoDaAplicacaoDoModelo> plano = await new PlanejamentoDaAplicacaoDoModelo(processo, formulario, modelo, cadastros)
            .PlanejarAsync(contexto, cancellationToken).ConfigureAwait(false);
        SelecaoDosDocumentosDoModelo selecao = new(processo, formulario.Codigo, cadastros.Documentos);
        ConjuntoDeDocumentosDoModeloInput conjunto = modelo.Conteudo.ConjuntoDeDocumentos ?? new(null, null);
        Result<IReadOnlyList<RegraCopiadaDoModelo>> documentos = await selecao.CopiarAsync(conjunto, contexto, cancellationToken).ConfigureAwait(false);
        if (plano.IsFailure) return Recusar(plano.Errors, documentos.Errors);
        Result aplicada = processo.AplicarModeloDeFormulario(plano.Value!.Copia);
        if (aplicada.IsFailure) return Recusar(aplicada.Errors.Select(plano.Value.Indices.RecusaDoAgregado), documentos.Errors);
        if (documentos.IsFailure) return DescartarERecusar(documentos.Errors);
        return await DefinirEGravarAsync(plano.Value, documentos.Value!, selecao, conjunto, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AplicacaoDeModeloDto>> DefinirEGravarAsync(PlanoDaAplicacaoDoModelo plano,
        IReadOnlyList<RegraCopiadaDoModelo> documentos, SelecaoDosDocumentosDoModelo selecao,
        ConjuntoDeDocumentosDoModeloInput conjunto, CancellationToken cancellationToken)
    {
        Result definida = conjunto.TodosOsDocumentos().Any()
            ? await selecao.DefinirAsync(documentos, cancellationToken).ConfigureAwait(false) : Result.Success();
        if (definida.IsFailure) return DescartarERecusar(definida.Errors);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<AplicacaoDeModeloDto>.Success(plano.Relatorio.ParaDto(formulario.Codigo));
    }

    private async Task<ContextoDoCatalogo> LerContextoAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidatoView> catalogo = await cadastros.Dados.ListarAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<string, string> descricoes = await DescricoesDasModalidades.LerAsync(cadastros.Modalidades, cancellationToken).ConfigureAwait(false);
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(processo, catalogo, descricoes);
        return processo.DistribuicaoVagas.Count == 0 ? contexto.ComModalidadesSemConferenciaDeValor() : contexto;
    }

    private static Result<AplicacaoDeModeloDto> Recusar(IEnumerable<FieldError> recusas, IEnumerable<FieldError> documentos) =>
        Result<AplicacaoDeModeloDto>.ValidationFailure([.. recusas, .. documentos.Select(static e =>
            PosicaoNoModelo.NoModelo(SelecaoDosDocumentosDoModelo.NoConjuntoDeDocumentos(e)))]);

    // A unidade de trabalho também gravaria as alterações rastreadas após uma resposta de falha.
    private Result<AplicacaoDeModeloDto> DescartarERecusar(IEnumerable<FieldError> documentos)
    {
        unitOfWork.DescartarAlteracoesNaoSalvas();
        return Recusar([], documentos);
    }
}
