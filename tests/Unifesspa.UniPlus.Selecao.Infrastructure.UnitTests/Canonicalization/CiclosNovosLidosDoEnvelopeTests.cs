namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class CiclosNovosLidosDoEnvelopeTests
{
    private static readonly Guid AtoRetificado = new("3333aaaa-0000-4000-8000-000000000001");
    private static readonly FaseCronograma Fase = CronogramaComPreliminaresDeTeste.Fase();
    private static readonly EtapaProcesso Etapa = CronogramaComPreliminaresDeTeste.Etapa();

    private static IdentidadeDoItemDoEdital[] DoisCiclos() =>
        [CronogramaComPreliminaresDeTeste.PreliminarDaEtapa(Etapa), CronogramaComPreliminaresDeTeste.PreliminarDaFase(Fase)];

    // O envelope é lido dos bytes gravados, em que o identificador é texto: a ida e volta passa pelo perfil canônico.
    private static JsonObject Envelope(params IdentidadeDoItemDoEdital[] ciclosNovos) => JsonNode.Parse(
        PerfilCanonicoV1.Instancia.Serializar(new JsonObject
        {
            ["retificacao"] = SerializacaoDaRetificacao.Serializar(new RetificacaoDoEdital(AtoRetificado, "Correção do prazo de recurso", ciclosNovos)),
        }))!.AsObject();

    private static JsonObject Item(JsonObject envelope, int indice) => envelope["retificacao"]!["ciclosNovos"]![indice]!.AsObject();

    private static LeitorEnvelope Ler(JsonObject envelope, out RetificacaoDoEdital? lida)
    {
        LeitorEnvelope leitor = new();
        lida = LeituraDaRetificacao.LerRetificacao(leitor, envelope, [Fase], [Etapa]);
        return leitor;
    }

    private static void DeveRecusarNoCaminho(JsonObject envelope, string caminho, string detalhe)
    {
        LeitorEnvelope leitor = Ler(envelope, out RetificacaoDoEdital? lida);

        leitor.Falhou.Should().BeTrue();
        lida.Should().BeNull();
        leitor.Erro.Code.Should().Be("EnvelopeCodec.EnvelopeMalformado");
        leitor.Erro.Message.Should().Contain($"'{caminho}'").And.Contain(detalhe);
    }

    [Fact(DisplayName = "Os ciclos gravados voltam como as identidades do cronograma, na ordem gravada")]
    public void Ler_IdaEVolta_DevolveAsMesmasIdentidades()
    {
        IdentidadeDoItemDoEdital[] gravados = DoisCiclos();

        LeitorEnvelope leitor = Ler(Envelope(gravados), out RetificacaoDoEdital? lida);

        leitor.Falhou.Should().BeFalse();
        lida!.EditalRetificadoId.Should().Be(AtoRetificado);
        lida.CiclosNovos.Should().Equal(gravados);
    }

    [Fact(DisplayName = "A lista vazia volta vazia")]
    public void Ler_ListaVazia_DevolveVazia()
    {
        LeitorEnvelope leitor = Ler(Envelope(), out RetificacaoDoEdital? lida);

        leitor.Falhou.Should().BeFalse();
        lida!.CiclosNovos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Recusa o bloco sem a chave da lista")]
    public void Ler_SemAChaveDaLista_Recusa()
    {
        JsonObject envelope = Envelope(DoisCiclos());
        envelope["retificacao"]!.AsObject().Remove("ciclosNovos");

        DeveRecusarNoCaminho(envelope, "retificacao", "'ciclosNovos' está ausente");
    }

    [Theory(DisplayName = "Recusa o item sem uma das chaves")]
    [InlineData("lugar")]
    [InlineData("atoCodigo")]
    [InlineData("papel")]
    public void Ler_ItemSemChave_Recusa(string chave)
    {
        JsonObject envelope = Envelope(DoisCiclos());
        Item(envelope, 1).Remove(chave);

        DeveRecusarNoCaminho(envelope, "retificacao.ciclosNovos[1]", $"'{chave}' está ausente");
    }

    [Fact(DisplayName = "Recusa a chave que não pertence ao item")]
    public void Ler_ChaveIntrusaNoItem_Recusa()
    {
        JsonObject envelope = Envelope(DoisCiclos());
        Item(envelope, 0)["observacao"] = "texto";

        DeveRecusarNoCaminho(envelope, "retificacao.ciclosNovos[0]", "'observacao' não pertence");
    }

    [Fact(DisplayName = "Recusa a chave que não pertence ao lugar do item")]
    public void Ler_ChaveIntrusaNoLugar_Recusa()
    {
        JsonObject envelope = Envelope(DoisCiclos());
        Item(envelope, 0)["lugar"]!["chave"] = "etapa_prova";

        DeveRecusarNoCaminho(envelope, "retificacao.ciclosNovos[0].lugar", "'chave' não pertence");
    }

    [Fact(DisplayName = "Recusa o tipo de lugar que não é fase nem etapa")]
    public void Ler_TipoDeLugarDesconhecido_Recusa()
    {
        JsonObject envelope = Envelope(DoisCiclos());
        Item(envelope, 1)["lugar"]!["tipo"] = "BANCA";

        DeveRecusarNoCaminho(envelope, "retificacao.ciclosNovos[1].lugar.tipo", "esperado FASE ou ETAPA");
    }

    [Fact(DisplayName = "Recusa o papel que o vocabulário não conhece")]
    public void Ler_PapelDesconhecido_Recusa()
    {
        JsonObject envelope = Envelope(DoisCiclos());
        Item(envelope, 0)["papel"] = "PROVISORIO";

        DeveRecusarNoCaminho(envelope, "retificacao.ciclosNovos[0].papel", "vocabulário");
    }

    [Fact(DisplayName = "Recusa o item cuja fase ou etapa não está no cronograma do mesmo documento")]
    public void Ler_LugarForaDoCronograma_Recusa()
    {
        JsonObject envelope = Envelope(DoisCiclos());
        Item(envelope, 1)["lugar"]!["id"] = "9999ffff-0000-4000-8000-000000000009";

        DeveRecusarNoCaminho(envelope, "retificacao.ciclosNovos[1]", "não existe no cronograma nem nas etapas");
    }

    [Fact(DisplayName = "Recusa o item cujo tipo de ato o lugar não publica")]
    public void Ler_AtoQueOLugarNaoPublica_Recusa()
    {
        JsonObject envelope = Envelope(DoisCiclos());
        Item(envelope, 0)["atoCodigo"] = "RESULTADO_PRELIMINAR_INEXISTENTE";

        DeveRecusarNoCaminho(envelope, "retificacao.ciclosNovos[0]", "não existe no cronograma nem nas etapas");
    }
}
