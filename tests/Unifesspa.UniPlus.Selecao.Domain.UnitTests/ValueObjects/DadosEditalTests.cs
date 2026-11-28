namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>
/// O período de inscrição passou de <c>DateOnly</c> a instante (issue #1350), e com isso duas
/// regras que viviam nos validators de entrada migraram para cá: recusar o período invertido e
/// recusar o instante zerado.
/// </summary>
/// <remarks>
/// A migração não é organizacional. O value object é o ponto por onde passam os DOIS caminhos que
/// produzem um período — a publicação, que projeta da fase do cronograma, e a decodificação do
/// envelope, que reidrata uma versão publicada —, enquanto o validator só cobria o primeiro.
/// </remarks>
public sealed class DadosEditalTests
{
    [Fact(DisplayName = "Fim do período anterior ao início é recusado")]
    public void PeriodoInvertido_Recusado()
    {
        Result<DadosEdital> resultado = DadosEdital.Criar(
            "001/2026",
            InstanteEmBelem.Em(2026, 2, 1),
            InstanteEmBelem.Em(2026, 1, 2, 23, 59, 59),
            Guid.CreateVersion7());

        resultado.IsFailure.Should().BeTrue();
        Sequencia(resultado).Should().Equal(((string?)null, "DadosEdital.PeriodoInscricaoInvalido"));
        resultado.Error!.Code.Should().Be("DadosEdital.PeriodoInscricaoInvalido");
    }

    [Theory(DisplayName = "Instante zerado é recusado em qualquer um dos extremos")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void PeriodoZerado_Recusado(bool inicioZerado, bool fimZerado)
    {
        Result<DadosEdital> resultado = DadosEdital.Criar(
            "001/2026",
            inicioZerado ? default : InstanteEmBelem.Em(2026, 1, 1),
            fimZerado ? default : InstanteEmBelem.Em(2026, 1, 31, 23, 59, 59),
            Guid.CreateVersion7());

        resultado.IsFailure.Should().BeTrue();
        Sequencia(resultado).Should().Equal(((string?)null, "DadosEdital.PeriodoInscricaoObrigatorio"));
        resultado.Error!.Code.Should().Be("DadosEdital.PeriodoInscricaoObrigatorio");
    }

    [Fact(DisplayName = "O período é normalizado para UTC, qualquer que seja o offset informado")]
    public void Periodo_NormalizadoParaUtc()
    {
        Result<DadosEdital> resultado = DadosEdital.Criar(
            "001/2026",
            InstanteEmBelem.Em(2026, 1, 1),
            InstanteEmBelem.Em(2026, 1, 31, 23, 59, 59),
            Guid.CreateVersion7());

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.PeriodoInscricaoInicio.Offset.Should().Be(TimeSpan.Zero);
        resultado.Value.PeriodoInscricaoInicio.Should().Be(new DateTimeOffset(2026, 1, 1, 3, 0, 0, TimeSpan.Zero));
    }

    [Fact(DisplayName = "O dia de referência legal sai do fuso institucional, não de UTC")]
    public void DiaDeReferenciaLegal_UsaOFusoInstitucional()
    {
        // Meia-noite em Belém é 03:00 UTC do MESMO dia; mas um certame cuja inscrição abre às 22h
        // de Belém já é o dia seguinte em UTC. É esse o caso que separa as duas leituras.
        DateTimeOffset inicio = InstanteEmBelem.Em(2026, 3, 10, 22, 0, 0);

        // O mesmo instante, em UTC, cai em 11/03.
        inicio.UtcDateTime.Day.Should().Be(11);

        TimeZoneInfo belem = TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId);

        DadosEdital.DiaDeReferenciaLegal(inicio, belem).Should().Be(new DateOnly(2026, 3, 10));
    }

    [Fact(DisplayName = "Um fuso diferente muda o dia de referência legal na virada do dia")]
    public void DiaDeReferenciaLegal_FusoDiferente_MudaODiaNaVirada()
    {
        DateTimeOffset inicio = new(2026, 3, 11, 1, 0, 0, TimeSpan.Zero);
        TimeZoneInfo belem = TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId);

