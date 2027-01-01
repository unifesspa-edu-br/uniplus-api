namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Xunit;

/// <summary>
/// O registro das regras enviadas responde às consultas da conferência: o grupo que vale para a chave citada é o da primeira regra que a
/// cita, próprio ou herdado da regra que a contém; a reunião mantém as regras de todos os blocos, na ordem dos blocos.
/// </summary>
public sealed class RegrasDeComprovacaoEnviadasTests
{
    private static RegraDeComprovacaoEnviada Regra(string caminho, string? chave, string? declarado, string? repeticao) =>
        new(caminho, chave, declarado, repeticao);

    [Fact(DisplayName = "O grupo da primeira regra que cita a chave é o que vale, e a consulta encontra a chave citada")]
    public void GrupoDaChave_DuasRegrasCitamAChave_APrimeiraQueCita()
    {
        RegrasDeComprovacaoEnviadas registradas = new(
        [
            Regra("documentosExigidos.regrasDeComprovacao[0]", "rg", "GRUPO_A", "GRUPO_A"),
            Regra("documentosExigidos.regrasDeComprovacao[1]", "rg", "GRUPO_B", "GRUPO_B"),
        ]);

        registradas.GrupoDaChave("rg").Should().Be("GRUPO_A");
        registradas.AlgumaCita("rg").Should().BeTrue();
        registradas.AlgumaCita("foto").Should().BeFalse();
    }

    [Fact(DisplayName = "A regra sem grupo próprio vale pelo grupo herdado, e a que não tem nenhum devolve nulo sem declarar grupo")]
    public void GrupoDaChave_RegraComGrupoHerdado_UsaOGrupoHerdado()
    {
        RegrasDeComprovacaoEnviadas registradas = new(
        [
            Regra("documentosExigidos.regrasDeComprovacao[0].itens[0]", "rg", null, "GRUPO_HERDADO"),
            Regra("documentosExigidos.regrasDeComprovacao[1]", "foto", null, null),
        ]);

        registradas.GrupoDaChave("rg").Should().Be("GRUPO_HERDADO");
        registradas.GrupoDaChave("foto").Should().BeNull();
        registradas.QueDeclaramGrupo.Should().BeEmpty();
    }

    [Fact(DisplayName = "A reunião mantém as regras de todos os blocos, na ordem dos blocos")]
    public void Reunir_DoisBlocos_LevaAsRegrasDosDois()
    {
        RegrasDeComprovacaoEnviadas primeiro = new([Regra("documentosExigidos.regrasDeComprovacao[0]", "rg", "GRUPO_A", "GRUPO_A")]);
        RegrasDeComprovacaoEnviadas segundo = new([Regra("documentosExigidos.regrasDeComprovacao[1]", "foto", "GRUPO_B", "GRUPO_B")]);

        RegrasDeComprovacaoEnviadas reunidas = RegrasDeComprovacaoEnviadas.Reunir([primeiro, segundo]);

        reunidas.QueDeclaramGrupo.Select(static regra => regra.Caminho).Should().Equal(
            "documentosExigidos.regrasDeComprovacao[0]", "documentosExigidos.regrasDeComprovacao[1]");
        reunidas.GrupoDaChave("rg").Should().Be("GRUPO_A");
        reunidas.GrupoDaChave("foto").Should().Be("GRUPO_B");
    }
}
