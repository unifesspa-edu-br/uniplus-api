namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PeriodosDeTrabalhoNoCronogramaTests
{
    private const string Fora = CadastroDaBancaErrorCodes.PeriodoDeTrabalhoForaDoCronograma;

    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId);
    private static readonly DateTimeOffset Instante = new(2027, 1, 20, 9, 30, 0, TimeSpan.FromHours(-3));
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade", "Fernanda Drumond");

    [Theory(DisplayName = "A análise da etapa segue o período da etapa, e cada data que falta vem da fase")]
    [InlineData(2, 3, 1, 9, 2, 3)]
    [InlineData(null, 3, 1, 9, 1, 3)]
    [InlineData(2, null, 1, 9, 2, 9)]
    [InlineData(null, null, 1, 9, 1, 9)]
    [InlineData(null, null, 1, null, 1, null)]
    [InlineData(2, null, null, null, 2, null)]
    public void PeriodoDoCronograma_DaEtapa_HerdaDaFase(
        int? inicioDaEtapa, int? fimDaEtapa, int? inicioDaFase, int? fimDaFase, int? inicio, int? fim)
    {
        AnaliseComBancas daEtapa = Configuracao()
            .ComPeriodoDaFase(Dia(inicioDaFase), Dia(fimDaFase))
            .ComPeriodoDasEtapas(Dia(inicioDaEtapa), Dia(fimDaEtapa))
            .Analises().Single(static analise => analise.EtapaId is not null);

        daEtapa.PeriodoDoCronograma.Should().Be(new JanelaDeTempo(Dia(inicio), Dia(fim)));
    }

    [Theory(DisplayName = "O período de trabalho pode encostar nos extremos do cronograma, e não há limite no lado sem data")]
    [InlineData(1, 9, 0, 8 * 24, true)]
    [InlineData(1, 9, -1, 4, false)]
    [InlineData(1, 9, (8 * 24) - 1, (8 * 24) + 1, false)]
    [InlineData(1, null, 90 * 24, (90 * 24) + 4, true)]
    [InlineData(null, 9, -90 * 24, (-90 * 24) + 4, true)]
    [InlineData(null, null, -90 * 24, 90 * 24, true)]
    public void Cadastrar_NoCronograma_ConfereOsExtremos(int? inicio, int? fim, int horaInicial, int horaFinal, bool aceito)
    {
        Result<CadastroDaBanca> resultado = Cadastrar(Dados(Dia(inicio), Dia(fim), Periodo(horaInicial, horaFinal)));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            aceito ? [] : [("periodosDeTrabalho[0]", Fora)]);
    }

    [Theory(DisplayName = "A recusa mostra os limites que o cronograma impõe")]
    [InlineData(1, 9, "começar a partir de 25/01/2027 às 08h00 e terminar até 02/02/2027 às 08h00")]
    [InlineData(1, null, "começar a partir de 25/01/2027 às 08h00")]
    [InlineData(null, 9, "terminar até 02/02/2027 às 08h00")]
    public void Cadastrar_ForaDoCronograma_MostraOsLimites(int? inicio, int? fim, string exigido)
    {
        PeriodoDeTrabalhoInformado fora = inicio is null ? Periodo(30 * 24, (30 * 24) + 1) : Periodo(-48, -47);

        Cadastrar(Dados(Dia(inicio), Dia(fim), fora)).Error!.Message.Should().Be(
            $"Pelo cronograma, o período de trabalho deve {exigido}, no horário de {FusoInstitucional.Nome}.");
    }

    [Fact(DisplayName = "As recusas do horário, da chamada, do cronograma e da coincidência chegam juntas, cada uma na sua posição")]
    public void Cadastrar_VariosProblemas_DevolveTodos()
    {
        DadosDoCadastroDaBanca dados = Dados(Dia(1), Dia(9),
            Periodo(4, 4), new(null, Hora(-2), Hora(1)), Periodo(-30, -26), Periodo(-28, -24)) with
        { Nome = null };

        Cadastrar(dados).Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("nome", CadastroDaBancaErrorCodes.NomeObrigatorio),
            ("periodosDeTrabalho[0]", CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido),
            ("periodosDeTrabalho[1]", CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido),
            ("periodosDeTrabalho[1]", Fora),
            ("periodosDeTrabalho[2]", Fora),
            ("periodosDeTrabalho[3]", Fora),
            ("periodosDeTrabalho[3]", CadastroDaBancaErrorCodes.PeriodosDeTrabalhoSobrepostos));
    }

    [Theory(DisplayName = "O horário que a banca já tem fica depois de o cronograma encurtar, e só o novo ou alterado é recusado")]
    [InlineData(0, 4, 1, null)]
    [InlineData(0, 4, 2, null)]
    [InlineData(0, 5, 1, "periodosDeTrabalho[0]")]
    [InlineData(24, 28, 1, "periodosDeTrabalho[0]")]
    public void Alterar_PeriodoGravadoForaDoCronograma_NaoImpede(int horaInicial, int horaFinal, int chamada, string? recusado)
    {
        CadastroDaBanca cadastro = Cadastrar(Dados(Dia(1), Dia(9), Periodo(0, 4))).Value!;
        PeriodoDeTrabalhoInformado informado = Periodo(horaInicial, horaFinal) with { NumeroDaChamada = chamada };

        Result alterado = cadastro.Alterar(Dados(Dia(30), Dia(40), informado) with { Nome = "Banca B" }, Autora, Instante);

        alterado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            recusado is null ? [] : [(recusado, Fora)]);
        cadastro.Nome.Should().Be(recusado is null ? "Banca B" : "Banca A");
    }

    private static ConfiguracaoComBancasDeTeste Configuracao() => new ConfiguracaoComBancasDeTeste()
        .ComEtapa(1, TipoDeBanca.Heteroidentificacao, ["LI_PPI"], ["hetero"]);

    private static DateTimeOffset Hora(int horas) => new DateTimeOffset(2027, 1, 25, 8, 0, 0, TimeSpan.FromHours(-3)).AddHours(horas);

    // O dia 1 é o primeiro do cronograma dos testes.
    private static DateTimeOffset? Dia(int? dia) => dia is { } numero ? Hora((numero - 1) * 24) : null;

    private static PeriodoDeTrabalhoInformado Periodo(int horaInicial, int horaFinal) => new(1, Hora(horaInicial), Hora(horaFinal));

    private static DadosDoCadastroDaBanca Dados(DateTimeOffset? inicio, DateTimeOffset? fim, params PeriodoDeTrabalhoInformado[] periodos) =>
        new DadosDoCadastroDaBanca("Banca A", null, periodos).NaAnalise(
            Configuracao().ComPeriodoDaFase(inicio, fim).Analises().Single(), Fuso);

    private static Result<CadastroDaBanca> Cadastrar(DadosDoCadastroDaBanca dados) => CadastroDaBanca.Cadastrar(
        IdentidadeDaBanca.CadastrarAoLadoDe(IdentidadesDasBancasDeTeste.Declarada()), dados, Autora, Instante);
}
