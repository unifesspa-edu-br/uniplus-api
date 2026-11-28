namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os modelos citados que se resolvem, por posição, para a exportação os descrever no documento.</summary>
public sealed record ResultadoDosModelosCitados
{
    private ResultadoDosModelosCitados(IReadOnlyDictionary<int, ModeloDaExigencia> modelos) => Modelos = modelos;

    public IReadOnlyDictionary<int, ModeloDaExigencia> Modelos { get; }

    internal static ResultadoDosModelosCitados DasCitacoes(
        IReadOnlyList<(int Posicao, Guid Id)> citados, IReadOnlyDictionary<Guid, ModeloDeDocumento> encontrados) =>
        new(citados
            .Select(citado => (citado.Posicao, Resultado: ModeloDaExigencia.DoCitado(citado.Id, encontrados)))
            .Where(static resolucao => resolucao.Resultado.IsSuccess)
            .ToDictionary(static resolucao => resolucao.Posicao, static resolucao => resolucao.Resultado.Value!));

    public void DescreverNo(JsonArray exigencias)
    {
        ArgumentNullException.ThrowIfNull(exigencias);
        foreach ((int posicao, ModeloDaExigencia modelo) in Modelos)
        {
            exigencias[posicao]!["modelo"] = DescricaoDoModelo(modelo);
        }
    }

    private static JsonObject DescricaoDoModelo(ModeloDaExigencia modelo) => new()
    {
        ["nomeArquivo"] = modelo.NomeArquivo,
        ["formato"] = ModeloDeDocumento.TokenDe(modelo.Formato),
        ["hashSha256"] = modelo.HashSha256,
    };
}
