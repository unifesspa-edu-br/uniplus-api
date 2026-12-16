namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ApoioDoResultadoPorBanca;

public sealed class ConferenciaDoResultadoPorBancaTests
{
    private static IReadOnlyList<FieldError> Conferir(string? forma, string[] preliminar, string[] definitivo) =>
        ConferenciaDoResultadoPorBanca.Conferir(Configuracao([Fase("HABILITACAO", forma,
            ProdutoDaFase(PapelDaPublicacaoPrevista.Preliminar, preliminar), ProdutoDaFase(PapelDaPublicacaoPrevista.Definitivo, definitivo))], []));

    [Fact]
    public void Conferir_ResultadoPorBancaComPreliminarSemBancas_RecusaOPreliminar() =>
        ConferenciaDoResultadoPorBanca.Conferir(Configuracao([Fase("HABILITACAO", PorBanca, ProdutoDaFase(PapelDaPublicacaoPrevista.Preliminar))], [])).Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("fases[0].produtos[0].bancasQuePublicamChaves", AberturaDoRecursoErrorCodes.PreliminarPorBancaSemBancasQuePublicam));

    [Fact]
    public void Conferir_ResultadoPreliminarConsolidadoComPreliminarSemBancas_Aceita() =>
        Conferir("RESULTADO_PRELIMINAR_CONSOLIDADO", [], []).Should().BeEmpty();

    [Fact]
    public void Conferir_RecursoSemFormaDeAbertura_Aceita() => Conferir(null, [], []).Should().BeEmpty();

    [Fact]
    public void Conferir_DefinitivoComAsMesmasBancasEmOutraOrdem_Aceita() =>
        Conferir(PorBanca, Bancas, [Bancas[1], Bancas[0]]).Should().BeEmpty();

    [Fact]
    public void Conferir_DefinitivoSemBancas_Aceita() => Conferir(PorBanca, Bancas, []).Should().BeEmpty();

    [Theory]
    [InlineData("cga_documental")]
    [InlineData("cga_documental,cga_documental_suplementar,cga_outra")]
    [InlineData("cga_documental,cga_outra")]
    public void Conferir_DefinitivoComConjuntoDiferente_Recusa(string bancas)
    {
        ArgumentNullException.ThrowIfNull(bancas);
        Conferir(PorBanca, Bancas, bancas.Split(',')).Should().ContainSingle().Which.Error.Code
            .Should().Be(AberturaDoRecursoErrorCodes.DefinitivoComBancasDiferentesDoPreliminar);
    }

    [Theory]
    [InlineData("inexistente", "cga_documental")]
    [InlineData("cga_documental", "inexistente")]
    public void Conferir_ChaveInexistente_RecusaApenasAChave(string preliminar, string definitivo)
    {
        ProdutoDaFase produto = ProdutoDaFase(PapelDaPublicacaoPrevista.Preliminar, preliminar);
        FaseCronograma fase = new ModeloDeFase("HABILITACAO", 1)
        {
            Bancas = [BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("cga_documental").Value)],
            TiposDeDecisao = ["ANALISE_DOCUMENTAL"],
            Produtos = [produto, ProdutoDaFase(PapelDaPublicacaoPrevista.Definitivo, definitivo)],
            RegraRecurso = Regra(produto.Id, PorBanca),
        }.Criar();
        ConfiguracaoDeclarada configuracao = Configuracao([fase], []);
        BancaDaPublicacaoPrevista.Conferir(configuracao).Select(static e => e.Error.Code).Should().Equal(DocumentoDaConfiguracaoErrorCodes.ChaveInexistente);
        ConferenciaDoResultadoPorBanca.Conferir(configuracao).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_PreliminarSemBancas_NaoJulgaOsDefinitivos() =>
        Conferir(PorBanca, [], Bancas).Should().ContainSingle().Which.Error.Code.Should().Be(AberturaDoRecursoErrorCodes.PreliminarPorBancaSemBancasQuePublicam);

    [Fact]
    public void Conferir_DefinitivoDeOutroTipoDeAtoOuDeOutroLugar_NaoEComparado()
    {
        ProdutoDaEtapa preliminar = ProdutoDaEtapa(Ato, PapelDaPublicacaoPrevista.Preliminar, Bancas);
        ProdutoDaEtapa outro = ProdutoDaEtapa("RESULTADO_DE_OUTRA_MATERIA", PapelDaPublicacaoPrevista.Definitivo, "cga_outra");
        FaseCronograma fase = Fase("HABILITACAO", PorBanca, ProdutoDaFase(PapelDaPublicacaoPrevista.Preliminar, Bancas));
        ConferenciaDoResultadoPorBanca.Conferir(Configuracao([fase], [Etapa(preliminar, outro)])).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_EtapaComResultadoPorBanca_RecusaNaEtapa() =>
        ConferenciaDoResultadoPorBanca.Conferir(Configuracao([], [Etapa(ProdutoDaEtapa(Ato, PapelDaPublicacaoPrevista.Preliminar))]))
            .Select(static e => e.Field).Should().Equal("etapas[0].produtos[0].bancasQuePublicamChaves");

    [Fact]
    public void Conferir_EtapaComDoisRecursos_SoOQueUsaResultadoPorBancaEhJulgado()
    {
        ProdutoDaEtapa primeiro = ProdutoDaEtapa(Ato, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaEtapa segundo = ProdutoDaEtapa("OUTRO_RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        EtapaProcesso etapa = new ModeloDeEtapa("Habilitação")
        {
            Produtos = [primeiro, segundo],
            Recursos = [Recurso(primeiro.Id, PorBanca), Recurso(segundo.Id, "RESULTADO_PRELIMINAR_CONSOLIDADO")]
        }.Criar();
        string caminho = ProdutosPrevistosNoLugar.DaEtapa(etapa, 0, OrigemNoDocumento.Identidade).Single(p => p.Id == primeiro.Id).Caminho;
        ConferenciaDoResultadoPorBanca.Conferir(Configuracao([], [etapa])).Select(static e => e.Field)
            .Should().Equal($"{caminho}.bancasQuePublicamChaves");
    }

    [Fact]
    public void Conferir_ListaDeProdutosDaFaseRecusadaNaLeitura_SemJulgar()
    {
        ConfiguracaoDeclarada configuracao = Configuracao([Fase("HABILITACAO", PorBanca, ProdutoDaFase(PapelDaPublicacaoPrevista.Preliminar))], []);
        ParteRecusada parte = new("fases[0].produtos", null, 0, new FieldError("produtos", new DomainError("erro", "Erro")));
        OrigemNoDocumento origem = new(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal), [parte]);
        ConferenciaDoResultadoPorBanca.Conferir(configuracao.ComOrigemDoDocumento(origem)).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseEEtapaComDefeitos_AcumulaPreliminaresAntesDosDefinitivos()
    {
        FaseCronograma primeira = Fase("PRIMEIRA", PorBanca, ProdutoDaFase(PapelDaPublicacaoPrevista.Preliminar));
        FaseCronograma segunda = Fase("SEGUNDA", PorBanca, ProdutoDaFase(PapelDaPublicacaoPrevista.Preliminar, Bancas), ProdutoDaFase(PapelDaPublicacaoPrevista.Definitivo, "cga_outra"));
        EtapaProcesso etapa = Etapa(ProdutoDaEtapa(Ato, PapelDaPublicacaoPrevista.Preliminar));
        string caminho = ProdutosPrevistosNoLugar.DaFase(segunda, 1, OrigemNoDocumento.Identidade).Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo).Caminho;
        ConferenciaDoResultadoPorBanca.Conferir(Configuracao([primeira, segunda], [etapa])).Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("fases[0].produtos[0].bancasQuePublicamChaves", AberturaDoRecursoErrorCodes.PreliminarPorBancaSemBancasQuePublicam),
            ("etapas[0].produtos[0].bancasQuePublicamChaves", AberturaDoRecursoErrorCodes.PreliminarPorBancaSemBancasQuePublicam),
            ($"{caminho}.bancasQuePublicamChaves", AberturaDoRecursoErrorCodes.DefinitivoComBancasDiferentesDoPreliminar));
    }

    [Fact]
    public void Conjunto_IncluiAsRecusasDoResultadoPorBanca()
    {
        ConfiguracaoDeclarada configuracao = Configuracao([Fase("HABILITACAO", PorBanca, ProdutoDaFase(PapelDaPublicacaoPrevista.Preliminar))], []);
        FieldError recusa = ConfiguracaoAptaACongelar.CausasIndependentesDaLeitura(configuracao)
            .Single(e => e.Error.Code == AberturaDoRecursoErrorCodes.PreliminarPorBancaSemBancasQuePublicam);
        PonteiroNoDocumento.Converter(recusa.Field, configuracao.Origem).Should().Be("/cronograma/fases/0/publicacoesPrevistas/0/bancasQuePublicamChaves");
    }
}
