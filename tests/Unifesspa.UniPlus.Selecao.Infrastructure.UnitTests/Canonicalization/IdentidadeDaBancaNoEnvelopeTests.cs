namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;

using static Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization.ApoioDasBancasCitadasNoEnvelope;

public sealed class IdentidadeDaBancaNoEnvelopeTests
{
    [Fact]
    public void Canonicalizar_ComItensEModalidades_PreservaBytesELeDaIdentidade()
    {
        EntradaCanonicalizacao entrada = EntradaComBanca();
        IdentidadeDaBanca banca = entrada.Processo.IdentidadesDasBancas.Single();
        SnapshotPublicacaoCanonicalizer canonicalizador = new();
        byte[] obtido = canonicalizador.Canonicalizar(entrada).Bytes;
        JsonObject anterior = JsonNode.Parse(obtido)!.AsObject();
        ConferenciaDaBancaNoEnvelope.Escrever(anterior["etapas"]![0]!["bancas"]![0]!.AsObject(),
            banca.FiltroDeModalidadesDeclarado, banca.ModalidadesDaConvocacao, banca.ItensDeConferencia);
        byte[] esperado = PerfilCanonicoV1.Instancia.Serializar(anterior);
        obtido.Should().Equal(esperado);
        canonicalizador.Canonicalizar(entrada).Bytes.Should().Equal(esperado);
    }

    private const string JsonDosItens = """{"itensDeConferencia":[{"chave":"a","texto":"Texto A","condicoes":null},{"chave":"b","texto":"Texto B","condicoes":null},{"chave":"c","texto":"Texto C","condicoes":null}]}""";

    [Fact]
    public void Itens_ComPosicoesForaDeOrdem_EscreveJsonHistoricoOrdenado()
    {
        JsonObject escrito = EscreverItens();

        escrito["itensDeConferencia"]!.AsArray().Select(item => item!["chave"]!.GetValue<string>())
            .Should().Equal("a", "b", "c");
        escrito.ToJsonString().Should().Be(JsonDosItens);
    }

    [Fact]
    public void Itens_EscritaLeituraEEscrita_PreservaJson()
    {
        JsonObject escrito = EscreverItens();
        LeitorEnvelope leitor = new();
        IReadOnlyList<ItemDeConferencia> lidos = ItensDeConferenciaNoEnvelope.Ler(leitor, JsonNode.Parse(escrito.ToJsonString())!.AsObject(), "banca");
        JsonObject reescrito = new();
        ItensDeConferenciaNoEnvelope.Escrever(reescrito, lidos);

        leitor.Falhou.Should().BeFalse();
        reescrito.ToJsonString().Should().Be(escrito.ToJsonString());
    }

    private static JsonObject EscreverItens()
    {
        ItemDeConferencia[] itens =
        [
            ItemDeConferencia.Criar(Chave("c"), "Texto C", 3),
            ItemDeConferencia.Criar(Chave("a"), "Texto A", 1),
            ItemDeConferencia.Criar(Chave("b"), "Texto B", 2)
        ];
        JsonObject escrito = new();
        ItensDeConferenciaNoEnvelope.Escrever(escrito, itens);
        return escrito;
    }

    private static EntradaCanonicalizacao EntradaComBanca()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        BancaDaEtapa banca = BancaDaEtapa.Criar(Chave(), Tipo());
        entrada.Processo.Etapas.Single().DefinirBancas([banca]);
        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(
            entrada.Processo.Id, entrada.Processo.UnidadeAdministradoraOrigemId, entrada.Processo.Declaracao());
        processo.IdentidadesDasBancas.Single(identidade => identidade.Id == banca.Id).ConciliarDeclaracao(
            new(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", new Guid("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"))], [ItemDeConferencia.Criar(Chave("documento"), "Documento", 1)]));
        return entrada with { Processo = processo };
    }
}
