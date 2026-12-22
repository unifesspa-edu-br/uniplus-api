namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A versão publicada com a exigência condicionada ao vínculo ativo de graduação, que vem do SIGAA, é lida de volta com
/// a mesma condição e a mesma origem do dado, sem depender do cadastro atual.
/// </summary>
public sealed class VinculoComAUnifesspaNaVersaoPublicadaTests
{
    private const string Codigo = "VINCULO_ATIVO_GRADUACAO_UNIFESSPA";

    private static readonly CodigoDoFormulario Formulario = CodigoDoFormulario.Criar("HABILITACAO").Value!;

    private static readonly MetadadoDadoCongelado Vinculo = new(Codigo, TipoDoDado.SimOuNao, OrigemDado.Integracao,
        QuantidadeDeValores.ValorUnico, "HABILITACAO", $"INTEGRACAO:{Codigo}", null, null);

    [Fact(DisplayName = "O vínculo ativo citado na exigência volta igual na leitura, com a origem Integração, e o hash se mantém")]
    public void EscreverELer_ExigenciaPeloVinculo_VoltaIgual()
    {
        EntradaCanonicalizacao entrada = EntradaComExigenciaPeloVinculo();
        SnapshotCanonico original = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        DocumentoCongelado congelado = new(original.Bytes, original.SchemaVersion, original.AlgoritmoHash, entrada.HashDocumento);

        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(
            VersaoConfiguracao.Abrir(entrada.Processo.Id, congelado, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch));

        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        lido.Value!.DadosDeCatalogo.MetadadosDadosCongelados.Should().ContainKey(Codigo).WhoseValue.Should().BeEquivalentTo(Vinculo);
        ConferirCondicaoEHash(entrada, original, lido.Value);
    }

    private static void ConferirCondicaoEHash(EntradaCanonicalizacao entrada, SnapshotCanonico original, EnvelopeReidratado lido)
    {
        CondicaoGatilho condicao = lido.Configuracao.Exigencias.DocumentosExigidos.Should().ContainSingle().Subject.Condicoes.Should().ContainSingle().Subject;
        (condicao.Dado, condicao.Operador, condicao.Valor.GetBoolean()).Should().Be((Codigo, Operador.Igual, true));
        SnapshotCanonico recodificado = new SnapshotPublicacaoCanonicalizer().Canonicalizar(
            entrada with { ConfiguracaoPublicada = lido.Configuracao, DadosDeCatalogo = lido.DadosDeCatalogo });
        PerfilCanonicoV1.Instancia.HashHex(recodificado.Bytes).Should().Be(PerfilCanonicoV1.Instancia.HashHex(original.Bytes));
    }

    private static EntradaCanonicalizacao EntradaComExigenciaPeloVinculo()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        DefinirExigenciaDaHabilitacao(entrada.Processo);
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        return entrada with
        {
            DadosDeCatalogo = new(
                MetadadosDadosCongelados: new Dictionary<string, MetadadoDadoCongelado>(StringComparer.Ordinal) { [Codigo] = Vinculo },
                TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }),
        };
    }

    private static void DefinirExigenciaDaHabilitacao(ProcessoSeletivo processo)
    {
        FaseCronograma habilitacao = Habilitacao();
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, habilitacao], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirFormulario(new(Formulario, habilitacao.Id, Obrigatorio: true), null, FormularioDeTeste.Paginas(), null,
            new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().NaFase(habilitacao.Id).NoFormulario(Formulario)
            .Condicional([CondicaoGatilho.Criar(0, Codigo, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!])
            .Criar().Value!;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]).IsSuccess.Should().BeTrue();
    }

    private static FaseCronograma Habilitacao() => FaseCronograma.Criar(ChaveLocal.Criar("habilitacao").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HABILITACAO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false).ComChamadas(true),
        new DecisoesDeCronogramaDaFase(2, new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), []).Value!;
}
