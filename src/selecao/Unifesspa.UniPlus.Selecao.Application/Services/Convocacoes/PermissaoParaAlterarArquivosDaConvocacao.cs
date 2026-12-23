namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;
using Domain.ValueObjects;

using Inscricoes;

using Kernel.Results;

/// <summary>
/// O que a pessoa convocada pode fazer com os arquivos de um formulário da chamada: só os dele, no prazo dele, e para as
/// pessoas de grupo que já estão guardadas.
/// </summary>
internal sealed class PermissaoParaAlterarArquivosDaConvocacao(
    FormularioProcesso doPedido, DomainError? foraDoPrazo,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> pessoas) : IPermissaoParaAlterarArquivos
{
    // O grupo é conferido com a pessoa, em RecusaDaOcorrencia: ele pode ter sido declarado na inscrição, fora do contexto deste formulário.
    public bool RecebeArquivoNaFase(DocumentoExigido documento, string? grupoRepetido, FaseCronograma fase, ContextoDaVersaoFixada contexto)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(fase);
        return fase.Id == doPedido.FaseId && documento.ExigidoNaFaseId == fase.Id;
    }

    public DomainError? RecusaDaAlteracao(string formulario) => RecusaDoPrazo(formulario);

    public DomainError? RecusaDaOcorrencia(string formulario, string? grupoRepetido, string? ocorrenciaId) =>
        ExigenciaDaInscricao.RecusaDaOcorrencia(pessoas, grupoRepetido, ocorrenciaId);

    public DomainError? RecusaDoPrazo(string formulario) =>
        string.Equals(formulario, doPedido.Codigo.Valor, StringComparison.Ordinal)
            ? foraDoPrazo
            : PrazoDoFormularioResolver.FormularioSemPrazo;
}
