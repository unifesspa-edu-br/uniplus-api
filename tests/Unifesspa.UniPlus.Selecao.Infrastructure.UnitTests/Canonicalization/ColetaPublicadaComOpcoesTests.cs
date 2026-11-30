namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;

public sealed class ColetaPublicadaComOpcoesTests
{
    [Fact]
    public void Reidratar_QuantidadesCongeladas_PreservaColetaEHash()
    {
        EntradaCanonicalizacao entrada = Entrada();
        SnapshotPublicacaoCanonicalizer canonicalizador = new();
        SnapshotCanonico original = canonicalizador.Canonicalizar(entrada);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(Versao(original, entrada));
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        lido.Value!.Configuracao.Coleta.OpcoesDosDados.Single().QuantidadeMinimaDeEscolhas.Should().Be(1);
        lido.Value.Configuracao.Coleta.OpcoesDosDados.Single().QuantidadeMaximaDeEscolhas.Should().Be(2);
        SnapshotCanonico repetido = canonicalizador.Canonicalizar(entrada with { ConfiguracaoPublicada = lido.Value.Configuracao });
        PerfilCanonicoV1.Instancia.HashHex(repetido.Bytes).Should().Be(PerfilCanonicoV1.Instancia.HashHex(original.Bytes));
    }

    private static EntradaCanonicalizacao Entrada()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        entrada = entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        ConfiguracaoDeclarada declarada = entrada.Processo.Declaracao();
        OpcaoDeclaradaFato opcao = OpcaoDeclaradaFato.Criar("DADO", "A", "A", 0).Value!;
        ColetaDeclarada coleta = ColetaDeclarada.ComOpcoesDosDados([new("DADO", [opcao], 1, 2)], [], [], [], [], [], null);
        ConfiguracaoPublicada publicada = new(declarada.Cronograma, declarada.Avaliacao, declarada.Vagas,
            declarada.Exigencias, coleta, declarada.DivulgacaoETaxa, null);
        return entrada with { ConfiguracaoPublicada = publicada };
    }

    private static VersaoConfiguracao Versao(SnapshotCanonico snapshot, EntradaCanonicalizacao entrada)
    {
        DocumentoCongelado documento = new(snapshot.Bytes, snapshot.SchemaVersion, snapshot.AlgoritmoHash, entrada.HashDocumento);
        return VersaoConfiguracao.Abrir(entrada.Processo.Id, documento, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
    }
}
