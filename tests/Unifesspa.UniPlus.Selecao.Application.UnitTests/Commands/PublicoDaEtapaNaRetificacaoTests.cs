namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class PublicoDaEtapaNaRetificacaoTests
{
    private const string Condicao = """[[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"}]]""";
    private const string NovaCondicao = """[[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"}],[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"}]]""";
    private const string Base = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"etapa"}]}""";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_EtapaNaoIniciadaComCondicaoIncluidaOuAlterada_GravaCondicao(bool ausente)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        EtapaProcesso etapa = cenario.Processo.Etapas.Single();
        if (ausente) etapa.DefinirCondicaoDoPublico(null);
        cenario.ComConfiguracaoPublicadaDoProcesso();
        (Guid id, int ordem, string chave) = (etapa.Id, etapa.Ordem, etapa.Chave.Valor);
        JsonObject anterior = Documento(ausente ? null : Condicao);
        JsonObject enviado = Documento(NovaCondicao);

        (Result resposta, _) = await RetificarAsync(cenario, anterior, enviado);

        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => $"{e.Field}: {e.Error.Code}")));
        await ConferirVersaoAsync(cenario, id, ordem, chave);
    }

    private static async Task ConferirVersaoAsync(CenarioDeRetificacaoPublicada cenario, Guid id, int ordem, string chave)
    {
        EtapaProcesso gravada = cenario.EntradaCanonicalizada!.Processo.Etapas.Single();
        (gravada.Id, gravada.Ordem, gravada.Chave.Valor).Should().Be((id, ordem, chave));
        gravada.CondicaoDoPublico!.Clausulas.Should().HaveCount(2);
        await cenario.Servicos.Repositorio.Received(1).AdicionarVersaoConfiguracaoAsync(Arg.Is<VersaoConfiguracao>(v => v.NumeroVersao == 2), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_FaseProtegidaComCondicaoAlteradaOuIncluida_Recusa(bool ausente)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        if (ausente) cenario.Processo.Etapas.Single().DefinirCondicaoDoPublico(null);
        cenario.ComConfiguracaoPublicadaDoProcesso();
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));

        (Result resposta, _) = await RetificarAsync(cenario, Documento(ausente ? null : Condicao), Documento(NovaCondicao));

        resposta.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.FaseEmAndamentoAlterada);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_AlternativaComValorIlegivel_RecusaComparacao()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComConfiguracaoPublicadaDoProcesso();
        const string invalida = """[[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":1.5}],[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"}]]""";

        (Result resposta, _) = await RetificarAsync(cenario, Documento(Condicao), Documento(invalida));

        resposta.Errors.Should().Contain(e => e.Field == "/etapas/0/condicaoDoPublico/0/0/valor" && e.Error.Code == "PredicadoDnf.ValorIncompativelComTipo");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_CondicaoMalformadaFaseProtegidaEPresencaAusente_AcumulaRecusas()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        PrepararFaseProtegidaComBancaSemModalidades(cenario);
        const string invalida = """[[{"codigoDoDado":"MODALIDADE","operador":"INVALIDO","valor":"AC"}]]""";

        (Result resposta, _) = await RetificarAsync(cenario, Documento(Condicao), Documento(invalida));

        resposta.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
            ("/etapas/0/condicaoDoPublico/0/0/operador", "CondicaoDnf.OperadorInvalido"),
            ("/etapas/0/condicaoDoPublico/0/0/operador", "Retificacao.FaseEmAndamentoAlterada"));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static void PrepararFaseProtegidaComBancaSemModalidades(CenarioDeRetificacaoPublicada cenario)
    {
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        IdentidadeDaBanca banca = cenario.Processo.IdentidadesDasBancas.First();
        banca.ConciliarDeclaracao(new(banca.Chave, [], []));
        cenario.ComConfiguracaoPublicadaDoProcesso();
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));
    }

    [Fact]
    public async Task Retificar_CondicaoImpossivel_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComBancaEOfertas();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
        cenario.ComConfiguracaoPublicadaDoProcesso();
        const string impossivel = """[[{"codigoDoDado":"MODALIDADE_CONVOCACAO","operador":"IGUAL","valor":"AC"},{"codigoDoDado":"MODALIDADE_CONVOCACAO","operador":"IGUAL","valor":"LB_PPI"}]]""";

        (Result resposta, _) = await RetificarAsync(cenario, Documento(Condicao), Documento(impossivel));

        resposta.Errors.Should().Contain(e => e.Error.Code == "Etapa.CondicaoDoPublicoImpossivel");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_CondicaoDeFaseConcluidaAlterada_Recusa()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        FaseCronograma fase = FaseSemDefinitivo(cenario.Processo.CronogramaFases.Single());
        cenario.ComConfiguracaoPublicadaDoProcesso();
        cenario.ComCronogramaPublicado([fase]);
        cenario.Servicos.ComRelogio(new FakeTimeProvider(new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero)));
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));

        (Result resposta, _) = await RetificarAsync(cenario, Documento(Condicao), Documento(NovaCondicao));

        resposta.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.FaseConcluidaAlterada);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static FaseCronograma FaseSemDefinitivo(FaseCronograma original) => FaseCronograma.Criar(original.Chave,
        OrigensDoTipoDeFaseDeTeste.Da(original.TipoFaseOrigemId, original.Codigo, original.OrigemData, original.AgrupaEtapas, original.PermitePedidoDeReenvio, original.ColetaInscricao, original.ColetaSolicitacaoIsencao),
        new(original.Ordem, original.Inicio, original.Fim, original.UnidadeResponsavel), new([], null), []).Value!;

    [Fact]
    public async Task Retificar_CondicaoExcluiModalidadeDaBanca_RecusaCobertura()
    {
        ProcessoSeletivo processo = ProcessoComBancaEOfertas();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
        cenario.ComConfiguracaoPublicadaDoProcesso();
        const string outroPublico = """[[{"codigoDoDado":"MODALIDADE_CONVOCACAO","operador":"IGUAL","valor":"LB_PPI"}]]""";

        (Result resposta, _) = await RetificarAsync(cenario, Documento(Condicao), Documento(outroPublico));

        resposta.Errors.Should().Contain(e => e.Error.Code == "Banca.ModalidadeForaDoPublico");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_CondicaoIncluiModalidadeSemBanca_RecusaCobertura()
    {
        ProcessoSeletivo processo = ProcessoComBancaEOfertas();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
        cenario.ComConfiguracaoPublicadaDoProcesso();
        cenario.Servicos.Modalidades.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([CadastrosVivos.Modalidade("AC"), CadastrosVivos.Modalidade("LB_PPI")]);
        const string publico = """[[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"}],[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"LB_PPI"}]]""";

        (Result resposta, _) = await RetificarAsync(cenario, Documento(Condicao), Documento(publico));

        resposta.Errors.Should().Contain(e => e.Error.Code == "Banca.ModalidadeSemAtendimento");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static ProcessoSeletivo ProcessoComBancaEOfertas()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo");
        RegrasDeAplicabilidadeDeTeste.DerivarOQueAOpcaoPelasCotasCita(processo);
        processo.DefinirDistribuicaoVagas([OfertaComDuasModalidades()], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        processo.Etapas.Single().DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista)]);
        processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(processo.Id, processo.UnidadeAdministradoraOrigemId, processo.Declaracao());
        IdentidadeDaBanca banca = processo.IdentidadesDasBancas.Single(i => i.Chave == processo.Etapas.Single().Bancas.Single().Chave);
        banca.ConciliarDeclaracao(new(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC"))], []));
        foreach (IdentidadeDaBanca daFase in processo.IdentidadesDasBancas.Where(i => i != banca))
            daFase.ConciliarDeclaracao(new(daFase.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC")), ModalidadeDaConvocacaoCopiada.Criar("LB_PPI", CadastrosVivos.IdentidadeDe("LB_PPI"))], []));
        return processo;
    }

    private static ConfiguracaoDistribuicaoVagas OfertaComDuasModalidades()
    {
        ModalidadeSelecionada ampla = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas), 20).Value!;
        ModalidadeSelecionada reservada = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("LB_PPI", NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal) with { RegraRemanejamento = RegraRemanejamentoModalidade.DestinoUnico, RemanejamentoDestino = "AC" }, 20).Value!;
        return ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = RegrasDoCatalogoDeTeste.DistribuicaoInstitucional.Referencia(), Modalidades = [ampla, reservada] },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
    }

    [Fact(DisplayName = "banca mantida com lista alterada é recusada")]
    public async Task Retificar_BancaMantidaComListaAlterada_ERecusada()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        JsonObject anterior = Documento(Condicao);
        anterior["etapas"]![0]!["bancas"] = JsonNode.Parse("""[{"chave":"banca","modalidadesDaConvocacao":["AC"]}]""");
        JsonObject enviado = (JsonObject)anterior.DeepClone();
        enviado["etapas"]![0]!["bancas"]![0]!["modalidadesDaConvocacao"] = new JsonArray("LB_PPI");

        (Result resposta, _) = await RetificarAsync(cenario, anterior, enviado);

        resposta.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita && e.Field!.StartsWith("/etapas/0/bancas/0", StringComparison.Ordinal));
    }

    private static JsonObject Documento(string? condicao)
    {
        JsonObject documento = JsonNode.Parse(Base)!.AsObject();
        if (condicao is not null) documento["etapas"]![0]!["condicaoDoPublico"] = JsonNode.Parse(condicao);
        return documento;
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(CenarioDeRetificacaoPublicada cenario, JsonObject anterior, JsonObject enviado)
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(new EsquemaDoDocumentoDaConfiguracao().Forma);
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Retificação",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        return cenario.Servicos.RetificarAsync(comando, esquema, anterior);
    }
}
