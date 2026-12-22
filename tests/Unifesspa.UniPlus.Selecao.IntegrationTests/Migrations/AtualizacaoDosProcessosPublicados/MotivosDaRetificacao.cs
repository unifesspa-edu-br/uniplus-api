namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

internal static class MotivosDaRetificacao
{
    internal static async Task<IReadOnlyList<string>> CadastrarAsync(UniPlusDbContext banco, JsonElement documento, string arquivo)
    {
        HashSet<string> existentes = (await banco.Set<MotivoDeDecisao>().ToListAsync())
            .Select(motivo => $"{motivo.Tipo.Codigo()}|{motivo.Codigo.Valor}").ToHashSet(StringComparer.Ordinal);
        List<string> cadastrados = [];
        foreach (JsonElement motivo in documento.GetProperty("motivosDeDecisao").EnumerateArray())
            CadastrarSeAusente(banco, motivo, existentes, cadastrados, arquivo);
        return cadastrados;
    }

    private static void CadastrarSeAusente(UniPlusDbContext banco, JsonElement motivo, HashSet<string> existentes, List<string> cadastrados, string arquivo)
    {
        string chave = $"{Texto(motivo, "tipoDeDecisaoCodigo")}|{Texto(motivo, "codigo")}";
        if (existentes.Add(chave))
        {
            banco.Add(Criar(motivo, arquivo, chave));
            cadastrados.Add(chave);
        }
    }

    private static MotivoDeDecisao Criar(JsonElement motivo, string arquivo, string chave)
    {
        SentidoDoMotivo sentido = CatalogoDe<SentidoDoMotivo>.Obter(Texto(motivo, "sentido"));
        Result<MotivoDeDecisao> resultado = MotivoDeDecisao.Criar(new CamposDoMotivo(
            Texto(motivo, "tipoDeDecisaoCodigo"), Texto(motivo, "codigo"), Texto(motivo, "descricao"), null, sentido));
        return resultado.IsSuccess ? resultado.Value! : throw new InvalidOperationException(
            $"{arquivo}, motivo {chave}: {string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message))}");
    }

    private static string Texto(JsonElement elemento, string propriedade) =>
        elemento.GetProperty(propriedade).GetString() ?? throw new InvalidDataException($"Campo {propriedade} ausente.");
}
