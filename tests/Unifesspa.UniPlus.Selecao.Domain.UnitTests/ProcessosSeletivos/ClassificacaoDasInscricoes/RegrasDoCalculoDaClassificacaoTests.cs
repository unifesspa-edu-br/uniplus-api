namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ProcessosDeTeste;

public sealed class RegrasDoCalculoDaClassificacaoTests
{
    private static readonly Linha[] Linhas = [new("AC", 1)];
    private static readonly EtapaProcesso ProvaObjetiva = Etapa("PROVA_OBJETIVA", doEnem: false);

    [Fact(DisplayName = "O processo do ENEM com Fator, corte, falta e desempate por área e idade tem cálculo para tudo")]
    public void SemCalculo_ProcessoDoEnem_NaoFaltaNada() =>
        RegrasDoCalculoDaClassificacao.SemCalculo(Avaliacao(Corte, Falta), VagasComFator(AcrescimoDeTeste.Com(1.15m))).Should().BeEmpty();

    [Theory(DisplayName = "A versão desconhecida de uma regra da nota não tem cálculo")]
    [InlineData("calculo")]
    [InlineData("arredondamento")]
    [InlineData("alocacao")]
    public void SemCalculo_VersaoDesconhecidaDaNota_DizQualRegra(string citada)
    {
        DeclaracaoDaClassificacao declaracao = citada switch
        {
            "calculo" => Declaracao with { RegraCalculo = Regra(Declaracao.RegraCalculo.Codigo, "v9") },
            "arredondamento" => Declaracao with { RegraArredondamento = Regra(Declaracao.RegraArredondamento!.Codigo, "v9") },
            _ => Declaracao with { RegraOrdemAlocacao = Regra(Declaracao.RegraOrdemAlocacao.Codigo, "v9") },
        };

        Do(Avaliacao(declaracao, [EtapaDoEnem])).Should().ContainSingle()
            .Which.Should().Match<RegraSemCalculo>(static regra => regra.Versao == "v9" && regra.Motivo == MotivoDaFaltaDeCalculo.RegraDesconhecida);
    }

    [Theory(DisplayName = "A nota final só tem cálculo na escala do ENEM")]
    [InlineData(null)]
    [InlineData(100)]
    public void SemCalculo_OutraEscala_NaoTemCalculo(int? escala) =>
        Motivos(Avaliacao(Declaracao with { EscalaNotaFinal = escala }, [EtapaDoEnem])).Should().Equal(MotivoDaFaltaDeCalculo.EscalaDaNotaFinal);

    [Fact(DisplayName = "A nota final só tem cálculo quando vem de uma única etapa, a do ENEM")]
    public void SemCalculo_EtapaDoEnemNaoEUnica_NaoTemCalculo()
    {
        Motivos(Avaliacao(Declaracao, [EtapaDoEnem, ProvaObjetiva])).Should().Equal(MotivoDaFaltaDeCalculo.NotaNaoVemSoDoEnem);
        Motivos(Avaliacao(Declaracao, [ProvaObjetiva])).Should().Equal(MotivoDaFaltaDeCalculo.NotaNaoVemSoDoEnem);
        Motivos(Avaliacao(Declaracao, [])).Should().Equal(MotivoDaFaltaDeCalculo.NotaNaoVemSoDoEnem);
    }

    [Fact(DisplayName = "O processo que não se baseia no ENEM não tem cálculo")]
    public void SemCalculo_NaoBaseadoNoEnem_NaoTemCalculo()
    {
        DeclaracaoDaClassificacao declaracao = Declaracao with { BaseadoEmEnem = false, ResolucaoPesoAreaEnem = null, QuadroPesoAreaEnem = [] };

        Motivos(Avaliacao(declaracao, [EtapaDoEnem])).Should().Equal(MotivoDaFaltaDeCalculo.NotaNaoVemSoDoEnem);
    }

    [Fact(DisplayName = "O acréscimo com teto ou de versão desconhecida não tem cálculo")]
    public void SemCalculo_AcrescimoSemFuncao_DizOMotivo()
    {
        Motivos(Avaliacao(), AcrescimoDeTeste.Com(1.15m, teto: 2m)).Should().Equal(MotivoDaFaltaDeCalculo.TetoDoAcrescimo);
        Motivos(Avaliacao(), AcrescimoDeTeste.Com(1.15m, versao: "v9")).Should().Equal(MotivoDaFaltaDeCalculo.RegraDesconhecida);
    }

    [Fact(DisplayName = "A eliminação por ausência na etapa nunca tem cálculo")]
    public void SemCalculo_AusenciaNaEtapa_NaoTemCalculo()
    {
        Motivos(Avaliacao(Eliminacao(new ParametrosEliminacaoPorAusenciaNaEtapa(ProvaObjetiva.Id)))).Should().Equal(MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel);
        Motivos(Avaliacao(Eliminacao(new ParametrosEliminacaoPorAusenciaNaEtapa(EtapaDoEnem.Id)))).Should().Equal(MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel);
    }

