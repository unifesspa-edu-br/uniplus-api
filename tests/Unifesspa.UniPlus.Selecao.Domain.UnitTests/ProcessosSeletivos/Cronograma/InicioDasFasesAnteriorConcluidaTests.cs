namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma.VersoesPublicadasDeTeste;

/// <summary>
/// A fase só começa quando a fase anterior, na ordem do cronograma publicado, está concluída: a que não publica
/// definitivo conclui no fim do período, que ainda corre no instante exato do fim, inclusive prorrogado; a que não
/// começou não conclui. A sobreposição das datas publicadas dispensa a espera. O ato que chega antes da conclusão não
/// inicia a fase, e um ato posterior ainda pode iniciá-la; a data que chega com a anterior pendente não a inicia. O que
/// começou numa versão anterior continua tendo começado.
/// </summary>
public sealed class InicioDasFasesAnteriorConcluidaTests
{
    private static readonly TimeSpan UmMicrossegundo = TimeSpan.FromTicks(10);

    private static DateTimeOffset Dia(int dias) => Abertura.AddDays(dias);

    [Fact(DisplayName = "No instante exato do fim da anterior sem definitivo ela ainda corre, e um microssegundo depois está concluída")]
    public void AnteriorSemDefinitivo_FimInclusivo_SoConcluiDepoisDoFim()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(5));
        FaseDaVersaoPublicada seguinte = UmaFase();
        FasesDaVersaoPublicada versao = VersaoComFases([anterior, seguinte]);
        DateTimeOffset fim = Dia(5);

        InicioDasFases comAtoNoFim = Inicio([versao], SemDados with { Atos = [AtoDaFase(seguinte.TipoFaseOrigemId, fim)] });
        InicioDasFases comAtoDepoisDoFim = Inicio([versao], SemDados with { Atos = [AtoDaFase(seguinte.TipoFaseOrigemId, fim + UmMicrossegundo)] });

        comAtoNoFim.FasesIniciadas(fim).Should().Contain(anterior.TipoFaseOrigemId).And.NotContain(seguinte.TipoFaseOrigemId);
        comAtoNoFim.FasesProdutoras(fim).Should().NotContain(seguinte.TipoFaseOrigemId);
        comAtoDepoisDoFim.FasesIniciadas(fim + UmMicrossegundo).Should().Contain(seguinte.TipoFaseOrigemId);
        comAtoDepoisDoFim.FasesProdutoras(fim + UmMicrossegundo).Should().Contain(seguinte.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A prorrogação do fim da anterior sem definitivo adia a conclusão, e o ato feito durante o prazo prorrogado não inicia a seguinte")]
    public void AnteriorSemDefinitivo_Prorrogada_AdiaAConclusao()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(5));
        FaseDaVersaoPublicada seguinte = UmaFase();
        DadosDoInicioDasFases comAto = SemDados with { Atos = [AtoDaFase(seguinte.TipoFaseOrigemId, Dia(7))] };

        Inicio([VersaoComFases([anterior, seguinte])], comAto).FasesIniciadas(Dia(8)).Should().Contain(seguinte.TipoFaseOrigemId);

        InicioDasFases comProrrogacao = Inicio(AnteriorProrrogadaNoDia3(anterior, seguinte), comAto);
        comProrrogacao.FasesIniciadas(Dia(8)).Should().NotContain(seguinte.TipoFaseOrigemId);
        comProrrogacao.FasesIniciadas(Dia(10)).Should().NotContain(seguinte.TipoFaseOrigemId);
        comProrrogacao.FasesIniciadas(Dia(11)).Should().NotContain(seguinte.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A anterior que ficou impedida durante todo o período não conclui, e a seguinte continua esperando")]
    public void AnteriorImpedidaOPeriodoTodo_NuncaConclui_ASeguinteEspera()
    {
        FaseDaVersaoPublicada primeiraSemInicio = UmaFase();
        FaseDaVersaoPublicada impedida = UmaFaseComPeriodo(Dia(1), Dia(5));
        FaseDaVersaoPublicada seguinte = UmaFaseComPeriodo(Dia(6), Dia(9));
        InicioDasFases inicio = Inicio([VersaoComFases([primeiraSemInicio, impedida, seguinte])], SemDados);

        inicio.FasesIniciadas(Dia(3)).Should().BeEmpty();
        inicio.FasesIniciadas(Dia(7)).Should().BeEmpty();
        inicio.FasesIniciadas(Dia(20)).Should().BeEmpty();
        inicio.FasesProdutoras(Dia(20)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O ato feito antes de a anterior concluir fica fora, e o ato posterior, já com a anterior concluída, inicia a fase no instante dele")]
    public void AtoAntecipado_FicaFora_OAtoPosteriorInicia()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(5));
        FaseDaVersaoPublicada seguinte = UmaFase();
        DadosDoInicioDasFases dados = SemDados with { Atos = [AtoDaFase(seguinte.TipoFaseOrigemId, Dia(3)), AtoDaFase(seguinte.TipoFaseOrigemId, Dia(8))] };
        InicioDasFases inicio = Inicio([VersaoComFases([anterior, seguinte])], dados);

        inicio.FasesIniciadas(Dia(4)).Should().NotContain(seguinte.TipoFaseOrigemId);
        inicio.FasesIniciadas(Dia(7)).Should().NotContain(seguinte.TipoFaseOrigemId);
        inicio.FasesProdutoras(Dia(7)).Should().NotContain(seguinte.TipoFaseOrigemId);
        inicio.FasesIniciadas(Dia(8)).Should().Contain(seguinte.TipoFaseOrigemId);
        inicio.FasesProdutoras(Dia(8)).Should().Contain(seguinte.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A sobreposição das datas publicadas, sem marca, dispensa a espera: a seguinte começa na própria data com a anterior correndo")]
    public void PeriodosSobrepostos_DispensamAEsperaPelaAnterior()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(10));
        FaseDaVersaoPublicada sobreposta = UmaFaseComPeriodo(Dia(5), Dia(15));
        InicioDasFases inicio = Inicio([VersaoComFases([anterior, sobreposta])], SemDados);

        inicio.FasesIniciadas(Dia(4)).Should().Contain(anterior.TipoFaseOrigemId).And.NotContain(sobreposta.TipoFaseOrigemId);
        inicio.FasesIniciadas(Dia(6)).Should().Contain([anterior.TipoFaseOrigemId, sobreposta.TipoFaseOrigemId]);
        inicio.FasesProdutoras(Dia(6)).Should().Contain(sobreposta.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A primeira fase do cronograma não tem anterior e começa no primeiro fato, a data ou o ato")]
    public void PrimeiraFase_SemAnterior_ComecaNoPrimeiroFato()
    {
        FaseDaVersaoPublicada comData = UmaFaseComPeriodo(Dia(0), Dia(5));
        FaseDaVersaoPublicada semData = UmaFase();
        FaseDaVersaoPublicada seguinte = UmaFaseComPeriodo(Dia(20), Dia(25));

        Inicio([VersaoComFases([comData, seguinte])], SemDados).FasesIniciadas(Dia(0)).Should().Contain(comData.TipoFaseOrigemId);

        InicioDasFases comAto = Inicio([VersaoComFases([semData, seguinte])], SemDados with { Atos = [AtoDaFase(semData.TipoFaseOrigemId, Dia(2))] });
        comAto.FasesIniciadas(Dia(1)).Should().BeEmpty();
        comAto.FasesIniciadas(Dia(2)).Should().Contain(semData.TipoFaseOrigemId);
        comAto.FasesProdutoras(Dia(2)).Should().Contain(semData.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A retificação que prorroga a anterior preserva o início que a seguinte já tinha por versão anterior")]
    public void InicioValidoEmVersaoAnterior_ContinuaDepoisDaRetificacao()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(5));
        FaseDaVersaoPublicada seguinte = UmaFaseComPeriodo(Dia(6), Dia(9));
        FasesDaVersaoPublicada publicada = VersaoComFases([anterior, seguinte], substituidaEm: Dia(10));
        FasesDaVersaoPublicada retificada = VersaoComFases([ComPeriodo(anterior, 0, 20), ComPeriodo(seguinte, 21, 25)], vigenteAPartirDe: Dia(10));
        InicioDasFases inicio = Inicio([retificada, publicada], SemDados);

        inicio.FasesIniciadas(Dia(7)).Should().Contain([anterior.TipoFaseOrigemId, seguinte.TipoFaseOrigemId]);
        inicio.FasesIniciadas(Dia(12)).Should().Contain([anterior.TipoFaseOrigemId, seguinte.TipoFaseOrigemId]);
        inicio.FasesProdutoras(Dia(12)).Should().Contain([anterior.TipoFaseOrigemId, seguinte.TipoFaseOrigemId]);
    }

    [Fact(DisplayName = "A data que chega com a anterior pendente não inicia a fase, e por isso não aciona a recusa de trocar a unidade por fase iniciada")]
    public void DataComAnteriorPendente_NaoIniciaAFase_NaoRecusaATrocaDeUnidade()
    {
        FaseCronograma proposta = FaseDaRetificacaoDeTeste.Fase(2, "CLASSIFICACAO");
        FaseDaVersaoPublicada anteriorPendente = UmaFase();
        FaseDaVersaoPublicada seguinte = UmaFaseComPeriodo(Dia(1), Dia(10), proposta.TipoFaseOrigemId, UnidadesDeTeste.Cga.OrigemId);
        FasesDaVersaoPublicada pendente = VersaoComFases([anteriorPendente, seguinte]);

        FasesIniciadas comAnteriorPendente = Iniciadas(pendente, SemDados, Dia(5));
        FasesIniciadas comAnteriorConcluida = Iniciadas(
            VersaoComFases([UmaFaseComPeriodo(Dia(-5), Dia(0)), seguinte]), SemDados, Dia(5));

        comAnteriorPendente.Contem(seguinte.TipoFaseOrigemId).Should().BeFalse();
        comAnteriorPendente.UnidadeTrocada(proposta).Should().BeFalse();
        comAnteriorConcluida.UnidadeTrocada(proposta).Should().BeTrue();
    }

    [Fact(DisplayName = "A anterior com dois definitivos só conclui no último, e a data da seguinte que chegou antes espera até lá")]
    public void AnteriorComDoisDefinitivos_EsperaOUltimo()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(5)).ComDefinitivos("RESULTADO_A", "RESULTADO_B");
        FaseDaVersaoPublicada seguinte = UmaFaseComPeriodo(Dia(6), Dia(20));
        DadosDoInicioDasFases dados = SemDados with
        {
            Atos = [PublicacaoDoDefinitivo(anterior, "RESULTADO_A", Dia(8)), PublicacaoDoDefinitivo(anterior, "RESULTADO_B", Dia(10))],
        };
        InicioDasFases inicio = Inicio([VersaoComFases([anterior, seguinte])], dados);

        inicio.FasesIniciadas(Dia(7)).Should().NotContain(seguinte.TipoFaseOrigemId);
        inicio.FasesIniciadas(Dia(9)).Should().NotContain(seguinte.TipoFaseOrigemId);
        inicio.FasesIniciadas(Dia(10)).Should().Contain(seguinte.TipoFaseOrigemId);
        inicio.FasesProdutoras(Dia(10)).Should().Contain(seguinte.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A anterior com definitivo pendente não conclui pelo fim do período, e o definitivo publicado a conclui no instante dele")]
    public void AnteriorComDefinitivoPendente_NaoConcluiPeloFimDoPeriodo()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(5)).ComDefinitivos("RESULTADO");
        FaseDaVersaoPublicada seguinte = UmaFase();
        DadosDoInicioDasFases comAto = SemDados with { Atos = [AtoDaFase(seguinte.TipoFaseOrigemId, Dia(7))] };
        DadosDoInicioDasFases comDefinitivo = comAto with { Atos = [.. comAto.Atos, PublicacaoDoDefinitivo(anterior, "RESULTADO", Dia(6))] };

        Inicio([VersaoComFases([anterior, seguinte])], comAto).FasesIniciadas(Dia(9)).Should().NotContain(seguinte.TipoFaseOrigemId);
        Inicio([VersaoComFases([anterior, seguinte])], comDefinitivo).FasesIniciadas(Dia(9)).Should().Contain(seguinte.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A fase marcada para acontecer no mesmo momento da anterior não espera a conclusão dela")]
    public void FaseNoMesmoMomentoDaAnterior_NaoEsperaAConclusao()
    {
        FaseDaVersaoPublicada primeira = UmaFaseComPeriodo(Dia(0), Dia(10)).ComDefinitivos("RESULTADO");
        FaseDaVersaoPublicada junta = UmaFaseComPeriodo(Dia(11), Dia(20)).NoMesmoMomentoDaAnterior();
        FaseDaVersaoPublicada separada = junta with { Posicao = new PosicaoDaFaseNoCronograma(2, false) };

        InicioDasFases comMarca = Inicio([VersaoComFases([primeira, junta])], SemDados);
        InicioDasFases semMarca = Inicio([VersaoComFases([primeira, separada])], SemDados);

        comMarca.FasesIniciadas(Dia(12)).Should().Contain([primeira.TipoFaseOrigemId, junta.TipoFaseOrigemId]);
        semMarca.FasesIniciadas(Dia(12)).Should().Contain(primeira.TipoFaseOrigemId).And.NotContain(separada.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "Com duas fases no momento anterior, a seguinte espera as duas concluírem")]
    public void GrupoAnteriorComDuasFases_EsperaAsDuas()
    {
        FaseDaVersaoPublicada primeira = UmaFaseComPeriodo(Dia(0), Dia(5));
        FaseDaVersaoPublicada juntaComAPrimeira = UmaFaseComPeriodo(Dia(0), Dia(8)).NoMesmoMomentoDaAnterior();
        FaseDaVersaoPublicada seguinte = UmaFase();
        DadosDoInicioDasFases dados = SemDados with
        {
            Atos = [AtoDaFase(seguinte.TipoFaseOrigemId, Dia(7)), AtoDaFase(seguinte.TipoFaseOrigemId, Dia(9))],
        };
        InicioDasFases inicio = Inicio([VersaoComFases([primeira, juntaComAPrimeira, seguinte])], dados);

        inicio.FasesIniciadas(Dia(7)).Should().Contain([primeira.TipoFaseOrigemId, juntaComAPrimeira.TipoFaseOrigemId]).And.NotContain(seguinte.TipoFaseOrigemId);
        inicio.FasesIniciadas(Dia(9)).Should().Contain(seguinte.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "O período da seguinte que só encosta no fim da anterior não é sobreposição: ela espera o instante depois do fim")]
    public void PeriodoQueSoEncostaNoFimDaAnterior_NaoDispensaAEspera()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(10));
        FaseDaVersaoPublicada seguinte = UmaFaseComPeriodo(Dia(10), Dia(20));
        InicioDasFases inicio = Inicio([VersaoComFases([anterior, seguinte])], SemDados);

        inicio.FasesIniciadas(Dia(10)).Should().Contain(anterior.TipoFaseOrigemId).And.NotContain(seguinte.TipoFaseOrigemId);
        inicio.FasesIniciadas(Dia(10) + UmMicrossegundo).Should().Contain(seguinte.TipoFaseOrigemId);
        inicio.FasesProdutoras(Dia(10) + UmMicrossegundo).Should().Contain(seguinte.TipoFaseOrigemId);
    }

    [Fact]
    public void PodeIniciarPorRegistro_ConclusaoNoInstante_PermiteENoInstanteAnteriorRecusa()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(5)).ComDefinitivos("RESULTADO");
        FaseDaVersaoPublicada seguinte = UmaFase();
        InicioDasFases inicio = Inicio([VersaoComFases([anterior, seguinte])], SemDados with
        {
            Atos = [PublicacaoDoDefinitivo(anterior, "RESULTADO", Dia(6))],
        });

        inicio.PodeIniciarPorRegistro(seguinte.TipoFaseOrigemId, Dia(6) - UmMicrossegundo).IsFailure.Should().BeTrue();
        inicio.PodeIniciarPorRegistro(seguinte.TipoFaseOrigemId, Dia(6)).Value.Should().Be(Dia(6));
    }

    [Fact]
    public void PodeIniciarPorRegistro_AnteriorSemFimNemDefinitivo_Recusa()
    {
        FaseDaVersaoPublicada anterior = UmaFase();
        FaseDaVersaoPublicada seguinte = UmaFase();
        InicioDasFases inicio = Inicio([VersaoComFases([anterior, seguinte])], SemDados with
        {
            Atos = [AtoDaFase(anterior.TipoFaseOrigemId, Dia(0))],
        });

        inicio.PodeIniciarPorRegistro(seguinte.TipoFaseOrigemId, Dia(100)).IsFailure.Should().BeTrue();
        inicio.PodeIniciarPorRegistro(anterior.TipoFaseOrigemId, Dia(100)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void PodeIniciarPorRegistro_DuasAnterioresUmaPendente_Recusa()
    {
        FaseDaVersaoPublicada primeira = UmaFaseComPeriodo(Dia(0), Dia(5));
        FaseDaVersaoPublicada segunda = UmaFaseComPeriodo(Dia(0), Dia(10)).NoMesmoMomentoDaAnterior();
        FaseDaVersaoPublicada seguinte = UmaFase();
        InicioDasFases inicio = Inicio([VersaoComFases([primeira, segunda, seguinte])], SemDados);

        inicio.PodeIniciarPorRegistro(seguinte.TipoFaseOrigemId, Dia(7)).IsFailure.Should().BeTrue();
        inicio.PodeIniciarPorRegistro(seguinte.TipoFaseOrigemId, Dia(11)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void PodeIniciarPorRegistro_RetificacaoMudaExigencias_UsaVersaoDoInstante()
    {
        FaseDaVersaoPublicada anterior = UmaFase();
        FaseDaVersaoPublicada seguinte = UmaFase();
        FasesDaVersaoPublicada publicada = VersaoComFases([anterior, seguinte], substituidaEm: Dia(5));
        FasesDaVersaoPublicada retificada = VersaoComFases([anterior, seguinte.NoMesmoMomentoDaAnterior()], vigenteAPartirDe: Dia(5));
        InicioDasFases inicio = Inicio([retificada, publicada], SemDados);

        inicio.PodeIniciarPorRegistro(seguinte.TipoFaseOrigemId, Dia(4)).IsFailure.Should().BeTrue();
        inicio.PodeIniciarPorRegistro(seguinte.TipoFaseOrigemId, Dia(5)).IsSuccess.Should().BeTrue();
    }

    // O mesmo período da fase, com outros extremos, como a retificação o declara.
    private static FaseDaVersaoPublicada ComPeriodo(FaseDaVersaoPublicada fase, int inicio, int fim) =>
        fase with { Periodo = new JanelaDeTempo(Dia(inicio), Dia(fim)) };

    // A versão que, a partir do dia 3, prorroga a anterior até o dia 10, e a publicada que ela substitui.
    private static FasesDaVersaoPublicada[] AnteriorProrrogadaNoDia3(FaseDaVersaoPublicada anterior, FaseDaVersaoPublicada seguinte) =>
        [VersaoComFases([ComPeriodo(anterior, 0, 10), seguinte], vigenteAPartirDe: Dia(3)), VersaoComFases([anterior, seguinte], substituidaEm: Dia(3))];

    // As unidades publicadas das fases iniciadas, como a leitura do processo as entrega à retificação.
    private static FasesIniciadas Iniciadas(FasesDaVersaoPublicada versao, DadosDoInicioDasFases dados, DateTimeOffset agora)
    {
        HashSet<Guid> iniciadas = Inicio([versao], dados).FasesIniciadas(agora);

        return new FasesIniciadas(
            versao.Fases
                .Where(f => iniciadas.Contains(f.TipoFaseOrigemId))
                .Select(static f => KeyValuePair.Create(f.TipoFaseOrigemId, f.UnidadeResponsavelOrigemId)));
    }
}
