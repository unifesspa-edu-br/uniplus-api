namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Text.Json.Nodes;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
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
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo("ISENCAO_DA_TAXA", codigo, "Motivo fictício", FundamentoIsencao.CadastroUnico.Codigo(), SentidoDoMotivo.Desfavoravel)).Value!;
        banco.Add(motivo);
        await banco.SaveChangesAsync();
        return codigo;
    }

    public static void Incluir(JsonObject documento, string codigo)
    {
        documento["motivosDeDecisao"] = new JsonArray(new JsonObject
        {
            ["faseChave"] = documento["cronograma"]!["fases"]![0]!["chave"]!.GetValue<string>(),
            ["tipoDeDecisaoCodigo"] = "ISENCAO_DA_TAXA",
            ["codigo"] = codigo,
        });
    }
}
