namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Atuacao = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Atuacao;
using Banca = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;
using Contexto = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Contexto;

public sealed class AtuacaoEmBancaParalelaTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly PeriodoDaSubstituicao Periodo = PeriodoDaSubstituicao.Criar(Inicio.AddDays(2), Inicio.AddDays(6));
    private static readonly Guid Fase = Guid.NewGuid();
    private static readonly Banca Atual = new(Guid.NewGuid(), Fase, null, TipoDeBanca.AnaliseDocumental, new FiltroDeModalidades(true, ["PPI"]));
    private static readonly Banca Paralela = Atual with { BancaId = Guid.NewGuid() };

    private static bool EstaNoPeriodo(params Atuacao[] atuacoes) => AtuacaoEmBancaParalela.EstaNoPeriodo(new Contexto(Atual, atuacoes), Periodo);

    private static Atuacao Em(Banca banca, int inicio = 0, int? fim = null) =>
        new(banca, Inicio.AddDays(inicio), fim is null ? null : Inicio.AddDays(fim.Value));

    [Fact]
    public void EstaNoPeriodo_TitularVigenteEmBancaParalela_RecusaAPessoa() => EstaNoPeriodo(Em(Paralela)).Should().BeTrue();

    [Fact]
    public void EstaNoPeriodo_SubstituicaoEmBancaParalelaNoPeriodo_RecusaAPessoa() => EstaNoPeriodo(Em(Paralela, 3, 4)).Should().BeTrue();

    [Theory]
    [InlineData(3, 3, false)]
    [InlineData(3, 4, true)]
    public void EstaNoPeriodo_AtuacaoNoPeriodo_ConsideraSomenteNaoVazia(int inicio, int fim, bool esperada) =>
        EstaNoPeriodo(Em(Paralela, inicio, fim)).Should().Be(esperada);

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

    private static readonly PessoaDaBanca Pessoa = new("emissor", "conta-1");

    private static bool TitularEmOutra(PessoaDaBanca pessoa, params AtuacaoEmBancaParalela.AtuacaoDeTitular[] titulares) =>
        AtuacaoEmBancaParalela.TitularEmOutraParalela(new AtuacaoEmBancaParalela.ContextoDosTitulares(Atual, titulares), pessoa, Inicio.AddDays(2), Inicio.AddDays(6));

    private static AtuacaoEmBancaParalela.AtuacaoDeTitular Titular(PessoaDaBanca pessoa, Banca banca, int inicio = 0, int? fim = null) =>
        new(pessoa, Em(banca, inicio, fim));

    [Fact]
    public void BancasDaTitular_AtuacoesRepetidas_NaoRepeteNomes()
    {
        Banca outra = Paralela with { BancaId = Guid.NewGuid() };
        AtuacaoEmBancaParalela.ContextoDosTitulares contexto = new(Atual,
            [Titular(Pessoa, Paralela), Titular(Pessoa, Paralela), Titular(Pessoa, outra)])
        { Nomes = new Dictionary<Guid, string> { [Paralela.BancaId] = "Análise", [outra.BancaId] = "Análise" } };
        AtuacaoEmBancaParalela.BancasDaTitular(contexto, Pessoa, Inicio, null).Should().Equal("Análise");
    }

    [Theory]
    [InlineData(1, "na banca «Primeira», que faz a mesma análise.")]
    [InlineData(2, "nas bancas «Primeira» e «Segunda», que fazem a mesma análise.")]
    [InlineData(3, "nas bancas «Primeira», «Segunda» e «Terceira», que fazem a mesma análise.")]
    public void PessoaEmBancaParalela_QuantidadeDeBancas_DescreveOsNomes(int quantidade, string trecho)
    {
        string[] nomes = ["Primeira", "Segunda", "Terceira"];
        ComposicaoDaBancaErrors.PessoaEmBancaParalela(nomes.Take(quantidade).ToArray()).Message.Should().Contain(trecho);
    }

    [Fact]
    public void TitularEmOutraParalela_MesmaPessoaTitularNoPeriodo_Recusa() => TitularEmOutra(Pessoa, Titular(Pessoa, Paralela)).Should().BeTrue();

    [Fact]
    public void TitularEmOutraParalela_OutraPessoa_Aceita() => TitularEmOutra(Pessoa, Titular(new("emissor", "conta-2"), Paralela)).Should().BeFalse();

    [Fact]
    public void TitularEmOutraParalela_MesmaContaDeOutroEmissor_Aceita() => TitularEmOutra(Pessoa, Titular(new("outro", "conta-1"), Paralela)).Should().BeFalse();

    [Fact]
    public void TitularEmOutraParalela_BancaNaoParalela_Aceita() =>
        TitularEmOutra(Pessoa, Titular(Pessoa, Paralela with { Tipo = TipoDeBanca.Heteroidentificacao })).Should().BeFalse();

    [Fact]
    public void TitularEmOutraParalela_PropriaBanca_Aceita() => TitularEmOutra(Pessoa, Titular(Pessoa, Atual)).Should().BeFalse();

    [Theory]
    [InlineData(0, 2)]
    [InlineData(6, 9)]
    public void TitularEmOutraParalela_AtuacaoQueApenasToca_Aceita(int inicio, int fim) =>
        TitularEmOutra(Pessoa, Titular(Pessoa, Paralela, inicio, fim)).Should().BeFalse();

    [Fact]
    public void TitularEmOutraParalela_AtuacaoNoMeioDoPeriodo_Recusa() => TitularEmOutra(Pessoa, Titular(Pessoa, Paralela, 3, 4)).Should().BeTrue();

    [Theory]
    [InlineData(3, 3, false)]
    [InlineData(3, 4, true)]
    public void TitularEmOutraParalela_AtuacaoNoPeriodo_ConsideraSomenteNaoVazia(int inicio, int fim, bool esperada) =>
        TitularEmOutra(Pessoa, Titular(Pessoa, Paralela, inicio, fim)).Should().Be(esperada);

    [Fact]
    public void TitularEmOutraParalela_PeriodoSemFim_SobrepoeAtuacaoFutura() =>
        AtuacaoEmBancaParalela.TitularEmOutraParalela(new AtuacaoEmBancaParalela.ContextoDosTitulares(Atual, [Titular(Pessoa, Paralela, 30)]), Pessoa, Inicio, null)
            .Should().BeTrue();
}
