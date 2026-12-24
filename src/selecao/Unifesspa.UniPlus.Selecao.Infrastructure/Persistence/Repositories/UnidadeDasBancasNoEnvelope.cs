namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>
/// Lê, de uma versão congelada, a fase que contém a etapa e a unidade que cuida das bancas dela. As duas saem do mesmo texto. A
/// etapa sem declaração não tem a chave; a declaração que não se lê interrompe a leitura, e nunca vale como ausência.
/// </summary>
internal static class UnidadeDasBancasNoEnvelope
{
    internal static UnidadeDaFase? DaEtapa(string? congelado, Guid etapaId)
    {
        FaseDaVersaoPublicada? fase = FasesNoEnvelope.Das(congelado).FirstOrDefault(f => f.Etapas.Any(e => e.Id == etapaId));

        return fase is null
            ? null
            : UnidadeQueCuidaDasBancas.Da(fase.Id, fase.UnidadeResponsavelOrigemId, Declarada(congelado!, etapaId));
    }

    private static Guid? Declarada(string congelado, Guid etapaId)
    {
        LeitorEnvelope leitor = new();
        JsonArray etapas = leitor.Array(JsonNode.Parse(congelado)!.AsObject(), "etapas", "$");
        Guid? declarada = Declarada(leitor, etapas, etapaId);

        return leitor.Falhou ? throw new PayloadForaDoPerfilCanonicoException(leitor.Erro.Message) : declarada;
    }

    private static Guid? Declarada(LeitorEnvelope leitor, JsonArray etapas, Guid etapaId)
    {
        for (int i = 0; !leitor.Falhou && i < etapas.Count; i++)
        {
            JsonObject etapa = leitor.ItemObjeto(etapas, i, "etapas");
            if (leitor.Identificador(etapa, "id", $"etapas[{i}]") == etapaId)
            {
                return UnidadeNoRegistroPublicado.DeclaradaNaEtapa(leitor, etapa, $"etapas[{i}]")?.OrigemId;
            }
        }

        return null;
    }
}
