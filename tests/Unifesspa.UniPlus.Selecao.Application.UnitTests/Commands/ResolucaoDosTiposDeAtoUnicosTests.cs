namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ResolucaoDosTiposDeAtoUnicosTests
{
    private static readonly DateOnly Hoje = new(2026, 10, 17);
    private static readonly TimeProvider RelogioDeHoje = new RelogioFixo(new DateTimeOffset(2026, 10, 17, 12, 0, 0, TimeSpan.Zero));

    [Fact(DisplayName = "Resolve a unicidade numa só leitura do catálogo vigente, com as vagas lidas do registro local dos atos e o tipo do ato da operação")]
    public async Task Resolver_LeAUnicidadeDoCatalogo()
    {
        ProcessoSeletivo processo = ProcessoQueProduz(
            ("ATO_QUE_O_CATALOGO_DECLARA_UNICO", PapelDaPublicacaoPrevista.Definitivo), ("ATO_QUE_O_CATALOGO_NAO_DECLARA_UNICO", PapelDaPublicacaoPrevista.Definitivo));
        Guid atoDaLinhagem = Guid.CreateVersion7();
        ITipoAtoPublicadoReader reader = CatalogoDoLote();
        var tipoDaOperacao = new TipoAtoPublicadoView("EDITAL_DA_OPERACAO", "Edital", true, true, false, false);

        TiposDeAtoUnicosPorObjeto resultado = await new ResolucaoDosTiposDeAtoUnicos(reader, AtosQueRegistram(atoDaLinhagem, "EDITAL_JA_REGISTRADO"))
            .ParaOperacaoAsync(processo, tipoDaOperacao, [atoDaLinhagem], Hoje, SemCongelados(), CancellationToken.None);

        AfirmarAUnicidadeDoLote(resultado);
        CongelamentoDosTiposDeAto.Resolver(processo.Declaracao(), resultado)["ATO_QUE_O_CATALOGO_NAO_DECLARA_UNICO"].Nome.Should().Be("Ato comum");
        await reader.Received(1).ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Hoje, Arg.Any<CancellationToken>());
        await reader.DidNotReceiveWithAnyArgs().ObterVigenteAsync(default!, default, default);
    }

    [Fact(DisplayName = "Entrega ao checklist a classificação de cada tipo citado: se é resultado e se congela a configuração")]
    public async Task ParaChecklist_LeAClassificacaoDoCatalogo()
    {
        ProcessoSeletivo processo = ProcessoQueProduz(("RESULTADO_X", PapelDaPublicacaoPrevista.Definitivo), ("AVISO_X", null));

        TiposDeAtoUnicosPorObjeto tipos = await new ResolucaoDosTiposDeAtoUnicos(
                CatalogoDeResultadoEAviso(), Substitute.For<IAtoDoProcessoRepository>())
            .ParaChecklistAsync(processo, [], ResolucaoDosTiposDeAtoUnicos.Hoje(RelogioDeHoje, TimeZoneInfo.Utc), SemCongelados(), CancellationToken.None);

        tipos.ClassificacaoDe("RESULTADO_X").Should().Be(new ClassificacaoDoTipoDeAto(EhResultado: true, CongelaConfiguracao: true));
        tipos.ClassificacaoDe("AVISO_X").Should().Be(new ClassificacaoDoTipoDeAto(EhResultado: false, CongelaConfiguracao: false));
        tipos.ClassificacaoDe("SEM_VERSAO_VIGENTE").Should().BeNull();
    }

    [Fact(DisplayName = "Congela a classificação de cada tipo declarado, uma entrada por tipo")]
    public void Congelamento_UmaEntradaPorTipoDeclarado()
    {
        ProcessoSeletivo processo = ProcessoQueProduz(
            ("RESULTADO_X", PapelDaPublicacaoPrevista.Preliminar), ("RESULTADO_X", PapelDaPublicacaoPrevista.Definitivo), ("AVISO_UNICO", null));
        TiposDeAtoUnicosPorObjeto tipos = TiposComResultadoXEAvisoUnico();

        IReadOnlyDictionary<string, Application.Abstractions.TipoDeAtoCongelado> congelados = CongelamentoDosTiposDeAto.Resolver(processo.Declaracao(), tipos);

        congelados.Should().HaveCount(2, "o tipo declarado duas vezes congela uma só entrada");
        congelados["RESULTADO_X"].Should().Be(new Application.Abstractions.TipoDeAtoCongelado("RESULTADO_X", Nome: "Nome do ato", UnicoPorObjeto: false, EhResultado: true, CongelaConfiguracao: false));
        congelados["AVISO_UNICO"].UnicoPorObjeto.Should().BeTrue();
    }

    [Fact(DisplayName = "Cada produto que declara tipo sem versão vigente é uma recusa, sem nome nem código do tipo")]
    public void Congelamento_TipoSemVersaoVigente_UmaRecusaPorProduto()
    {
        ProcessoSeletivo processo = ProcessoQueProduz(
            ("RESULTADO_X", PapelDaPublicacaoPrevista.Preliminar), ("RESULTADO_X", PapelDaPublicacaoPrevista.Definitivo), ("AVISO_UNICO", null));
        TiposDeAtoUnicosPorObjeto semCatalogo = TiposDeAtoUnicosPorObjeto.ParaChecklist(new Dictionary<string, string>(StringComparer.Ordinal), [], new Dictionary<string, ClassificacaoDoTipoDeAto>(StringComparer.Ordinal));

        IReadOnlyList<FieldError> semVersao = ConferenciaDosTiposDeAto.ConferirTiposSemVersaoVigente(
            CronogramaDoProcesso.Do(processo.CronogramaFases), EtapasDoProcesso.Das(processo.Etapas), semCatalogo);
        CongelamentoDosTiposDeAto.Resolver(processo.Declaracao(), semCatalogo).Should().BeEmpty();

        semVersao.Should().HaveCount(3, "cada produto sem versão vigente é uma recusa, sem parar na primeira");
        semVersao.Should().OnlyContain(static recusa => recusa.Error.Code == "ProcessoSeletivo.TipoDeAtoSemVersaoVigente");
        semVersao.Select(static recusa => recusa.Field).Should().OnlyContain(static campo => campo!.EndsWith(".atoCodigo", StringComparison.Ordinal));
        semVersao.Should().OnlyContain(static recusa => !recusa.Error.Message.Contains("RESULTADO_X", StringComparison.Ordinal) && !recusa.Error.Message.Contains("AVISO_UNICO", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Na retificação, o tipo já congelado na versão vigente mantém a classificação congelada, ainda que o catálogo tenha mudado, e a versão nova a congela de novo")]
    public async Task Retificacao_TipoJaCongelado_IgnoraOCatalogoVivo()
    {
        ProcessoSeletivo processo = ProcessoQueProduz(
            ("RESULTADO_X", PapelDaPublicacaoPrevista.Preliminar), ("RESULTADO_X", PapelDaPublicacaoPrevista.Definitivo), ("TIPO_NOVO", null));
        ITipoAtoPublicadoReader reader = CatalogoDeHojeComOResultadoUnicoEOTipoNovo();
        Dictionary<string, Application.Abstractions.TipoDeAtoCongelado> congelados = ResultadoXCongeladoComoComum();

        TiposDeAtoUnicosPorObjeto resultado = await ConferirRetificacaoAsync(processo, reader, congelados);

        AfirmarQueOCatalogoDeHojeNaoAlcancaOTipoCongelado(processo, resultado);
        await reader.Received(1).ListarVigentesAsync(
            Arg.Is<IReadOnlyCollection<string>>(c => c.Single() == "TIPO_NOVO"), Hoje, Arg.Any<CancellationToken>());
        AfirmarQueAVersaoNovaMantemAClassificacao(processo, resultado, congelados);
    }

    [Fact(DisplayName = "O ato da operação de mesmo código que um item do cronograma não sobrescreve a classificação congelada do item: a conferência da configuração não recusa e a versão nova a mantém")]
    public async Task Retificacao_AtoDaOperacaoComOCodigoDeItemCongelado_NaoSobrescreveOItem()
    {
        ProcessoSeletivo processo = ProcessoQueProduz(("RESULTADO_X", PapelDaPublicacaoPrevista.Preliminar), ("RESULTADO_X", PapelDaPublicacaoPrevista.Definitivo));
        Dictionary<string, Application.Abstractions.TipoDeAtoCongelado> congelados = ResultadoXCongeladoComoComum();
        // O catálogo de hoje diz único e congelante, e a retificação usa esse mesmo código como tipo do ato.
        var tipoDaOperacao = new TipoAtoPublicadoView("RESULTADO_X", "Resultado X", CongelaConfiguracao: true, UnicoPorObjeto: true, EfeitoIrreversivel: false, EhResultado: true);

        TiposDeAtoUnicosPorObjeto resultado = await new ResolucaoDosTiposDeAtoUnicos(
                Substitute.For<ITipoAtoPublicadoReader>(), Substitute.For<IAtoDoProcessoRepository>())
            .ParaOperacaoAsync(processo, tipoDaOperacao, [], Hoje, congelados, CancellationToken.None);

        resultado.EhUnico("RESULTADO_X").Should().BeFalse("a unicidade do item é a congelada");
        resultado.AtoDaOperacaoEhUnico.Should().BeTrue("o ato da operação tem a vaga dele");
        CausasDoTipoQueCongelaComoResultado(processo, resultado).Should().BeEmpty();
        CongelamentoDosTiposDeAto.Resolver(processo.Declaracao(), resultado)["RESULTADO_X"].Should().Be(congelados["RESULTADO_X"]);
    }

    private static Task<TiposDeAtoUnicosPorObjeto> ConferirRetificacaoAsync(
        ProcessoSeletivo processo,
        ITipoAtoPublicadoReader reader,
        IReadOnlyDictionary<string, Application.Abstractions.TipoDeAtoCongelado> congelados) =>
        new ResolucaoDosTiposDeAtoUnicos(reader, Substitute.For<IAtoDoProcessoRepository>())
            .ParaOperacaoAsync(
                processo, new TipoAtoPublicadoView("EDITAL_RETIFICACAO", "Retificação", true, false, false, false), [],
                Hoje, congelados, CancellationToken.None);

    private static TiposDeAtoUnicosPorObjeto TiposComResultadoXEAvisoUnico()
    {
        var classificacoes = new Dictionary<string, ClassificacaoDoTipoDeAto>(StringComparer.Ordinal)
        {
            ["RESULTADO_X"] = new(EhResultado: true, CongelaConfiguracao: false),
            ["AVISO_UNICO"] = new(EhResultado: false, CongelaConfiguracao: false),
        };
        return TiposDeAtoUnicosPorObjeto.ParaChecklist(
            new Dictionary<string, string>(StringComparer.Ordinal) { ["AVISO_UNICO"] = "Aviso único" }, [], classificacoes,
            new Dictionary<string, string>(StringComparer.Ordinal) { ["RESULTADO_X"] = "Nome do ato", ["AVISO_UNICO"] = "Aviso único" });
    }

    private static FaseCronograma FaseDeClassificacaoQuePublica(params (string Tipo, PapelDaPublicacaoPrevista? Papel)[] produtos) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "CLASSIFICACAO", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false,
            coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(
            Produtos: [.. produtos.Select(static p => ProdutoDaFase.Criar(p.Tipo, p.Papel))], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static ProcessoSeletivo ProcessoQueProduz(params (string Tipo, PapelDaPublicacaoPrevista? Papel)[] produtos)
    {
        ProcessoSeletivo processo = ProcessosDeTeste.SemConfiguracao("PS", OrigemCandidatos.ImportacaoExterna);
        processo.DefinirCronogramaFases([FaseDeClassificacaoQuePublica(produtos)], [], new([])).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static Dictionary<string, Application.Abstractions.TipoDeAtoCongelado> SemCongelados() => new(StringComparer.Ordinal);

    private static Dictionary<string, Application.Abstractions.TipoDeAtoCongelado> ResultadoXCongeladoComoComum() =>
        new(StringComparer.Ordinal)
        {
            ["RESULTADO_X"] = new("RESULTADO_X", Nome: "Nome do ato", UnicoPorObjeto: false, EhResultado: true, CongelaConfiguracao: false),
        };

    private static ITipoAtoPublicadoReader CatalogoDoLote()
    {
        ITipoAtoPublicadoReader reader = Substitute.For<ITipoAtoPublicadoReader>();
        reader.ListarVigentesAsync(
                Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Count == 3),
                Hoje,
                Arg.Any<CancellationToken>())
            .Returns(
            [
                new TipoAtoPublicadoView("ATO_QUE_O_CATALOGO_DECLARA_UNICO", "Ato único", true, true, false, true),
                new TipoAtoPublicadoView("ATO_QUE_O_CATALOGO_NAO_DECLARA_UNICO", "Ato comum", true, false, false, true),
                new TipoAtoPublicadoView("EDITAL_JA_REGISTRADO", "Edital já registrado", true, true, false, false),
            ]);

        return reader;
    }

    private static ITipoAtoPublicadoReader CatalogoDeResultadoEAviso()
    {
        ITipoAtoPublicadoReader reader = Substitute.For<ITipoAtoPublicadoReader>();
        reader.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Hoje, Arg.Any<CancellationToken>())
            .Returns(
            [
                new TipoAtoPublicadoView("RESULTADO_X", "Resultado", CongelaConfiguracao: true, UnicoPorObjeto: false, EfeitoIrreversivel: false, EhResultado: true),
                new TipoAtoPublicadoView("AVISO_X", "Aviso", CongelaConfiguracao: false, UnicoPorObjeto: false, EfeitoIrreversivel: false, EhResultado: false),
            ]);

        return reader;
    }

    // No catálogo de hoje o resultado passou a ser único e a congelar; o tipo novo é um aviso comum.
    private static ITipoAtoPublicadoReader CatalogoDeHojeComOResultadoUnicoEOTipoNovo()
    {
        ITipoAtoPublicadoReader reader = Substitute.For<ITipoAtoPublicadoReader>();
        TipoAtoPublicadoView[] catalogo =
        [
            new TipoAtoPublicadoView("RESULTADO_X", "Resultado X", CongelaConfiguracao: true, UnicoPorObjeto: true, EfeitoIrreversivel: false, EhResultado: true),
            new TipoAtoPublicadoView("TIPO_NOVO", "Tipo novo", CongelaConfiguracao: false, UnicoPorObjeto: false, EfeitoIrreversivel: false, EhResultado: false),
        ];
        reader.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Hoje, Arg.Any<CancellationToken>())
            .Returns(chamada => catalogo.Where(t => chamada.Arg<IReadOnlyCollection<string>>().Contains(t.Codigo)).ToList());

        return reader;
    }

    private static IAtoDoProcessoRepository AtosQueRegistram(Guid atoDaLinhagem, string tipoCodigo)
    {
        IAtoDoProcessoRepository atos = Substitute.For<IAtoDoProcessoRepository>();
        atos.ListarTiposDosAtosAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == atoDaLinhagem), Arg.Any<CancellationToken>())
            .Returns([tipoCodigo]);

        return atos;
    }

    private static void AfirmarAUnicidadeDoLote(TiposDeAtoUnicosPorObjeto unicos)
    {
        unicos.EhUnico("ATO_QUE_O_CATALOGO_DECLARA_UNICO").Should().BeTrue();
        unicos.Nomes.NomeDe("ATO_QUE_O_CATALOGO_DECLARA_UNICO").Should().Be("Ato único");
        unicos.EhUnico("ATO_QUE_O_CATALOGO_NAO_DECLARA_UNICO").Should().BeFalse();
        unicos.Nomes.NomeDe("ATO_QUE_O_CATALOGO_NAO_DECLARA_UNICO").Should().Be("Ato comum");
        unicos.EhUnico("EDITAL_DA_OPERACAO").Should().BeTrue("a unicidade do ato da operação vem do tipo já conferido, sem reler o catálogo");
        unicos.VagaOcupada("EDITAL_JA_REGISTRADO").Should().BeTrue();
        unicos.EhUnico("EDITAL_JA_REGISTRADO").Should().BeTrue("o código ocupado entra na leitura em lote do catálogo, que decide a unicidade");
    }

    private static void AfirmarQueOCatalogoDeHojeNaoAlcancaOTipoCongelado(ProcessoSeletivo processo, TiposDeAtoUnicosPorObjeto tipos)
    {
        tipos.EhUnico("RESULTADO_X").Should().BeFalse("a marcação de único congelada vale, e não a do catálogo de hoje");
        tipos.ClassificacaoDe("RESULTADO_X")!.CongelaConfiguracao.Should().BeFalse();
        CausasDoTipoQueCongelaComoResultado(processo, tipos).Should().BeEmpty();
    }

    private static IReadOnlyList<FieldError> CausasDoTipoQueCongelaComoResultado(ProcessoSeletivo processo, TiposDeAtoUnicosPorObjeto tipos) =>
        ConferenciaDosTiposDeAto.ConferirTiposQueCongelamComoResultado(
            CronogramaDoProcesso.Do(processo.CronogramaFases), EtapasDoProcesso.Das(processo.Etapas), tipos);

    private static void AfirmarQueAVersaoNovaMantemAClassificacao(
        ProcessoSeletivo processo, TiposDeAtoUnicosPorObjeto tipos, Dictionary<string, Application.Abstractions.TipoDeAtoCongelado> congelados)
    {
        IReadOnlyDictionary<string, Application.Abstractions.TipoDeAtoCongelado> novos = CongelamentoDosTiposDeAto.Resolver(processo.Declaracao(), tipos);
        novos["RESULTADO_X"].Should().Be(congelados["RESULTADO_X"], "a versão nova mantém a classificação da versão anterior");
        novos["TIPO_NOVO"].Nome.Should().Be("Tipo novo");
        novos["TIPO_NOVO"].CongelaConfiguracao.Should().BeFalse("o tipo declarado pela primeira vez lê o catálogo");
    }
}
