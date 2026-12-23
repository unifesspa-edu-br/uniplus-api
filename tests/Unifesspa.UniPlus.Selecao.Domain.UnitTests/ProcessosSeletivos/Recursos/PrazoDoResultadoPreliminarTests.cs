namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>O prazo que a publicação do item abre, contado pelo que a versão publicada declara.</summary>
public sealed class PrazoDoResultadoPreliminarTests
{
    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.CreateCustomTimeZone("Marabá", TimeSpan.FromHours(-3), "Marabá", "Marabá");

    // Segunda-feira, 25/01/2027, às 14h.
    private static readonly DateTimeOffset PublicadoEm = new(2027, 1, 25, 14, 0, 0, TimeSpan.FromHours(-3));

    [Theory(DisplayName = "O prazo do resultado preliminar da fase segue a convenção declarada na versão")]
    [InlineData(ConvencaoDeContagemDoPrazo.ExcluiDiaInicial, "2027-01-26T00:00:00-03:00", "2027-01-28T00:00:00-03:00")]
    [InlineData(ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, "2027-01-25T14:00:00-03:00", "2027-01-27T14:00:00-03:00")]
    [InlineData(ConvencaoDeContagemDoPrazo.AvancaDataUtil, "2027-01-25T14:00:00-03:00", "2027-01-27T14:00:00-03:00")]
    public void Calcular_PreliminarDaFase_SegueAConvencao(ConvencaoDeContagemDoPrazo convencao, string inicioDaContagem, string fim)
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        UnidadePrazo unidade = convencao == ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial ? UnidadePrazo.Horas : UnidadePrazo.DiasUteis;
        ConfiguracaoPublicada configuracao = Configuracao([Fase([preliminar], preliminar.Id, unidade == UnidadePrazo.Horas ? 48m : 2m, unidade)], [], convencao);

        PeriodoDoPrazoDeRecurso periodo = Calcular(configuracao, preliminar.Id).Value!.Value;

