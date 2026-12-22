namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Nenhum documento impede a pessoa de recorrer só com argumentos (UNI-REQ-0133): o marcado como obrigatório no
/// formulário de recurso publica, e o aviso diz que ele não será cobrado.
/// </summary>
internal static class AvisosDoDocumentoNoRecurso
{
    internal static IReadOnlyList<AvisoConformidade> Da(ConfiguracaoDeclarada configuracao)
    {
        IReadOnlySet<CodigoDoFormulario> deRecurso = FormulariosDosRecursos.Indicados(configuracao);
        return [.. CitacaoDaExigencia.Lidas(configuracao)
            .Where(exigencia => exigencia.Obrigatorio && deRecurso.Contains(exigencia.FormularioCodigo))
            .Select(exigencia => new AvisoConformidade(
                CodigosDeAvisoDeConformidade.DocumentoObrigatorioNoRecurso,
                DimensaoConformidade.ExigenciasDocumentais,
                $"O documento {CitacaoDaExigencia.No(configuracao, exigencia)} está marcado como obrigatório no formulário de recurso. A pessoa candidata poderá recorrer sem ele."))];
    }
}
