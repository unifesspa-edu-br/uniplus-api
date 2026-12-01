namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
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

    [Fact]
    public void Canonicalizar_ColetaDaRaizEquivalente_PreservaBytesHashELimites()
    {
        EntradaCanonicalizacao entrada = Entrada();
        SnapshotPublicacaoCanonicalizer canonicalizador = new();
        SnapshotCanonico esperado = canonicalizador.Canonicalizar(entrada);
        OpcaoDoDado[] opcoes = [OpcaoDoDado.Criar("DADO", "A", "A", 0).Value!, OpcaoDoDado.Criar("DADO", "B", "B", 1).Value!];
        entrada.Processo.DefinirOpcoesDoDado("DADO", [.. opcoes.Select((o, i) => new OpcaoNoDocumento(i, o.Codigo, o.Rotulo))], 1, 2, new(true, true, [], "Nome do dado"), CatalogoDeLeiautesDoInep.Padrao).IsSuccess.Should().BeTrue();
        ConfiguracaoDeclarada declarada = entrada.Processo.Declaracao();
        ConfiguracaoPublicada publicada = new(declarada.Cronograma, declarada.Avaliacao, declarada.Vagas,
            declarada.Exigencias, declarada.Coleta, declarada.DivulgacaoETaxa, null);

        SnapshotCanonico obtido = canonicalizador.Canonicalizar(entrada with { ConfiguracaoPublicada = publicada });

        obtido.Bytes.Should().Equal(esperado.Bytes);
        PerfilCanonicoV1.Instancia.HashHex(obtido.Bytes).Should().Be(PerfilCanonicoV1.Instancia.HashHex(esperado.Bytes));
        ConferirLimites(obtido, entrada);
    }

    private static void ConferirLimites(SnapshotCanonico obtido, EntradaCanonicalizacao entrada)
    {
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(Versao(obtido, entrada));
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        lido.Value!.Configuracao.Coleta.OpcoesDosDados.Single().QuantidadeMinimaDeEscolhas.Should().Be(1);
        lido.Value.Configuracao.Coleta.OpcoesDosDados.Single().QuantidadeMaximaDeEscolhas.Should().Be(2);
    }

    private static EntradaCanonicalizacao Entrada()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        entrada = entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        ConfiguracaoDeclarada declarada = entrada.Processo.Declaracao();
        OpcaoDoDado opcao = OpcaoDoDado.Criar("DADO", "A", "A", 0).Value!;
        ColetaDeclarada coleta = ColetaDeclarada.ComOpcoesDosDados([new("DADO", [opcao, OpcaoDoDado.Criar("DADO", "B", "B", 1).Value!], 1, 2)], [], [], [], [], [], null);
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
