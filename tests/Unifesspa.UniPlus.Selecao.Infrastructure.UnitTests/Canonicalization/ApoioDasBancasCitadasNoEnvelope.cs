namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Cenarios;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Monta, no envelope da versão atual, uma fase e uma etapa com as publicações previstas e as bancas que o teste declara.</summary>
internal static class ApoioDasBancasCitadasNoEnvelope
{
    internal static ChaveLocal Chave(string valor = "banca") => ChaveLocal.Criar(valor).Value;

    internal static TipoDeBancaCopiado Tipo() => new(Guid.NewGuid(), TipoDeBanca.AnaliseDocumental, "Banca", PapelDaBanca.AvaliaOMerito, false, false, []);

    internal static byte[] Bytes(JsonObject envelope) => PerfilCanonicoV1.Instancia.Serializar(envelope);

    internal static string Hash(JsonObject envelope) => PerfilCanonicoV1.Instancia.HashHex(Bytes(envelope));

    internal static void RetirarDeclaracoesDaVersao0068(JsonObject envelope)
    {
        envelope.Remove("tipoDeAtoDeReferenciaDaAnalise");
        IEnumerable<JsonNode?> fases = envelope["cronogramaFases"]?["fases"]?.AsArray() ?? [];
        IEnumerable<JsonNode?> etapas = envelope["etapas"]?.AsArray() ?? [];
        foreach (JsonNode? fase in fases) RetirarDeclaracoesDasBancas(fase?["bancasRequeridas"]);
        foreach (JsonNode? etapa in etapas) RetirarDeclaracoesDasBancas(etapa?["bancas"]);
    }

    private static void RetirarDeclaracoesDasBancas(JsonNode? bancas)
    {
        foreach (JsonNode? banca in bancas?.AsArray() ?? [])
            foreach (string chave in ChavesDaBancaNoEnvelope.DaEtapa("0.0.68").Except(ChavesDaBancaNoEnvelope.DaEtapa("0.0.67")))
                banca!.AsObject().Remove(chave);
    }

    internal static JsonObject Fase(ProdutoDaFase[] produtos, params BancaRequerida[] bancas)
    {
        OrigemDoTipoDeFase origem = OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "SELECAO", OrigemDataFase.NoEdital, false, false, false, false);
        FaseCronograma fase = FaseCronograma.Reidratar(ChaveLocal.Criar("fase").Value, Guid.NewGuid(), origem,
            new DecisoesDeCronogramaDaFase(1, null, null, null), new PublicacoesDaFase(produtos, null), bancas);

        return JsonNode.Parse(Bytes(ApoioDasIdentidadesDasBancasNoEnvelope.SerializarFase(fase)))!.AsObject();
    }

    internal static JsonObject Etapas(ProdutoDaEtapa[] produtos, params BancaDaEtapa[] bancas)
    {
        ProcessoSeletivo processo = ProcessoComEtapaBuilder.Criar();
        EtapaProcesso etapa = processo.Etapas.Single();
        etapa.DefinirBancas(bancas);
        etapa.DefinirProdutos(produtos);
        JsonObject documento = new() { ["etapas"] = ApoioDasIdentidadesDasBancasNoEnvelope.SerializarEtapas(processo) };

        return JsonNode.Parse(Bytes(documento))!.AsObject();
    }

    internal static ProdutoDaFase ProdutoDeFase(string? responsavel, Guid? id, params (string Chave, Guid? Id)[] publicam) =>
        ProdutoDaFase.Reidratar(Guid.NewGuid(), "RESULTADO", null, Bancas(responsavel, id, publicam));

    internal static ProdutoDaEtapa ProdutoDeEtapa(string? responsavel, Guid? id, params (string Chave, Guid? Id)[] publicam) =>
        ProdutoDaEtapa.Reidratar(Guid.NewGuid(), "RESULTADO", null, Bancas(responsavel, id, publicam));

    private static BancasCongeladasDaPublicacaoPrevista Bancas(string? responsavel, Guid? id, (string Chave, Guid? Id)[] publicam) =>
        new(responsavel, id, [.. publicam.Select(banca => new BancaQuePublicaCongelada(Chave(banca.Chave), banca.Id))]);
}
