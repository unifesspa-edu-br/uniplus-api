namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Text.Json.Nodes;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

internal static class MotivoDoCadastroDeTeste
{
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

    public static void IncluirParaPublicacao(JsonObject documento, string codigo)
    {
        Incluir(documento, codigo);
        JsonObject fase = documento["cronograma"]!["fases"]![0]!.AsObject();
        JsonArray tipos = fase.ObterOuCriarLista("tiposDeDecisao");
        tipos.Add("ANALISE_DOCUMENTAL");
    }

    public static void Incluir(JsonObject documento, string codigo)
    {
        JsonArray motivos = documento.ObterOuCriarLista("motivosDeDecisao");
        motivos.Insert(0, new JsonObject
        {
            ["faseChave"] = documento["cronograma"]!["fases"]![0]!["chave"]!.GetValue<string>(),
            ["tipoDeDecisaoCodigo"] = "ANALISE_DOCUMENTAL",
            ["codigo"] = codigo,
        });
    }
}
