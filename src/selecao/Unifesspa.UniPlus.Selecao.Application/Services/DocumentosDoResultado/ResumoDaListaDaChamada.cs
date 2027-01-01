namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using System.Security.Cryptography;
using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

internal static class ResumoDaListaDaChamada
{
    internal static string Calcular(IReadOnlyList<LinhaDaListaDaChamada> linhas, FormaDoNomePublico forma,
        IReadOnlyList<NomeGravado> nomes, ResultadoNoDocumento resultado)
    {
        var conteudo = new
        {
            Modelo = VersaoDoModeloDoDocumento.DaHabilitacao,
            Forma = forma.GetType().Name,
            Regra = (forma as NomeAbreviado)?.Regra,
            Resultado = resultado,
            Nomes = nomes.OrderBy(static nome => nome.InscricaoId).ThenBy(static nome => nome.DadoCodigo, StringComparer.Ordinal)
                .ThenBy(static nome => nome.Valor, StringComparer.Ordinal),
            Linhas = linhas.OrderBy(static linha => linha.OfertaCursoOrigemId).ThenBy(static linha => linha.NumeroDaInscricao, StringComparer.Ordinal)
                .ThenBy(static linha => linha.InscricaoId).Select(ConteudoDaLinha),
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(conteudo)));
    }

    private static object ConteudoDaLinha(LinhaDaListaDaChamada linha) => new
    {
        linha.NumeroDaInscricao,
        linha.InscricaoId,
        linha.OfertaCursoOrigemId,
        linha.Curso,
        Analises = linha.Analises.OrderBy(static analise => analise.Banca).Select(ConteudoDaAnalise),
    };

    private static object ConteudoDaAnalise(AnaliseNaLista analise) => new
    {
        analise.Banca,
        analise.Situacao,
        Motivos = analise.Motivos.Select(static motivo => new
        {
            motivo.Descricao,
            Itens = motivo.ItensDoEdital.Order(StringComparer.Ordinal).ToArray(),
        }).OrderBy(static motivo => motivo.Descricao, StringComparer.Ordinal)
            .ThenBy(static motivo => JsonSerializer.Serialize(motivo.Itens), StringComparer.Ordinal),
    };
}