        periodo.InicioDaAdmissao.Should().Be(PublicadoEm);
        periodo.InicioDaContagem.Should().Be(Instante(inicioDaContagem));
        periodo.FimExclusivo.Should().Be(Instante(fim));
    }

    [Fact(DisplayName = "Cada resultado preliminar da etapa abre o prazo do recurso que o aponta")]
    public void Calcular_EtapaComDoisPreliminares_UsaORecursoDeCadaUm()
    {
        ProdutoDaEtapa gabarito = ProdutoDaEtapa.Criar("GABARITO", PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaEtapa resultado = ProdutoDaEtapa.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        EtapaProcesso etapa = Etapa([gabarito, resultado], [Recurso(gabarito.Id, 1m), Recurso(resultado.Id, 3m)]);
        ConfiguracaoPublicada configuracao = Configuracao([], [etapa]);

        Calcular(configuracao, gabarito.Id).Value!.Value.FimExclusivo.Should().Be(Instante("2027-01-27T00:00:00-03:00"));
        Calcular(configuracao, resultado.Id).Value!.Value.FimExclusivo.Should().Be(Instante("2027-01-29T00:00:00-03:00"));
    }

    [Fact(DisplayName = "O item que nenhum recurso aponta não abre prazo, mesmo sem calendário na versão")]
    public void Calcular_ItemSemRecurso_NaoTemPrazo()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaFase definitivo = ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Definitivo);
        ConfiguracaoPublicada configuracao = Configuracao([Fase([preliminar, definitivo], preliminar.Id)], []);

        Result<PeriodoDoPrazoDeRecurso?> prazo = PrazoDoResultadoPreliminar.Calcular(configuracao, null, definitivo.Id, PublicadoEm, Fuso);

        prazo.IsSuccess.Should().BeTrue();
        prazo.Value.Should().BeNull();
    }

    [Fact(DisplayName = "O recurso é previsto só contra o item que a fase ou a etapa aponta")]
    public void Previsto_SoParaOItemApontadoPeloRecurso()
    {
        ProdutoDaFase daFase = ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaEtapa daEtapa = ProdutoDaEtapa.Criar("GABARITO", PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaEtapa semRecurso = ProdutoDaEtapa.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        ConfiguracaoPublicada configuracao = Configuracao(
            [Fase([daFase], daFase.Id)], [Etapa([daEtapa, semRecurso], [Recurso(daEtapa.Id, 3m)])]);

        PrazoDoResultadoPreliminar.Previsto(configuracao, daFase.Id)!.Valor.Should().Be(2m);
        PrazoDoResultadoPreliminar.Previsto(configuracao, daEtapa.Id)!.Valor.Should().Be(3m);
        PrazoDoResultadoPreliminar.Previsto(configuracao, semRecurso.Id).Should().BeNull();
    }

    [Fact(DisplayName = "O calendário da versão que não cobre o prazo inteiro recusa a publicação")]
    public void Calcular_SemCobertura_Recusa()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        ConfiguracaoPublicada configuracao = Configuracao([Fase([preliminar], preliminar.Id)], []);
        CoberturaDoCalendarioCongelada ateOSegundoDia = CoberturaDoCalendarioCongelada.Criar(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 26)).Value!;

        Codigo(configuracao, Calendario(ateOSegundoDia), preliminar.Id).Should().Be(ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura);
        Codigo(configuracao, Calendario(null), preliminar.Id).Should().Be(ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura);
    }

    [Fact(DisplayName = "A versão com recurso e sem calendário é erro de programação, e não recusa")]
    public void Calcular_RecursoSemCalendario_Lanca()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        ConfiguracaoPublicada configuracao = Configuracao([Fase([preliminar], preliminar.Id)], []);

        Action calcular = () => PrazoDoResultadoPreliminar.Calcular(configuracao, null, preliminar.Id, PublicadoEm, Fuso);

        calcular.Should().Throw<InvalidOperationException>().WithMessage("*sem o calendário*");
    }

    private static Result<PeriodoDoPrazoDeRecurso?> Calcular(ConfiguracaoPublicada configuracao, Guid itemId) =>
        PrazoDoResultadoPreliminar.Calcular(
            configuracao, Calendario(CoberturaDoCalendarioCongelada.Criar(new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)).Value!), itemId, PublicadoEm, Fuso);

    private static string Codigo(ConfiguracaoPublicada configuracao, CalendarioDiasUteisCongelado calendario, Guid itemId) =>
        PrazoDoResultadoPreliminar.Calcular(configuracao, calendario, itemId, PublicadoEm, Fuso).Error!.Code;

    private static CalendarioDiasUteisCongelado Calendario(CoberturaDoCalendarioCongelada? cobertura) =>
        CalendarioDiasUteisCongelado.Criar(Guid.CreateVersion7(), "1", cobertura, [DiaNaoUtilCongelado.Criar(new DateOnly(2027, 1, 1), "NACIONAL", null, null, null).Value!]).Value!;

    private static DateTimeOffset Instante(string texto) => DateTimeOffset.Parse(texto, System.Globalization.CultureInfo.InvariantCulture);

    private static FaseCronograma Fase(IReadOnlyList<ProdutoDaFase> produtos, Guid itemDoRecurso, decimal valor = 2m, UnidadePrazo unidade = UnidadePrazo.DiasUteis) =>
        ApoioFaseCronograma.Reidratar(produtos, RegraRecursoFase.Criar(ApoioFaseCronograma.RegraAncorada(), ParametrosDoRecursoDeTeste.Declarados(valor, unidade), itemDoRecurso).Value!);

    private static RecursoDaEtapa Recurso(Guid itemId, decimal dias) =>
        RecursoDaEtapa.Criar(ApoioFaseCronograma.RegraAncorada(), ParametrosDoRecursoDeTeste.Declarados(dias, UnidadePrazo.DiasUteis), itemId).Value!;

    private static EtapaProcesso Etapa(IReadOnlyList<ProdutoDaEtapa> produtos, IReadOnlyList<RecursoDaEtapa> recursos)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(
            Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!;
        EtapaProcesso etapa = EtapaProcesso.Criar(
            ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa(Nome: "Prova objetiva", Carater: CaraterEtapa.Classificatoria, TipoEtapa: tipo, Ordem: 1, FaseCodigo: null),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        etapa.DefinirProdutos(produtos).IsSuccess.Should().BeTrue();
        etapa.DefinirRecursos(recursos).IsSuccess.Should().BeTrue();

        return etapa;
    }

    private static ConfiguracaoPublicada Configuracao(
        FaseCronograma[] fases, EtapaProcesso[] etapas, ConvencaoDeContagemDoPrazo convencao = ConvencaoDeContagemDoPrazo.ExcluiDiaInicial) => new(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, ReferenciaRegra.De(convencao.Codigo(), "v1", new string('c', 64)), fases),
            new AvaliacaoDeclarada(etapas, [], Classificacao()),
            new VagasDeclaradas([], new(1, false), false, null, null, AtendimentoEspecializado.Criar([], [], []).Value!, null),
            new ExigenciasDeclaradas([], []),
            new ColetaDeclarada([], [], [], [], [], [], null),
            new DivulgacaoETaxaDeclaradas(null, null), null);

    private static ConfiguracaoClassificacao Classificacao() => ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
    {
        RegraCalculo = ReferenciaRegra.De(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), "v1", new string('b', 64)),
        RegraOrdemAlocacao = ReferenciaRegra.De(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), "v1", new string('d', 64)),
    }).Value!;
}
