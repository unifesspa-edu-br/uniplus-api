namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;

public sealed class PapeisIncompativeisTests
{
    [Fact(DisplayName = "Cada perfil de governança é incompatível com os outros dois, em qualquer ordem")]
    public void PerfisDeGovernanca_Consultados_RetornamOsOutrosDois()
    {
        Guid[] perfis = [PerfisDeSistema.GestorDeAcessosId, PerfisDeSistema.RepresentanteDoControladorId, PerfisDeSistema.GestorDeProtecaoDeDadosId];
        foreach (Guid perfil in perfis)
        {
            IReadOnlyList<Guid> incompativeis = PapeisIncompativeis.PerfisIncompativeisCom(perfil);
            incompativeis.Should().BeEquivalentTo(perfis.Where(id => id != perfil));
            incompativeis.Should().NotContain(perfil);
        }
    }

    [Fact(DisplayName = "O perfil comum não tem papel incompatível")]
    public void PerfilComum_Consultado_RetornaListaVazia() =>
        PapeisIncompativeis.PerfisIncompativeisCom(Guid.CreateVersion7()).Should().BeEmpty();

    [Fact(DisplayName = "Os três perfis de sistema são de governança, e nenhum outro é")]
    public void PerfisDeGovernanca_SaoOsTresDeSistema()
    {
        new[] { PerfisDeSistema.GestorDeAcessosId, PerfisDeSistema.RepresentanteDoControladorId, PerfisDeSistema.GestorDeProtecaoDeDadosId }
            .Should().OnlyContain(static id => PerfisDeSistema.EhDeGovernanca(id));
        PerfisDeSistema.DeGovernanca.Should().BeEquivalentTo(
            new[] { PerfisDeSistema.GestorDeAcessosId, PerfisDeSistema.RepresentanteDoControladorId, PerfisDeSistema.GestorDeProtecaoDeDadosId });
        PerfisDeSistema.EhDeGovernanca(Guid.CreateVersion7()).Should().BeFalse();
    }
}
