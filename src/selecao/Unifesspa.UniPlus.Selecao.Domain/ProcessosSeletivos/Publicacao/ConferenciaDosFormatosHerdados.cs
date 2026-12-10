namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

public static class ConferenciaDosFormatosHerdados
{
    public static IReadOnlyList<FieldError> Conferir(IReadOnlyList<DocumentoExigido> exigencias, IReadOnlyDictionary<Guid, PadraoDeArquivoDoTipo> padroes, OrigemNoDocumento? origem = null)
    {
        ArgumentNullException.ThrowIfNull(exigencias);
        ArgumentNullException.ThrowIfNull(padroes);
        return [.. (origem ?? OrigemNoDocumento.Identidade).NaOrdemDeOrigem(PartesRecusadasDasExigencias.ListaDasExigencias, exigencias.Count)
            .SelectMany(indice => Recusas(exigencias[indice], indice, padroes))];
    }

    private static IEnumerable<FieldError> Recusas(DocumentoExigido exigencia, int indice, IReadOnlyDictionary<Guid, PadraoDeArquivoDoTipo> padroes)
    {
        if (!padroes.TryGetValue(exigencia.TipoDocumentoOrigemId, out PadraoDeArquivoDoTipo? padrao)) return [];
        return [.. (exigencia.Requisitos.FormatosHerdados ? RequisitosDoDocumento.RecusasDosFormatosDoTipo(padrao) : [])
            .Select(erro => erro.NoCaminhoDoItem($"exigencias[{indice}].formatosPermitidos")),
            .. exigencia.Requisitos.RecusasDoTamanhoHerdadoDoTipo(padrao)
            .Select(erro => erro.NoCaminhoDoItem($"exigencias[{indice}]"))];
    }
}
