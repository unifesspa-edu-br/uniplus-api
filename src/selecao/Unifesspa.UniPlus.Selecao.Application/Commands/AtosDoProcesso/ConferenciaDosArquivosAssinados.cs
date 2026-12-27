namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;

using Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;

internal static class ConferenciaDosArquivosAssinados
{
    internal static (IReadOnlyList<FieldError> Recusas, IReadOnlyDictionary<Guid, DocumentoAPublicar> Aceitos) Conferir(
        DocumentoDoResultado documento, IReadOnlyList<ArquivoAssinadoDoAto>? informados, IReadOnlyList<DocumentoAPublicar> assinados)
    {
        IReadOnlyList<ArquivoAssinadoDoAto> pares = informados ?? [];
        HashSet<Guid> repetidos = [.. pares.GroupBy(static par => par.ArquivoId).Where(static grupo => grupo.Count() > 1).Select(static grupo => grupo.Key)];
        Dictionary<Guid, DocumentoAPublicar> aceitos = [];
        List<FieldError> recusas = [];
        for (int i = 0; i < pares.Count; i++)
            ConferirPar(documento, pares[i], i, assinados, repetidos, aceitos, recusas);
        DomainError? falta = ArquivosAssinadosDoResultado.RecusaPorFaltas(documento, arquivo => pares.Any(par => par.ArquivoId == arquivo.Id));
        if (falta is not null) recusas.Add(new("documentoDoResultadoId", falta));
        return (recusas, aceitos);
    }

    private static void ConferirPar(DocumentoDoResultado documento, ArquivoAssinadoDoAto par, int posicao,
        IReadOnlyList<DocumentoAPublicar> assinados, HashSet<Guid> repetidos, Dictionary<Guid, DocumentoAPublicar> aceitos, List<FieldError> recusas)
    {
        ArquivoDoResultado? pdf = documento.PdfQueRecebeAssinatura(par.ArquivoId);
        if (pdf is null || repetidos.Contains(par.ArquivoId))
        {
            recusas.Add(new($"arquivosAssinados[{posicao}].arquivoId", new(PublicacaoDoResultadoErrorCodes.ArquivoInformadoInvalido,
                "O arquivo informado não identifica uma única parte em PDF do documento.")));
            return;
        }
        DocumentoAPublicar? ultimo = ArquivosAssinadosDoResultado.UltimoConfirmado(pdf, assinados);
        if (ultimo?.Id != par.AssinadoId)
            recusas.Add(new($"arquivosAssinados[{posicao}].assinadoId", new(PublicacaoDoResultadoErrorCodes.ArquivoAssinadoSubstituido,
                "O arquivo assinado não é o último confirmado desta parte.")));
        else
            aceitos.Add(pdf.Id, ultimo);
    }
}
