namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Como o aviso cita a exigência: pelo nome do documento, com a chave quando o processo o pede mais de uma vez.</summary>
internal static class CitacaoDaExigencia
{
    internal static string No(ConfiguracaoDeclarada configuracao, DocumentoExigido exigencia) =>
        configuracao.Exigencias.DocumentosExigidos.Count(outra => outra.TipoDocumentoOrigemId == exigencia.TipoDocumentoOrigemId) > 1
            ? $"\"{exigencia.TipoDocumentoNome}\" ({exigencia.Chave})"
            : $"\"{exigencia.TipoDocumentoNome}\"";

    internal static string DoGrupo(ConfiguracaoDeclarada configuracao, RegraDeComprovacao grupo) =>
        string.Join(", ", Documentos(grupo).Select(exigencia => No(configuracao, exigencia)));

    private static IEnumerable<DocumentoExigido> Documentos(RegraDeComprovacao regra) =>
        regra.Forma == FormaDeComprovacao.Documento
            ? regra.DocumentoExigido is { } exigencia ? [exigencia] : []
            : regra.Itens.SelectMany(Documentos);
}