        DadosEdital.DiaDeReferenciaLegal(inicio, belem).Should().Be(new DateOnly(2026, 3, 10));
        DadosEdital.DiaDeReferenciaLegal(inicio, TimeZoneInfo.Utc).Should().Be(new DateOnly(2026, 3, 11));
    }

    [Theory(DisplayName = "O número do edital em branco é ausência de número")]
    [InlineData("")]
    [InlineData("   ")]
    public void DadosEdital_NumeroEmBranco_ViraNulo(string numero)
    {
        DadosEdital dados = DadosEdital.Criar(numero, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), Guid.CreateVersion7()).Value!;

        dados.Numero.Should().BeNull();
    }

    [Fact(DisplayName = "O mesmo documento duas vezes, ou como principal e como anexo, é recusado")]
    public void AnexoRepetido_Recusado()
    {
        Guid principal = Guid.CreateVersion7();
        AnexoDoEdital anexo = Anexo(Guid.CreateVersion7());

        Result<DadosEdital> repetido = Dados(principal, [anexo, anexo with { Id = Guid.CreateVersion7() }]);
        Result<DadosEdital> comoPrincipal = Dados(principal, [Anexo(principal)]);

        Sequencia(repetido).Should().Equal(((string?)null, AnexoDoEditalErrorCodes.Repetido));
        Sequencia(comoPrincipal).Should().Equal(((string?)null, AnexoDoEditalErrorCodes.Repetido));
        repetido.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.Repetido);
    }

    [Fact(DisplayName = "Mais anexos que o limite são recusados")]
    public void AnexosAcimaDoLimite_Recusados()
    {
        AnexoDoEdital[] anexos = [.. Enumerable.Range(0, AnexoDoEdital.QuantidadeMaxima + 1).Select(static _ => Anexo(Guid.CreateVersion7()))];

        Result<DadosEdital> resultado = Dados(Guid.CreateVersion7(), anexos);

        Sequencia(resultado).Should().Equal(((string?)null, AnexoDoEditalErrorCodes.QuantidadeExcedida));
        resultado.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.QuantidadeExcedida);
    }

    [Fact(DisplayName = "A repetição de anexos e o período inválido somam, nessa ordem, e o código principal é o da repetição")]
    public void AnexoRepetidoEPeriodoInvalido_SomamAsRecusas()
    {
        Guid principal = Guid.CreateVersion7();
        AnexoDoEdital anexo = Anexo(Guid.CreateVersion7());

        Result<DadosEdital> resultado = DadosEdital.Criar(
            "001/2026", InstanteEmBelem.Em(2026, 2, 1), InstanteEmBelem.Em(2026, 1, 2), principal, [anexo, anexo with { Id = Guid.CreateVersion7() }]);

        Sequencia(resultado).Should().Equal(
            ((string?)null, AnexoDoEditalErrorCodes.Repetido),
            ((string?)null, "DadosEdital.PeriodoInscricaoInvalido"));
        resultado.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.Repetido);
    }

    [Fact(DisplayName = "O período zerado e o anexo que repete o documento principal somam, repetição primeiro")]
    public void AnexoComoPrincipalEPeriodoZerado_SomamAsRecusas()
    {
        Guid principal = Guid.CreateVersion7();

        Result<DadosEdital> resultado = DadosEdital.Criar("001/2026", default, InstanteEmBelem.Em(2026, 1, 31), principal, [Anexo(principal)]);

        Sequencia(resultado).Should().Equal(
            ((string?)null, AnexoDoEditalErrorCodes.Repetido),
            ((string?)null, "DadosEdital.PeriodoInscricaoObrigatorio"));
    }

    [Fact(DisplayName = "As regras públicas do período e da repetição dão a mesma recusa que a criação")]
    public void RegrasPublicas_DaoARecusaDaCriacao()
    {
        Guid principal = Guid.CreateVersion7();

        DadosEdital.RecusaDoPeriodo(InstanteEmBelem.Em(2026, 2, 1), InstanteEmBelem.Em(2026, 1, 2))!.Code.Should().Be("DadosEdital.PeriodoInscricaoInvalido");
        DadosEdital.RecusaDoPeriodo(InstanteEmBelem.Em(2026, 1, 1), InstanteEmBelem.Em(2026, 1, 2)).Should().BeNull();
        AnexoDoEdital.RecusaDaRepeticao([Anexo(principal)], principal)!.Code.Should().Be(AnexoDoEditalErrorCodes.Repetido);
        AnexoDoEdital.RecusaDaRepeticao([Anexo(Guid.CreateVersion7())], principal).Should().BeNull();
    }

    private static IEnumerable<(string? Campo, string Codigo)> Sequencia(Result<DadosEdital> resultado) =>
        resultado.Errors.Select(static e => (e.Field, e.Error.Code));

    private static Result<DadosEdital> Dados(Guid principal, IReadOnlyList<AnexoDoEdital> anexos) =>
        DadosEdital.Criar("001/2026", InstanteEmBelem.Em(2026, 1, 1), InstanteEmBelem.Em(2026, 1, 31, 23, 59, 59), principal, anexos);

    private static AnexoDoEdital Anexo(Guid documentoId) =>
        new(Guid.CreateVersion7(), documentoId, "Quadro.pdf", FormatoDeDocumento.Pdf, 10, new string('a', 64));
}
