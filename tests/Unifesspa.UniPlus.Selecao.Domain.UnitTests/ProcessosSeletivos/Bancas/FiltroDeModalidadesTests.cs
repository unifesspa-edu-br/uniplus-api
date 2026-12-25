namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class FiltroDeModalidadesTests
{
    private static readonly FiltroDeModalidades Conhecido = FiltroDeModalidades.De(true, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid())]);

    [Fact]
    public void Atende_DeclaracaoAusente_NaoAtende() => FiltroDeModalidades.Ausente.Atende("AC").Should().BeFalse();

    [Fact]
    public void MesmaCompetencia_DuasDeclaracoesAusentes_NaoComprovaIgualdade() =>
        FiltroDeModalidades.Ausente.MesmaCompetencia(FiltroDeModalidades.Ausente).Should().BeFalse();

    [Fact]
    public void MesmaCompetencia_OrdensDiferentes_ReconheceAsMesmasModalidades()
    {
        FiltroDeModalidades primeira = FiltroDeModalidades.De(true, [ModalidadeDaConvocacaoCopiada.Criar("LI_PPI", Guid.NewGuid()), ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid())]);
        FiltroDeModalidades segunda = FiltroDeModalidades.De(true, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid()), ModalidadeDaConvocacaoCopiada.Criar("LI_PPI", Guid.NewGuid())]);
        primeira.MesmaCompetencia(segunda).Should().BeTrue();
        primeira.Codigos.Should().Equal("LI_PPI", "AC");
    }

    [Fact]
    public void EmComumCom_DeclaracaoAusente_NaoComprovaSobreposicao()
    {
        FiltroDeModalidades.Ausente.EmComumCom(Conhecido).Should().BeEmpty();
        Conhecido.EmComumCom(FiltroDeModalidades.Ausente).Should().BeEmpty();
        FiltroDeModalidades.Ausente.EmComumCom(FiltroDeModalidades.Ausente).Should().BeEmpty();
    }
    [Theory]
    [InlineData(true, "AC", "", true)]
    [InlineData(true, "OUTRA", "", false)]
    [InlineData(true, "OUTRA", "AC", true)]
    [InlineData(true, "", "", false)]
    [InlineData(false, "", "", true)]
    public void AlcancaInscricao_ConformeModalidades_DeterminaAlcance(bool declarado, string primeira, string segunda, bool esperado)
    {
        ArgumentNullException.ThrowIfNull(primeira);
        ArgumentNullException.ThrowIfNull(segunda);
        FiltroDeModalidades filtro = declarado ? Conhecido : FiltroDeModalidades.Ausente;
        CodigosDeModalidadeDaInscricao modalidades = new(primeira.Length == 0 ? [] : [primeira], segunda.Length == 0 ? [] : [segunda]);
        filtro.AlcancaInscricao(modalidades).Should().Be(esperado);
    }

    [Theory(DisplayName = "A banca só atende todas as ofertadas quando declara cada uma delas e há alguma oferta")]
    [InlineData("AC,LI_PPI", "AC,LI_PPI", true)]
    [InlineData("AC", "AC,LI_PPI", false)]
    [InlineData(null, "AC", false)]
    [InlineData("AC", "", false)]
    public void AtendeTodas_ConformeDeclaracaoEOferta(string? declaradas, string oferecidas, bool esperado)
    {
        ArgumentNullException.ThrowIfNull(oferecidas);
        FiltroDeModalidades filtro = declaradas is null
            ? FiltroDeModalidades.Ausente
            : FiltroDeModalidades.De(true, declaradas.Split(',').Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.NewGuid())));

        filtro.AtendeTodas(oferecidas.Split(',', StringSplitOptions.RemoveEmptyEntries)).Should().Be(esperado);
    }

    [Fact]
    public void AlcancaInscricao_FiltroAusente_NaoConsultaModalidades() =>
        FiltroDeModalidades.Ausente.AlcancaInscricao(null!).Should().BeTrue();
}
