namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Text.Json.Nodes;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

internal static class MotivoDoCadastroDeTeste
{
    private const string JustificativaDaInclusao = "Necessário para a nova configuração";

    public static async Task<string> SemearAsync(IServiceProvider servicos)
    {
        string codigo = $"TESTE_{Guid.CreateVersion7():N}".ToUpperInvariant();
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo("ANALISE_DOCUMENTAL", codigo, "Motivo fictício", null, SentidoDoMotivo.Desfavoravel)).Value!;
        banco.Add(motivo);
        await banco.SaveChangesAsync();
        return codigo;
    }

    public static async Task DesativarAsync(IServiceProvider servicos, string codigo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        MotivoDeDecisao motivo = banco.Set<MotivoDeDecisao>().AsEnumerable().Single(m => m.Codigo.Valor == codigo);
        motivo.Desativar();
        await banco.SaveChangesAsync();
    }

    public static async Task<Guid> SemearIdAsync(IServiceProvider servicos)
    {
        string codigo = await SemearAsync(servicos);
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return banco.Set<MotivoDeDecisao>().AsEnumerable().Single(m => m.Codigo.Valor == codigo).Id;
    }

    public static void IncluirParaPublicacao(JsonObject documento, string codigo)
    {
        JsonObject fase = documento["cronograma"]!["fases"]![0]!.AsObject();
        IncluirNaFase(documento, fase, codigo);
        JsonArray motivos = documento["motivosDeDecisao"]!.AsArray();
        JsonNode motivo = motivos[^1]!;
        motivos.RemoveAt(motivos.Count - 1);
        motivos.Insert(0, motivo);
    }

    public static void Incluir(JsonObject documento, string codigo)
    {
        JsonObject fase = documento["cronograma"]!["fases"]![0]!.AsObject();
        documento.ObterOuCriarLista("motivosDeDecisao").Insert(0, Motivo(fase, codigo, "faseChave"));
    }

    public static void IncluirNaFase(JsonObject documento, JsonObject fase, string codigo) =>
        IncluirNoLugar(documento, fase, codigo, "faseChave");

    public static void IncluirNaFaseDeProcessoPublicado(JsonObject documento, JsonObject fase, string codigo)
    {
        IncluirNaFase(documento, fase, codigo);
        documento["motivosDeDecisao"]!.AsArray()[^1]!["justificativaDaInclusao"] = JustificativaDaInclusao;
    }

    public static void IncluirNaEtapa(JsonObject documento, JsonObject etapa, string codigo) =>
        IncluirNoLugar(documento, etapa, codigo, "etapaChave");

    private static void IncluirNoLugar(JsonObject documento, JsonObject lugar, string codigo, string chave)
    {
        lugar.ObterOuCriarLista("tiposDeDecisao").Add("ANALISE_DOCUMENTAL");
        documento.ObterOuCriarLista("motivosDeDecisao").Add(Motivo(lugar, codigo, chave));
    }

    private static JsonObject Motivo(JsonObject lugar, string codigo, string chave) => new()
    {
        [chave] = lugar["chave"]!.GetValue<string>(),
        ["tipoDeDecisaoCodigo"] = "ANALISE_DOCUMENTAL",
        ["codigo"] = codigo,
    };
}
