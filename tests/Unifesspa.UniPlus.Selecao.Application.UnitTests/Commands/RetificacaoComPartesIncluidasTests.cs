namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class RetificacaoComPartesIncluidasTests
{
    private const string Base = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"etapa","faseChave":"fase"}]}""";
    private const string Enviado = """{"cronograma":{"fases":[{"chave":"nova","tipoFaseCodigo":"NOVA","unidadeResponsavelCodigo":"CEPS","inicio":"2027-01-01T00:00:00Z","fim":"2027-01-10T00:00:00Z"},{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"nova_etapa","nome":"Prova","tipoEtapaCodigo":"PROVA","faseChave":"nova","condicaoDoPublico":[[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"}]],"carater":"CLASSIFICATORIA","peso":1,"notaMaxima":10,"formaDeAvaliacao":"OBJETIVA"},{"chave":"etapa","faseChave":"fase"}]}""";
    private const string EnviadoComAsNovasNoFim = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"},{"chave":"nova","tipoFaseCodigo":"NOVA","unidadeResponsavelCodigo":"CEPS","inicio":"2027-01-01T00:00:00Z","fim":"2027-01-10T00:00:00Z"}]},"etapas":[{"chave":"etapa","faseChave":"fase"},{"chave":"nova_etapa","nome":"Prova","tipoEtapaCodigo":"PROVA","faseChave":"nova","condicaoDoPublico":[[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"}]],"carater":"CLASSIFICATORIA","peso":1,"notaMaxima":10,"formaDeAvaliacao":"OBJETIVA"}]}""";
    private const string BaseComDuas = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"},{"chave":"segunda","inicio":"2026-02-01T00:00:00Z","fim":"2026-02-28T00:00:00Z"}]},"etapas":[{"chave":"etapa","faseChave":"fase"}]}""";
    private const string NovaNoMeio = """{"chave":"nova","tipoFaseCodigo":"NOVA","unidadeResponsavelCodigo":"CEPS","inicio":"2027-01-01T00:00:00Z","fim":"2027-01-10T00:00:00Z"}""";

    [Fact]
    public async Task Retificar_TipoInexistenteNaFaseNovaNoMeio_RecusaNaPosicaoEnviada()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComDuas();
        (Result resposta, IEnumerable<object> eventos) = await RetificarComDuasAsync(cenario, DocumentoComNova());
        resposta.Errors.Should().Contain(e => e.Field == "/cronograma/fases/1/tipoFaseCodigo");
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_PeriodoInvalidoNaFaseMantidaDepoisDaNova_RecusaNaPosicaoEnviada()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComDuas();
        ConfigurarTipos(cenario);
        JsonObject enviado = DocumentoComNova();
        enviado["cronograma"]!["fases"]![2]!["fim"] = "2026-01-01T00:00:00Z";
        (Result resposta, IEnumerable<object> eventos) = await RetificarComDuasAsync(cenario, enviado);
        resposta.Errors.Should().Contain(e => e.Field != null && e.Field.StartsWith("/cronograma/fases/2/", StringComparison.Ordinal));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_FaseNovaAntesDaFaseIniciada_MantemIdentidadeEGravaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComDuas();
        cenario.Servicos.CadastrosDaRetificacao.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "NOVA", "Nova", null, false, false, null, false, false, false, "NO_EDITAL")]);
        FaseCronograma segunda = cenario.Processo.CronogramaFases.Single(f => f.Chave.Valor == "segunda");
        Guid id = segunda.Id;
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(segunda.TipoFaseOrigemId, segunda.UnidadeResponsavel?.OrigemId)]));
        (Result resposta, _) = await RetificarComDuasAsync(cenario, DocumentoComNova());
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => $"{e.Field}: {e.Error.Code}")));
        (segunda.Id, segunda.Ordem).Should().Be((id, 3));
        cenario.Processo.CronogramaFases.Single(f => f.Chave.Valor == "nova").Ordem.Should().Be(2);
        cenario.EntradaCanonicalizada!.Processo.CronogramaFases.OrderBy(f => f.Ordem).Select(f => f.Ordem).Should().Equal(1, 2, 3);
        await ConferirVersaoSeguinteAsync(cenario);
    }

    private static JsonObject DocumentoComNova()
    {
        JsonObject documento = JsonNode.Parse(BaseComDuas)!.AsObject();
        documento["cronograma"]!["fases"]!.AsArray().Insert(1, JsonNode.Parse(NovaNoMeio));
        return documento;
    }

    private static CenarioDeRetificacaoPublicada CenarioComDuas()
    {
        ProcessoSeletivo processo = DadoCitadoDeTeste.ProcessoQueColetaODado(false, false);
        FaseCronograma segunda = FaseCronograma.Criar(ChaveLocal.Criar("segunda").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "SEGUNDA", OrigemDataFase.NoEdital, false, false, false, false),
            new DecisoesDeCronogramaDaFase(2, new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 2, 28, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([], null), []).Value!;
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, segunda], [], new([])).IsSuccess.Should().BeTrue();
        processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(processo.Id, processo.UnidadeAdministradoraOrigemId, processo.Declaracao());
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
        cenario.ComCronogramaPublicadoIgualAoDoProcesso();
        cenario.ComUnidadesVivas(processo.CronogramaFases[0].UnidadeResponsavel!,
            new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        return cenario;
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarComDuasAsync(CenarioDeRetificacaoPublicada cenario, JsonObject documento) =>
        cenario.Servicos.RetificarAsync(new RetificarProcessoSeletivoCommand(cenario.Processo.Id, PrecondicaoIfMatch.Curinga,
            documento.ToJsonString(), "Inclusão de fase", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto()),
            EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), JsonNode.Parse(BaseComDuas)!.AsObject());

    [Fact]
    public async Task Retificar_FaseEEtapaNovas_AcrescentaAoFim()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        ConfigurarTipos(cenario);
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        EtapaProcesso etapa = cenario.Processo.Etapas.Single();
        (Guid Id, int Ordem) faseAntes = (fase.Id, fase.Ordem);
        (Guid Id, int Ordem) etapaAntes = (etapa.Id, etapa.Ordem);
        (Result resposta, _) = await RetificarAsync(cenario, EnviadoComAsNovasNoFim);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        cenario.Processo.CronogramaFases.OrderBy(f => f.Ordem).Select(f => f.Chave.Valor).Should().Equal("fase", "nova");
        (fase.Id, fase.Ordem).Should().Be(faseAntes);
        (etapa.Id, etapa.Ordem).Should().Be(etapaAntes);
        cenario.Processo.Etapas.OrderBy(e => e.Ordem).Select(e => e.Chave.Valor).Should().Equal("etapa", "nova_etapa");
        await ConferirVersaoSeguinteAsync(cenario);
        cenario.EntradaCanonicalizada.Should().NotBeNull();
    }

    [Fact]
    public async Task Retificar_TipoDaFaseInexistente_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, Enviado);
        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Should().Contain(e => e.Field == "/cronograma/fases/0/tipoFaseCodigo");
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_BancaComTipoInexistente_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        Guid[] bancasAntes = [.. cenario.Processo.CronogramaFases.Single().BancasRequeridas.Select(b => b.Id)];
        string anterior = Base.Replace("\"fim\":\"2026-01-31T00:00:00Z\"", "\"fim\":\"2026-01-31T00:00:00Z\",\"bancasRequeridas\":[]", StringComparison.Ordinal);
        string enviado = anterior.Replace("\"bancasRequeridas\":[]", "\"bancasRequeridas\":[{\"chave\":\"nova\",\"tipoBancaCodigo\":\"AUSENTE\",\"modalidadesDaConvocacao\":[\"AC\"],\"categoriasDocumentoCodigos\":[\"AUSENTE\"],\"regraDeDeliberacao\":{\"modo\":\"COLEGIADA_COM_VOTACAO\",\"integrantes\":3,\"suplentes\":-1,\"quorum\":2,\"criterio\":\"MAIORIA_ABSOLUTA\",\"desempate\":\"VOTO_DA_PRESIDENCIA\",\"encerramento\":\"PRESIDENCIA_NO_QUORUM\"}}]", StringComparison.Ordinal);
        (Result resposta, IEnumerable<object> eventos) = await cenario.Servicos.RetificarAsync(ComandoComBanca(cenario, enviado),
            EsquemaComBancas(), JsonNode.Parse(anterior)!.AsObject());
        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Select(e => e.Field).Should().Equal(
            "/cronograma/fases/0/bancasRequeridas/0/tipoBancaCodigo",
            "/cronograma/fases/0/bancasRequeridas/0/categoriasDocumentoCodigos/0",
            "/cronograma/fases/0/bancasRequeridas/0/regraDeDeliberacao/suplentes");
        eventos.Should().BeEmpty();
        cenario.Processo.CronogramaFases.Single().BancasRequeridas.Select(b => b.Id).Should().Equal(bancasAntes);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_BancaNovaNaFase_GravaNaVersaoSeguinte()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        cenario.Servicos.CadastrosDaRetificacao.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoBancaView(Guid.CreateVersion7(), TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.NotaDaEtapa])]);
        string anterior = Base.Replace("\"fim\":\"2026-01-31T00:00:00Z\"", "\"fim\":\"2026-01-31T00:00:00Z\",\"bancasRequeridas\":[]", StringComparison.Ordinal);
        string enviado = anterior.Replace("\"bancasRequeridas\":[]", "\"bancasRequeridas\":[{\"chave\":\"nova\",\"tipoBancaCodigo\":\"BANCA_ENTREVISTA\",\"modalidadesDaConvocacao\":[\"AC\"],\"regraDeDeliberacao\":{\"modo\":\"COLEGIADA_COM_VOTACAO\",\"integrantes\":3,\"suplentes\":1,\"quorum\":2,\"criterio\":\"MAIORIA_ABSOLUTA\",\"desempate\":\"VOTO_DA_PRESIDENCIA\",\"encerramento\":\"PRESIDENCIA_NO_QUORUM\"}}]", StringComparison.Ordinal);
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(ComandoComBanca(cenario, enviado), EsquemaComBancas(), JsonNode.Parse(anterior)!.AsObject());
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        cenario.EntradaCanonicalizada!.Processo.CronogramaFases.Single().BancasRequeridas.Should().Contain(b => b.Chave.Valor == "nova");
        await ConferirVersaoSeguinteAsync(cenario);
    }

    private static RetificarProcessoSeletivoCommand ComandoComBanca(CenarioDeRetificacaoPublicada cenario, string documento) =>
        new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, documento, "Inclusão de banca",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());

    private static IEsquemaDoDocumentoDaConfiguracao EsquemaComBancas()
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(new EsquemaDoDocumentoDaConfiguracao().Forma);
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        return esquema;
    }

    private static Task ConferirVersaoSeguinteAsync(CenarioDeRetificacaoPublicada cenario) =>
        cenario.Servicos.Repositorio.Received(1).AdicionarVersaoConfiguracaoAsync(
            Arg.Is<VersaoConfiguracao>(v => v.NumeroVersao == 2), Arg.Any<CancellationToken>());

    private static CenarioDeRetificacaoPublicada Cenario()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComCronogramaPublicado([.. cenario.Processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase)]);
        cenario.ComUnidadesVivas(cenario.Processo.CronogramaFases.Single().UnidadeResponsavel!,
            new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        return cenario;
    }

    private static void ConfigurarTipos(CenarioDeRetificacaoPublicada cenario)
    {
        cenario.Servicos.CadastrosDaRetificacao.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "NOVA", "Nova", null, true, false, null, false, false, false, "NO_EDITAL")]);
        cenario.Servicos.CadastrosDaRetificacao.TiposDeEtapa.ListarAtivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoEtapaView(Guid.CreateVersion7(), "PROVA", "Prova", null, new AvaliacaoDasEtapasView(true, true, false, false, []))]);
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(CenarioDeRetificacaoPublicada cenario, string documento) =>
        cenario.Servicos.RetificarAsync(new RetificarProcessoSeletivoCommand(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, documento,
            "Inclusão de fase", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto()),
            EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), JsonNode.Parse(Base)!.AsObject());
}
