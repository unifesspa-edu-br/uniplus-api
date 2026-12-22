namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Publicacoes.Domain.ValueObjects;
using Unifesspa.UniPlus.Publicacoes.Infrastructure.Persistence;

internal static class TiposDeAtoDaRetificacao
{
    internal static async Task<IReadOnlyList<string>> CadastrarAsync(UniPlusDbContext banco, JsonElement documento, JsonElement fonte)
    {
        HashSet<string> necessarios = CodigosCitadosNoDocumento.Ler(documento, "atoCodigo", "publicacaoDeReferenciaAtoCodigo");
        List<TipoAtoPublicado> existentes = await banco.TiposAtoPublicado.ToListAsync();
        Dictionary<string, JsonElement> disponiveis = fonte.EnumerateArray()
            .ToDictionary(item => Texto(item, "codigo")!, StringComparer.Ordinal);
        List<string> cadastrados = [];
        foreach (string codigo in necessarios.Order(StringComparer.Ordinal))
            if (!existentes.Any(tipo => tipo.Codigo == codigo))
                Cadastrar(banco, disponiveis, cadastrados, codigo);
        await banco.SaveChangesAsync();
        return cadastrados;
    }

    private static void Cadastrar(UniPlusDbContext banco, Dictionary<string, JsonElement> disponiveis,
        List<string> cadastrados, string codigo)
    {
        if (!disponiveis.TryGetValue(codigo, out JsonElement entrada))
            throw new InvalidDataException($"Tipo de ato ausente do catálogo: {codigo}.");
        banco.TiposAtoPublicado.Add(Criar(entrada));
        cadastrados.Add(codigo);
    }

    private static TipoAtoPublicado Criar(JsonElement entrada)
    {
        DeclaracaoDoTipoAtoPublicado declaracao = new(
            Texto(entrada, "codigo"), Texto(entrada, "nome"), Booleano(entrada, "congelaConfiguracao"),
            Booleano(entrada, "unicoPorObjeto"), Booleano(entrada, "efeitoIrreversivel"), Booleano(entrada, "ehResultado"),
            Booleano(entrada, "publicavelComoAvulso"), Booleano(entrada, "exigeAtoCorrigido"),
            Data(entrada, "vigenciaInicio"), Data(entrada, "vigenciaFim"), Texto(entrada, "baseLegal"));
        Result<TipoAtoPublicado> resultado = TipoAtoPublicado.Criar(declaracao);
        return resultado.IsSuccess ? resultado.Value! : throw new InvalidOperationException(
            $"Tipo de ato {declaracao.Codigo}: {string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message))}");
    }

    private static string? Texto(JsonElement entrada, string propriedade) => entrada.GetProperty(propriedade).GetString();

    private static bool Booleano(JsonElement entrada, string propriedade) => entrada.GetProperty(propriedade).GetBoolean();

    private static DateOnly? Data(JsonElement entrada, string propriedade) =>
        Texto(entrada, propriedade) is { } valor ? DateOnly.ParseExact(valor, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : null;
}
