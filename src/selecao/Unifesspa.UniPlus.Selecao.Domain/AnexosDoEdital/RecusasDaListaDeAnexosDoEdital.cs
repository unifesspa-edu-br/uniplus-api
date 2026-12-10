namespace Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reúne as recusas dos anexos na ordem apresentada ao cliente.</summary>
public static class RecusasDaListaDeAnexosDoEdital
{
    public static IReadOnlyList<FieldError> DoNome(DocumentoAPublicar? documento, string? nome, int posicao) =>
        AnexoDoEdital.RecusaDoNome(documento, nome) is { } recusa
            ? [new FieldError(CamposDosAnexosDoEdital.Nome(posicao), recusa)] : [];

    public static IReadOnlyList<FieldError> Reunir(
        IReadOnlyList<AnexoSolicitadoDoEdital> pedidos,
        IReadOnlyList<DocumentoAPublicar> documentos,
        Func<AnexoSolicitadoDoEdital, int, IEnumerable<FieldError>> recusasDoAnexo)
    {
        ArgumentNullException.ThrowIfNull(pedidos);
        ArgumentNullException.ThrowIfNull(documentos);
        ArgumentNullException.ThrowIfNull(recusasDoAnexo);
        return
        [
            .. AnexoDoEdital.RecusaDaQuantidade(pedidos.Count) is { } quantidade
                ? new[] { new FieldError(CamposDosAnexosDoEdital.Anexos, quantidade) } : [],
            .. pedidos.SelectMany(recusasDoAnexo),
            .. AnexoDoEdital.PosicoesRepetidas([.. pedidos.Select(static pedido => pedido.DocumentoId)])
                .Select(static posicao => new FieldError(CamposDosAnexosDoEdital.DocumentoId(posicao), AnexoDoEdital.DocumentoRepetido)),
            .. RecusasDosNomes(pedidos, documentos),
        ];
    }

    private static IEnumerable<FieldError> RecusasDosNomes(
        IReadOnlyList<AnexoSolicitadoDoEdital> pedidos, IReadOnlyList<DocumentoAPublicar> documentos)
        => NomesRepetidos(pedidos.Select(pedido =>
        {
            DocumentoAPublicar? documento = documentos.FirstOrDefault(d => d.Id == pedido.DocumentoId);
            return documento is null ? null : NomeDeArquivoEnviado.Normalizar(pedido.Nome, documento.Extensao);
        })).Select(static repetido => new FieldError(CamposDosAnexosDoEdital.Nome(repetido.Posicao),
            new DomainError(AtoDoProcessoErrorCodes.AnexoNomeRepetido, MensagensDoDocumentoAPublicar.AnexoNomeRepetido)));

    public static IReadOnlyList<FieldError> DosHerdados(IReadOnlyList<AnexoDoEdital> vigentes) =>
        [.. NomesRepetidos(vigentes.Select(static anexo => anexo.NomeArquivo)).Select(static repetido =>
            new FieldError(CamposDosAnexosDoEdital.Anexos, new DomainError(AtoDoProcessoErrorCodes.AnexoNomeRepetido,
                $"A versão em vigor do edital tem mais de um anexo chamado '{repetido.Nome}'. Envie na retificação a lista de anexos com nomes diferentes.")))];

    private static IEnumerable<(int Posicao, string Nome)> NomesRepetidos(IEnumerable<string?> nomesFinais)
    {
        HashSet<string> nomes = new(NomeDoAnexoPublicado.Comparador);
        int posicao = 0;
        foreach (string? nome in nomesFinais)
        {
            if (nome is not null && !nomes.Add(NomeDoAnexoPublicado.Normalizar(nome)))
            {
                yield return (posicao, nome);
            }

            posicao++;
        }
    }
}
