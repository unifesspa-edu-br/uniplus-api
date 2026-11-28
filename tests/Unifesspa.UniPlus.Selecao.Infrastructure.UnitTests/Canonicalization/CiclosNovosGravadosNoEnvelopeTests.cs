namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class CiclosNovosGravadosNoEnvelopeTests
{
    private static readonly Guid AtoRetificado = new("3333aaaa-0000-4000-8000-000000000001");
    private static readonly FaseCronograma Fase = CronogramaComPreliminaresDeTeste.Fase();
    private static readonly EtapaProcesso Etapa = CronogramaComPreliminaresDeTeste.Etapa();

    private static RetificacaoDoEdital Retificacao(params IdentidadeDoItemDoEdital[] ciclosNovos) =>
        new(AtoRetificado, "Correção do prazo de recurso", ciclosNovos);

    private static string Hash(RetificacaoDoEdital retificacao) =>
        PerfilCanonicoV1.Instancia.HashHex(PerfilCanonicoV1.Instancia.Serializar(
            new JsonObject { ["retificacao"] = SerializacaoDaRetificacao.Serializar(retificacao) }));

    [Fact(DisplayName = "Dois ciclos novos são gravados em ordem ordinal da identidade, com o lugar de fase e de etapa e o rótulo do papel")]
    public void Serializar_DoisCiclos_FixaOBlocoPorValor()
    {
        IdentidadeDoItemDoEdital daFase = CronogramaComPreliminaresDeTeste.PreliminarDaFase(Fase);
        IdentidadeDoItemDoEdital daEtapa = CronogramaComPreliminaresDeTeste.PreliminarDaEtapa(Etapa);

        JsonObject bloco = SerializacaoDaRetificacao.Serializar(Retificacao(daFase, daEtapa));

        bloco["ciclosNovos"]!.ToJsonString().Should().Be(
            "[{\"lugar\":{\"tipo\":\"ETAPA\",\"id\":\"5555eeee-0000-4000-8000-000000000001\"},\"atoCodigo\":\"RESULTADO_PRELIMINAR_PROVA\",\"papel\":\"PRELIMINAR\",\"contexto\":{\"papelRotulo\":\"Preliminar\"}},"
            + "{\"lugar\":{\"tipo\":\"FASE\",\"id\":\"4444dddd-0000-4000-8000-000000000001\"},\"atoCodigo\":\"RESULTADO_PRELIMINAR_CLASSIFICACAO\",\"papel\":\"PRELIMINAR\",\"contexto\":{\"papelRotulo\":\"Preliminar\"}}]");
        bloco["editalRetificadoId"]!.GetValue<Guid>().Should().Be(AtoRetificado);
        bloco["motivo"]!.GetValue<string>().Should().Be("Correção do prazo de recurso");
    }

    [Fact(DisplayName = "A retificação sem ciclo novo grava a lista vazia, nunca a omite")]
    public void Serializar_SemCiclos_GravaListaVazia()
    {
        JsonObject bloco = SerializacaoDaRetificacao.Serializar(Retificacao());

        bloco.ContainsKey("ciclosNovos").Should().BeTrue();
        bloco["ciclosNovos"]!.AsArray().Should().BeEmpty();
    }

    [Fact(DisplayName = "A ordem em que os ciclos chegam não muda o resumo da versão")]
    public void Resumo_MesmosCiclosEmOutraOrdem_Igual()
    {
        IdentidadeDoItemDoEdital daFase = CronogramaComPreliminaresDeTeste.PreliminarDaFase(Fase);
        IdentidadeDoItemDoEdital daEtapa = CronogramaComPreliminaresDeTeste.PreliminarDaEtapa(Etapa);

        Hash(Retificacao(daFase, daEtapa)).Should().Be(Hash(Retificacao(daEtapa, daFase)));
    }

    [Fact(DisplayName = "Ciclos novos diferentes dão resumos diferentes para a mesma retificação")]
    public void Resumo_CiclosDiferentes_Diferente()
    {
        IdentidadeDoItemDoEdital daFase = CronogramaComPreliminaresDeTeste.PreliminarDaFase(Fase);
        IdentidadeDoItemDoEdital daEtapa = CronogramaComPreliminaresDeTeste.PreliminarDaEtapa(Etapa);

        string[] resumos = [Hash(Retificacao()), Hash(Retificacao(daFase)), Hash(Retificacao(daEtapa)), Hash(Retificacao(daFase, daEtapa))];

        resumos.Distinct(StringComparer.Ordinal).Should().HaveCount(4);
    }
}
