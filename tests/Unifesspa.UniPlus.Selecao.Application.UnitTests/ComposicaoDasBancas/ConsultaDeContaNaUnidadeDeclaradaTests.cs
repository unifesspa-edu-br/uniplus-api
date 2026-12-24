namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A consulta de conta para designar segue a unidade que a etapa declara; sem declaração e na banca da fase, a da fase.</summary>
public sealed class ConsultaDeContaNaUnidadeDeclaradaTests
{
    public static TheoryData<TipoDeBanca> BancasDaEtapa => [TipoDeBanca.Heteroidentificacao, TipoDeBanca.AnaliseDeRecursos];

    [Theory(DisplayName = "Com a unidade declarada, só quem designa nela consulta a conta para a banca da etapa, inclusive a de recurso")]
    [MemberData(nameof(BancasDaEtapa))]
    public async Task Consultar_EtapaComDeclaracao_SoNaDeclarada(TipoDeBanca tipo)
    {
        (await ConsultarNaEtapaAsync(tipo, UnidadesDeTeste.Cga, UnidadesDeTeste.Cga.OrigemId)).IsSuccess.Should().BeTrue();
        ConferirNaoEncontrada(await ConsultarNaEtapaAsync(tipo, UnidadesDeTeste.Cga, UnidadesDeTeste.Ceps.OrigemId));
        ConferirNaoEncontrada(await ConsultarNaEtapaAsync(tipo, UnidadesDeTeste.Cga, Guid.CreateVersion7()));
    }

    [Theory(DisplayName = "Sem declaração, quem designa na unidade da fase consulta a conta para a banca da etapa")]
    [MemberData(nameof(BancasDaEtapa))]
    public async Task Consultar_EtapaSemDeclaracao_NaDaFase(TipoDeBanca tipo)
    {
        (await ConsultarNaEtapaAsync(tipo, null, UnidadesDeTeste.Ceps.OrigemId)).IsSuccess.Should().BeTrue();
        ConferirNaoEncontrada(await ConsultarNaEtapaAsync(tipo, null, UnidadesDeTeste.Cga.OrigemId));
    }

    [Fact(DisplayName = "A banca da própria fase segue a unidade da fase, mesmo com declaração na etapa")]
    public async Task Consultar_BancaDaFase_SegueAFase()
    {
        (await ConsultarNaFaseAsync(UnidadesDeTeste.Ceps.OrigemId)).IsSuccess.Should().BeTrue();
        ConferirNaoEncontrada(await ConsultarNaFaseAsync(UnidadesDeTeste.Cga.OrigemId));
    }

    private static async Task<Result<ContaParaDesignacaoDto>> ConsultarNaEtapaAsync(
        TipoDeBanca tipo, UnidadeResponsavelSnapshot? declarada, Guid unidadeDeQuemConsulta)
    {
        ConfiguracaoPublicada configuracao = ComBancaNaEtapa(tipo, declarada, out EnvelopeReidratado documento);
        EtapaProcesso etapa = configuracao.Avaliacao.Etapas.Single();

        return await ConsultarAsync(documento, unidadeDeQuemConsulta, etapa.Bancas.Single().Id, etapa.Id);
    }

    private static async Task<Result<ContaParaDesignacaoDto>> ConsultarNaFaseAsync(Guid unidadeDeQuemConsulta)
    {
        ConfiguracaoPublicada configuracao = ComBancaNaEtapa(TipoDeBanca.Heteroidentificacao, UnidadesDeTeste.Cga, out EnvelopeReidratado documento);

        return await ConsultarAsync(documento, unidadeDeQuemConsulta, configuracao.Cronograma.CronogramaFases.Single().BancasRequeridas.First().Id, null);
    }

    private static async Task<Result<ContaParaDesignacaoDto>> ConsultarAsync(EnvelopeReidratado documento, Guid unidade, Guid banca, Guid? etapa)
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.UnidadeConcedida = unidade;
        c.Codecs.Reidratar(default!).ReturnsForAnyArgs(Result<EnvelopeReidratado>.Success(documento));

        return await c.Consultar(c.Consulta(banca: (documento.Configuracao.Cronograma.CronogramaFases.Single().Id, banca), etapa: etapa));
    }

    private static ConfiguracaoPublicada ComBancaNaEtapa(TipoDeBanca tipo, UnidadeResponsavelSnapshot? declarada, out EnvelopeReidratado documento)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU");
        processo.Etapas.Single().DefinirBancas([BancasDeTeste.DaEtapa(tipo)]);
        processo.Etapas.Single().DefinirUnidadeDasBancas(declarada);
        documento = ApoioDoFormularioApresentado.EnvelopeDoProcesso(processo, []);

        return documento.Configuracao;
    }

    private static void ConferirNaoEncontrada(Result<ContaParaDesignacaoDto> resultado) =>
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
}
