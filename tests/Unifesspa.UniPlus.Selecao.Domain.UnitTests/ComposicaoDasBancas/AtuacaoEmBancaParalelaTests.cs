namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Banca = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;
using Atuacao = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Atuacao;
using Contexto = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Contexto;

public sealed class AtuacaoEmBancaParalelaTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly PeriodoDaSubstituicao Periodo = PeriodoDaSubstituicao.Criar(Inicio.AddDays(2), Inicio.AddDays(6));
    private static readonly Guid Fase = Guid.NewGuid();
    private static readonly Banca Atual = new(Guid.NewGuid(), Fase, null, TipoDeBanca.AnaliseDocumental, FiltroDeModalidades.Ausente);
    private static readonly Banca Paralela = Atual with { BancaId = Guid.NewGuid() };

    private static bool EstaNoPeriodo(params Atuacao[] atuacoes) => AtuacaoEmBancaParalela.EstaNoPeriodo(new Contexto(Atual, atuacoes), Periodo);

    private static Atuacao Em(Banca banca, int inicio = 0, int? fim = null) =>
        new(banca, Inicio.AddDays(inicio), fim is null ? null : Inicio.AddDays(fim.Value));

    [Fact]
    public void EstaNoPeriodo_TitularVigenteEmBancaParalela_RecusaAPessoa() => EstaNoPeriodo(Em(Paralela)).Should().BeTrue();

    [Fact]
    public void EstaNoPeriodo_SubstituicaoEmBancaParalelaNoPeriodo_RecusaAPessoa() => EstaNoPeriodo(Em(Paralela, 3, 4)).Should().BeTrue();

    [Fact]
    public void EstaNoPeriodo_SemAtuacaoEmOutraBanca_Aceita() => EstaNoPeriodo().Should().BeFalse();

    [Fact]
    public void EstaNoPeriodo_BancaDeOutraCompetencia_Aceita() =>
        EstaNoPeriodo(Em(Paralela with { Filtro = new(true, ["AC"]) })).Should().BeFalse();

    [Fact]
    public void EstaNoPeriodo_BancaDeOutroTipo_Aceita() =>
        EstaNoPeriodo(Em(Paralela with { Tipo = TipoDeBanca.Heteroidentificacao })).Should().BeFalse();

    [Fact]
    public void EstaNoPeriodo_BancaDeOutraFase_Aceita() => EstaNoPeriodo(Em(Paralela with { FaseId = Guid.NewGuid() })).Should().BeFalse();

    [Fact]
    public void EstaNoPeriodo_BancaDeEtapaNaMesmaFase_Aceita() => EstaNoPeriodo(Em(Paralela with { EtapaId = Guid.NewGuid() })).Should().BeFalse();

    [Fact]
    public void EstaNoPeriodo_AtuacaoNaPropriaBanca_Aceita() => EstaNoPeriodo(Em(Atual)).Should().BeFalse();

    [Theory]
    [InlineData(0, 2)]
    [InlineData(6, 9)]
    public void EstaNoPeriodo_AtuacaoQueApenasToca_AceitaAPessoa(int inicio, int fim) => EstaNoPeriodo(Em(Paralela, inicio, fim)).Should().BeFalse();

    [Fact]
    public void EstaNoPeriodo_MesmasModalidadesDeclaradas_ConsideraParalela()
    {
        Banca atual = Atual with { Filtro = new(true, ["AC", "PPI"]) };
        Banca outra = atual with { BancaId = Guid.NewGuid(), Filtro = new(true, ["AC", "PPI"]) };
        AtuacaoEmBancaParalela.EstaNoPeriodo(new Contexto(atual, [Em(outra)]), Periodo).Should().BeTrue();
    }
}
