namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Como o aviso cita a exigência: pelo nome do documento, com a chave quando mais de uma exigência tem o mesmo nome.</summary>
internal static class CitacaoDaExigencia
{
    /// <summary>As exigências que a leitura aceitou, na ordem em que o documento as declara: sobre as outras não se avisa.</summary>
    internal static IEnumerable<DocumentoExigido> Lidas(ConfiguracaoDeclarada configuracao) =>
        configuracao.Origem.NaOrdemDeOrigem("documentosExigidos.exigencias", configuracao.Exigencias.DocumentosExigidos.Count)
            .Where(indice => !CoerenciaDaConsequenciaDoDescumprimento.Recusada(configuracao, $"documentosExigidos.exigencias[{indice}]"))
            .Select(indice => configuracao.Exigencias.DocumentosExigidos[indice]);

    internal static string No(ConfiguracaoDeclarada configuracao, DocumentoExigido exigencia) =>
        configuracao.Exigencias.DocumentosExigidos.Count(outra => string.Equals(outra.TipoDocumentoNome, exigencia.TipoDocumentoNome, StringComparison.Ordinal)) > 1
            ? $"\"{exigencia.TipoDocumentoNome}\" ({exigencia.Chave})"
            : $"\"{exigencia.TipoDocumentoNome}\"";

    internal static string DoGrupo(ConfiguracaoDeclarada configuracao, RegraDeComprovacao grupo)
    {
        string[] citacoes = [.. Documentos(grupo).Select(exigencia => No(configuracao, exigencia))];
        return citacoes.Length > 1 ? $"{string.Join(", ", citacoes[..^1])} e {citacoes[^1]}" : string.Concat(citacoes);
    }

    internal static IEnumerable<DocumentoExigido> Documentos(RegraDeComprovacao regra) =>
        regra.Forma == FormaDeComprovacao.Documento
            ? regra.DocumentoExigido is { } exigencia ? [exigencia] : []
            : regra.Itens.SelectMany(Documentos);
}
