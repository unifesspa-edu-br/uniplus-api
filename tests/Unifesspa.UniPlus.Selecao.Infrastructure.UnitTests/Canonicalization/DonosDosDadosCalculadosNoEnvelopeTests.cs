namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;

public sealed class DonosDosDadosCalculadosNoEnvelopeTests
{
    [Fact(DisplayName = "A lista dos donos dos dados calculados escrita no envelope volta igual na leitura, e a recodificação mantém o hash")]
    public void EscreverELer_ListaNaoVazia_VoltaIgualEMantemOHash()
    {
        EntradaCanonicalizacao entrada = EntradaComDonos();
        SnapshotPublicacaoCanonicalizer canonicalizador = new();
        SnapshotCanonico original = canonicalizador.Canonicalizar(entrada);
        DocumentoCongelado congelado = new(original.Bytes, original.SchemaVersion, original.AlgoritmoHash, entrada.HashDocumento);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(entrada.Processo.Id, congelado, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);

        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);

        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        IReadOnlyList<FormulariosDonosDosDadosCalculados.DonoDoDado> donos = lido.Value!.Configuracao.DonosDosDadosCalculados;
        donos.Select(static d => (d.Dado, d.FormularioCodigo)).Should().Equal(("FAIXA_ETARIA", "COMPLEMENTO"), ("MODALIDADE", "INSCRICAO"));
        SnapshotCanonico recodificado = canonicalizador.Canonicalizar(entrada with { ConfiguracaoPublicada = lido.Value.Configuracao });
        PerfilCanonicoV1.Instancia.HashHex(recodificado.Bytes).Should().Be(PerfilCanonicoV1.Instancia.HashHex(original.Bytes));
    }

    private static EntradaCanonicalizacao EntradaComDonos()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();

        return entrada with
        {
            DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }),
            DonosDosDadosCalculados = [new("MODALIDADE", "INSCRICAO"), new("FAIXA_ETARIA", "COMPLEMENTO")],
        };
    }
}
