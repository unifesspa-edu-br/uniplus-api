namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

public sealed class EscolhaAutomaticaDaBancaDoRecursoTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();
    private static readonly IReadOnlyDictionary<Guid, int> Cargas = new Dictionary<Guid, int> { [A] = 3, [B] = 2, [C] = 1 };

    [Fact]
    public void Escolher_Dedicadas_EscolheMenorCargaApta() =>
        Escolher([Apta(A), Apta(B), new(C, false, true, true)], dedicada: true).BancaId.Should().Be(B);

    [Fact]
    public void Escolher_DedicadasComMesmaCarga_EscolhePrimeira() =>
        Escolher([Apta(B), Apta(A)], dedicada: true, cargas: new Dictionary<Guid, int>()).BancaId.Should().Be(B);

    [Fact]
    public void Escolher_PropriaDeclarada_EscolheAvaliadoraSemUsarCargaOuOrdem() =>
        Escolher([Apta(B), Apta(A)], declaracao: BancaQueJulgaORecurso.PropriaBanca, avaliadora: A).BancaId.Should().Be(A);

    [Fact]
    public void Escolher_PropriaDeclaradaImpedida_NaoPassaParaOutra() =>
        Escolher([new(A, false, true, true), Apta(B)], declaracao: BancaQueJulgaORecurso.PropriaBanca, avaliadora: A)
            .Situacao.Should().Be(SituacaoDaEscolhaDaBanca.SemBancaApta);

    [Fact]
    public void Escolher_OutraDeclarada_EscolheMenorCargaEntreOutras() =>
        Escolher([Apta(A), Apta(B), Apta(C)], declaracao: BancaQueJulgaORecurso.OutraBancaDaAnalise, avaliadora: C).BancaId.Should().Be(B);

    [Fact]
    public void Escolher_OutraDeclaradaComAvaliadoraImpedida_EscolheOutra() =>
        Escolher([new(A, false, true, true), Apta(B)], declaracao: BancaQueJulgaORecurso.OutraBancaDaAnalise, avaliadora: A).BancaId.Should().Be(B);

    [Fact]
    public void Escolher_OutraDeclaradaSemOutra_NaoEscolheAvaliadora() =>
        Escolher([Apta(A)], declaracao: BancaQueJulgaORecurso.OutraBancaDaAnalise, avaliadora: A)
            .Situacao.Should().Be(SituacaoDaEscolhaDaBanca.SemBancaApta);

    [Fact]
    public void Escolher_OutrasComMesmaCarga_EscolhePrimeira() =>
        Escolher([Apta(A), Apta(C), Apta(B)], declaracao: BancaQueJulgaORecurso.OutraBancaDaAnalise,
            avaliadora: A, cargas: new Dictionary<Guid, int>()).BancaId.Should().Be(C);

    [Fact]
    public void Escolher_SemDeclaracao_EscolhePrimeiraOutraAptaSemUsarCarga() =>
        Escolher([Apta(A), Apta(B), Apta(C)], avaliadora: A).BancaId.Should().Be(B);

    [Fact]
    public void Escolher_SemDeclaracaoComUmaBanca_EscolheAvaliadora() =>
        Escolher([Apta(A)], avaliadora: A).BancaId.Should().Be(A);

    [Fact]
    public void Escolher_SemDeclaracaoComUmaBancaDiferenteDaAvaliadora_EscolheOutra() =>
        Escolher([Apta(B)], avaliadora: A).BancaId.Should().Be(B);

    [Fact]
    public void Escolher_SemDeclaracaoComOutrasNaoAptas_NaoEscolheAvaliadora() =>
        Escolher([Apta(A), new(B, true, true, false), new(C, false, false, false)], avaliadora: A)
            .Situacao.Should().Be(SituacaoDaEscolhaDaBanca.SemBancaApta);

    [Fact]
    public void Escolher_SemParecerComUmaBanca_EscolheUnica() =>
        Escolher([Apta(A)]).BancaId.Should().Be(A);

    [Fact]
    public void Escolher_SemParecerComOutraDeclaradaEUmaBanca_NaoEscolhe() =>
        Escolher([Apta(A)], declaracao: BancaQueJulgaORecurso.OutraBancaDaAnalise).Situacao.Should().Be(SituacaoDaEscolhaDaBanca.SemBancaApta);

    [Fact]
    public void Escolher_SemParecerComVariasBancas_DeixaDestinoNaoDefinido() =>
        Escolher([Apta(A), Apta(B)]).Situacao.Should().Be(SituacaoDaEscolhaDaBanca.DestinoNaoDefinido);

    [Fact]
    public void Escolher_SemBancaApta_InformaAusenciaDeBanca() =>
        Escolher([new(A, true, true, false), new(B, false, false, false)]).Situacao.Should().Be(SituacaoDaEscolhaDaBanca.SemBancaApta);

    private static BancaParaRecurso Apta(Guid id) => new(id, false, true, false);

    [Fact(DisplayName = "A ordem começa depois da banca que avaliou")]
    public void Escolher_ComParecer_PercorreAOrdemCircular()
    {
        BancaParaRecurso[] bancas = [Apta(A), Apta(B), Apta(C)];
        Escolher(bancas, avaliadora: A).BancaId.Should().Be(B);
        Escolher(bancas, avaliadora: B).BancaId.Should().Be(C);
        Escolher(bancas, avaliadora: C).BancaId.Should().Be(A);
        Escolher(bancas, avaliadora: Guid.NewGuid()).BancaId.Should().Be(A);
    }

    [Fact(DisplayName = "A escolha passa pela sucessora que não está apta")]
    public void Escolher_SucessoraNaoApta_EscolheSeguinte() =>
        Escolher([Apta(A), new(B, true, true, false), Apta(C)], avaliadora: A).BancaId.Should().Be(C);

    private static ResultadoDaEscolhaDaBanca Escolher(
        IReadOnlyList<BancaParaRecurso> bancas, bool dedicada = false, BancaQueJulgaORecurso? declaracao = null,
        Guid? avaliadora = null, IReadOnlyDictionary<Guid, int>? cargas = null) =>
        EscolhaAutomaticaDaBancaDoRecurso.Escolher(bancas, dedicada, declaracao, avaliadora, cargas ?? Cargas);
}
