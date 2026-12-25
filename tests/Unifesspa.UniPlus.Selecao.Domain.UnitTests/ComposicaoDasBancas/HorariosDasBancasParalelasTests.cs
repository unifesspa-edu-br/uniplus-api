namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Atuacao = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Atuacao;
using Banca = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;
using Contexto = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Contexto;
using ContextoDosTitulares = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.ContextoDosTitulares;

/// <summary>A mesma pessoa em bancas da mesma análise: aceita quando os horários de trabalho não coincidem enquanto ela atua nas duas.</summary>
public sealed class HorariosDasBancasParalelasTests
{
    private static readonly DateTimeOffset Dia = new(2027, 1, 29, 0, 0, 0, TimeSpan.Zero);
    private static readonly PessoaDaBanca Pessoa = new("emissor", "conta-1");
    private static readonly Banca Atual = new(Guid.NewGuid(), Guid.NewGuid(), null, TipoDeBanca.AnaliseDocumental, new FiltroDeModalidades(true, ["PPI"]));
    private static readonly Banca Outra = Atual with { BancaId = Guid.NewGuid() };

    /// <summary>A banca trabalha das 8h às 12h, e a pessoa atua nas duas bancas o dia todo.</summary>
    [Theory(DisplayName = "Horários que coincidem em algum instante são recusados, e os que só encostam, aceitos")]
    [InlineData(12, 16, false)]
    [InlineData(4, 8, false)]
    [InlineData(11, 13, true)]
    [InlineData(9, 10, true)]
    [InlineData(8, 12, true)]
    public void TitularNasDuas_ConfereOsHorarios(int inicio, int fim, bool recusa) =>
        TitularNasDuas(Horarios([Horas(8, 12)], [Horas(inicio, fim)]), 0, 24).Should().Be(recusa);

    [Theory(DisplayName = "Sem períodos em uma das bancas, a pessoa não atua nas duas")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void TitularNasDuas_BancaSemPeriodos_Recusa(bool daAtual, bool daOutra) =>
        TitularNasDuas(Horarios(daAtual ? [Horas(8, 12)] : [], daOutra ? [Horas(14, 18)] : []), 0, 24).Should().BeTrue();

    [Theory(DisplayName = "Só conta a coincidência no tempo em que a pessoa atua nas duas bancas")]
    [InlineData(0, 8, false)]
    [InlineData(12, 24, false)]
    [InlineData(0, 9, true)]
    public void TitularNasDuas_HorariosCoincidemForaDaAtuacao_Aceita(int inicio, int fim, bool recusa) =>
        TitularNasDuas(Horarios([Horas(8, 12)], [Horas(8, 12)]), inicio, fim).Should().Be(recusa);

    [Fact(DisplayName = "Com vários períodos, basta um par que coincida")]
    public void TitularNasDuas_UmParCoincide_Recusa()
    {
        TitularNasDuas(Horarios([Horas(8, 12), Horas(14, 18)], [Horas(12, 14), Horas(18, 20)]), 0, null).Should().BeFalse();
        TitularNasDuas(Horarios([Horas(8, 12), Horas(14, 18)], [Horas(12, 14), Horas(17, 20)]), 0, null).Should().BeTrue();
    }

    [Theory(DisplayName = "A substituição futura também confere os horários dentro do período dela")]
    [InlineData(48, 60, false)]
    [InlineData(48, 72, true)]
    public void Substituicao_HorariosNoPeriodoDela(int inicio, int fim, bool recusa)
    {
        Contexto contexto = new(Atual, [new(Outra, Dia, null)]) { Horarios = Horarios([Horas(8, 12), Horas(62, 66)], [Horas(12, 16), Horas(64, 68)]) };

        AtuacaoEmBancaParalela.EstaNoPeriodo(contexto, PeriodoDaSubstituicao.Criar(Dia.AddHours(inicio), Dia.AddHours(fim))).Should().Be(recusa);
    }

    [Fact(DisplayName = "A banca cadastrada pela unidade é paralela à do edital ao lado da qual foi criada, mesmo sem modalidades declaradas")]
    public void EhParalela_SemModalidades_SoComAMesmaChave()
    {
        Banca doEdital = Atual with { Filtro = FiltroDeModalidades.Ausente, Chave = Chave("documental") };
        Banca cadastrada = doEdital with { BancaId = Guid.NewGuid() };
        Banca outraDoEdital = cadastrada with { Chave = Chave("documental_2") };

        AtuacaoEmBancaParalela.EhParalela(doEdital, cadastrada).Should().BeTrue();
        AtuacaoEmBancaParalela.EhParalela(doEdital, outraDoEdital).Should().BeFalse();
    }

    [Fact(DisplayName = "Bancas de categorias de documento diferentes não fazem a mesma análise")]
    public void EhParalela_OutrasCategorias_Nao()
    {
        Banca renda = Atual with { Categorias = ["RENDA"] };

        AtuacaoEmBancaParalela.EhParalela(renda, Outra with { Categorias = ["RENDA"] }).Should().BeTrue();
        AtuacaoEmBancaParalela.EhParalela(renda, Outra with { Categorias = ["ESCOLARIDADE"] }).Should().BeFalse();
    }

    private static bool TitularNasDuas(HorariosDeTrabalhoDasBancas horarios, int inicio, int? fim) => AtuacaoEmBancaParalela.TitularEmOutraParalela(
        new ContextoDosTitulares(Atual, [new(Pessoa, new Atuacao(Outra, Dia, null))]) { Horarios = horarios },
        Pessoa, Dia.AddHours(inicio), fim is null ? null : Dia.AddHours(fim.Value));

    private static HorariosDeTrabalhoDasBancas Horarios(PeriodoDeTrabalho[] daAtual, PeriodoDeTrabalho[] daOutra) =>
        HorariosDeTrabalhoDasBancas.NaoInformados.ComOsDaBanca(Atual.BancaId, daAtual).ComOsDaBanca(Outra.BancaId, daOutra);

    private static PeriodoDeTrabalho Horas(int inicio, int fim) => new(Dia.AddHours(inicio), Dia.AddHours(fim));

    private static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value!;
}
