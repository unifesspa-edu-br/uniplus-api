namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using AtuacaoDeTitular = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.AtuacaoDeTitular;
using Banca = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

/// <summary>A mudança dos períodos de uma banca cuja pessoa também atua em outra da mesma análise, que trabalha das 14h às 18h.</summary>
public sealed class HorariosDosIntegrantesNoCadastroTests
{
    private const string Campo = "periodosDeTrabalho";

    private static readonly DateTimeOffset Dia = new(2027, 1, 29, 0, 0, 0, TimeSpan.Zero);
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade", "Fernanda Drumond");
    private static readonly PessoaDaBanca Pessoa = new("emissor", "conta-1");

    private readonly CadastroDaBanca _cadastro = CadastroDaBanca.AbrirParaDeclarada(IdentidadesDasBancasDeTeste.Declarada());
    private readonly Banca _outra;

    public HorariosDosIntegrantesNoCadastroTests()
    {
        _outra = new(Guid.NewGuid(), Guid.NewGuid(), null, TipoDeBanca.AnaliseDocumental, new FiltroDeModalidades(true, ["PPI"]));
        _cadastro.Alterar(new("Banca A", null, [Periodo(8, 12)]), Autora, Dia).IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "Os períodos novos são recusados quando coincidem com os da outra banca")]
    [InlineData(8, 14, false)]
    [InlineData(18, 20, false)]
    [InlineData(8, 15, true)]
    public void Alterar_PeriodosNovos_ConfereComAOutraBanca(int inicio, int fim, bool recusa) =>
        Recusas([Periodo(inicio, fim)], Integrantes()).Should().Equal(recusa ? [(Campo, CadastroDaBancaErrorCodes.IntegranteComHorarioCoincidente)] : []);

    [Fact(DisplayName = "Retirar todos os períodos é recusado enquanto a pessoa atua nas duas bancas")]
    public void Alterar_SemPeriodos_Recusa() =>
        Recusas([], Integrantes()).Should().Equal((Campo, CadastroDaBancaErrorCodes.IntegranteComHorarioCoincidente));

    [Fact(DisplayName = "A substituição com data futura também conta")]
    public void Alterar_AtuacaoFutura_Recusa()
    {
        IntegrantesDaBanca integrantes = Integrantes(inicioEmHoras: 34, fimEmHoras: 48, horarioDaOutra: new(Dia.AddHours(38), Dia.AddHours(42)));

        Recusas([Periodo(8, 12), Periodo(36, 39)], integrantes).Should().Equal((Campo, CadastroDaBancaErrorCodes.IntegranteComHorarioCoincidente));
        Recusas([Periodo(8, 12), Periodo(34, 38)], integrantes).Should().BeEmpty();
    }

    [Fact(DisplayName = "A recusa dos horários vem depois das outras e só olha os períodos sem recusa própria")]
    public void Alterar_VariosProblemas_AcumulaNaOrdem()
    {
        Recusas([Periodo(20, 19), Periodo(14, 16), Periodo(15, 17)], Integrantes(), nome: null).Should().Equal(
            ("nome", CadastroDaBancaErrorCodes.NomeObrigatorio),
            ($"{Campo}[0]", CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido),
            ($"{Campo}[2]", CadastroDaBancaErrorCodes.PeriodosDeTrabalhoSobrepostos),
            (Campo, CadastroDaBancaErrorCodes.IntegranteComHorarioCoincidente));
        Recusas([Periodo(16, 14)], Integrantes()).Should().Equal(($"{Campo}[0]", CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido));
    }

    [Fact(DisplayName = "Mudar só o nome não confere os horários, mesmo quando a outra banca não tem períodos")]
    public void Alterar_MesmosPeriodos_NaoConfere()
    {
        IntegrantesDaBanca integrantes = Integrantes();
        integrantes = integrantes with { NasOutras = integrantes.NasOutras with { Horarios = HorariosDeTrabalhoDasBancas.Dos([_cadastro]) } };

        Recusas([Periodo(8, 12)], integrantes, nome: "Banca B").Should().BeEmpty();
        Recusas([Periodo(8, 11)], integrantes, nome: "Banca B").Should().Equal((Campo, CadastroDaBancaErrorCodes.IntegranteComHorarioCoincidente));
    }

    [Fact(DisplayName = "A recusa não diz quem é a pessoa nem qual é a outra banca")]
    public void Alterar_Recusada_NaoIdentificaNinguem() =>
        CadastroDaBancaErrors.IntegranteComHorarioCoincidente().Message.Should().Be("Há pessoa que atua nesta banca e em outra da mesma análise. "
            + "As duas precisam ter períodos de trabalho, e eles não podem coincidir enquanto ela atuar em ambas.");

    private (string?, string)[] Recusas(PeriodoDeTrabalhoInformado[] periodos, IntegrantesDaBanca integrantes, string? nome = "Banca A") =>
        [.. _cadastro.Alterar(new(nome, null, periodos) { Integrantes = integrantes }, Autora, Dia).Errors.Select(static erro => (erro.Field, erro.Error.Code))];

    private IntegrantesDaBanca Integrantes(int inicioEmHoras = 0, int? fimEmHoras = null, PeriodoDeTrabalho? horarioDaOutra = null)
    {
        Banca atual = _outra with { BancaId = _cadastro.Id };
        AtuacaoDeTitular naBanca = new(Pessoa, new(atual, Dia.AddHours(inicioEmHoras), fimEmHoras is null ? null : Dia.AddHours(fimEmHoras.Value)));
        HorariosDeTrabalhoDasBancas horarios = HorariosDeTrabalhoDasBancas.Dos([_cadastro])
            .ComOsDaBanca(_outra.BancaId, [horarioDaOutra ?? new(Dia.AddHours(14), Dia.AddHours(18))]);
        return new([naBanca], new(atual, [new(Pessoa, new(_outra, Dia, null))]) { Horarios = horarios });
    }

    private static PeriodoDeTrabalhoInformado Periodo(int inicio, int fim) => new(1, Dia.AddHours(inicio), Dia.AddHours(fim));
}