    [Fact(DisplayName = "A nota mínima só tem cálculo na etapa do ENEM e em processo sem Fator")]
    public void SemCalculo_NotaMinimaNaEtapa_SoNoEnemSemFator()
    {
        AvaliacaoDeclarada doEnem = Avaliacao(Eliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(EtapaDoEnem.Id, 500m)));

        Motivos(doEnem).Should().BeEmpty();
        Motivos(doEnem, AcrescimoDeTeste.Com(1.15m)).Should().Equal(MotivoDaFaltaDeCalculo.NotaDaEtapaComAcrescimo);
        Motivos(Avaliacao(Eliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(ProvaObjetiva.Id, 5m)))).Should().Equal(MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel);
    }

    [Fact(DisplayName = "O desempate pela nota da etapa só tem cálculo na etapa do ENEM e em processo sem Fator")]
    public void SemCalculo_DesempatePelaNotaDaEtapa_SoNoEnemSemFator()
    {
        AvaliacaoDeclarada doEnem = Avaliacao(Declaracao, [EtapaDoEnem], PelaNotaDa(EtapaDoEnem));

        Motivos(doEnem).Should().BeEmpty();
        Motivos(doEnem, AcrescimoDeTeste.Com(1.15m)).Should().Equal(MotivoDaFaltaDeCalculo.NotaDaEtapaComAcrescimo);
        Motivos(Avaliacao(Declaracao, [EtapaDoEnem], PelaNotaDa(ProvaObjetiva))).Should().Equal(MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel);
    }

    [Fact(DisplayName = "As versões desconhecidas da eliminação, do desempate e do preenchimento aparecem todas, nessa ordem")]
    public void SemCalculo_VariasRegras_AcumulaTodas()
    {
        AvaliacaoDeclarada avaliacao = Avaliacao(
            Declaracao with { RegrasEliminacao = [Eliminacao(new ParametrosEliminacaoPorZeroEmAreaDoEnem(), "v9")] }, [EtapaDoEnem],
            CandidatosDeTeste.Criterio(1, new ParametrosDesempateMaiorIdade(), "v9"));
        VagasDeclaradas vagas = OfertasDeTeste.VagasCom(Linhas, OfertasDeTeste.Preenchimento(
            Linhas, Regra(OfertasDeTeste.NaOrdemDeclarada.Codigo, "v9"), Regra(OfertasDeTeste.NaHora.Codigo, "v9")));

        IReadOnlyList<RegraSemCalculo> semCalculo = RegrasDoCalculoDaClassificacao.SemCalculo(avaliacao, vagas);

        semCalculo.Select(static regra => regra.Codigo).Should().Equal(
            RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem.Codigo(), RegraDeDesempate.MaiorIdade.Codigo(),
            OfertasDeTeste.NaOrdemDeclarada.Codigo, OfertasDeTeste.NaHora.Codigo);
        semCalculo.Should().OnlyContain(static regra => regra.Versao == "v9" && regra.Motivo == MotivoDaFaltaDeCalculo.RegraDesconhecida);
    }

    [Theory(DisplayName = "O cálculo preenche as vagas por todas as opções, menos pela versão 1 da ordem de alocação quando não há uma opção só")]
    [InlineData("v1", 1, true)]
    [InlineData("v1", 2, false)]
    [InlineData("v1", null, false)]
    [InlineData("v2", 1, true)]
    [InlineData("v2", 2, true)]
    public void PreencheTodasAsOpcoes_PelaVersaoDaOrdem(string versao, int? numero, bool esperado) =>
        RegrasDoCalculoDaClassificacao.PreencheTodasAsOpcoes(Regra(Declaracao.RegraOrdemAlocacao.Codigo, versao), new(numero, IndicaCursoDaListaDeEspera: false)).Should().Be(esperado);

    private static CriterioDesempate PelaNotaDa(EtapaProcesso etapa) => CandidatosDeTeste.Criterio(1, new ParametrosDesempateMaiorNotaEtapa(etapa.Id));

    private static IReadOnlyList<RegraSemCalculo> Do(AvaliacaoDeclarada avaliacao, ConfiguracaoDoFada? fator = null) =>
        RegrasDoCalculoDaClassificacao.SemCalculo(avaliacao, VagasComFator(fator));

    private static IEnumerable<MotivoDaFaltaDeCalculo> Motivos(AvaliacaoDeclarada avaliacao, ConfiguracaoDoFada? fator = null) =>
        Do(avaliacao, fator).Select(static regra => regra.Motivo);

    private static VagasDeclaradas VagasComFator(ConfiguracaoDoFada? fator) =>
        fator is null ? OfertasDeTeste.Vagas(Linhas) : ComFator(OfertasDeTeste.Vagas(Linhas), fator);
}
