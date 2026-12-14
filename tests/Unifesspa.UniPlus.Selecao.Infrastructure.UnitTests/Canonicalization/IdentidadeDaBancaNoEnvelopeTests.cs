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
