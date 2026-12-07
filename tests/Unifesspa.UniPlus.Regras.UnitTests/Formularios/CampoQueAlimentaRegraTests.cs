namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

public sealed class CampoQueAlimentaRegraTests
{
    [Fact]
    public void Opcionais_DoisCamposQueAlimentamRegra_RetornaAmbosNaOrdem()
    {
        (string, TipoObrigatoriedade)[] itens = { ("RENDA_FAMILIAR", TipoObrigatoriedade.Nunca), ("QUANTIDADE_DE_MORADORES", TipoObrigatoriedade.Nunca) };
        HashSet<string> dados = ["RENDA_FAMILIAR", "QUANTIDADE_DE_MORADORES"];

        IReadOnlyList<DomainError> recusas = CampoQueAlimentaRegra.Opcionais(itens, dados);

        recusas.Select(static recusa => recusa.Message).Should().SatisfyRespectively(
            mensagem => mensagem.Should().Contain("RENDA_FAMILIAR"),
            mensagem => mensagem.Should().Contain("QUANTIDADE_DE_MORADORES"));
    }

    [Fact]
    public void GruposOpcionais_DoisGruposComCamposOpcionais_RetornaCamposEGruposNaOrdem()
    {
        (string, TipoObrigatoriedade, IEnumerable<(string, TipoObrigatoriedade)>)[] grupos =
        {
            ("FAMILIA", TipoObrigatoriedade.Nunca, (IEnumerable<(string, TipoObrigatoriedade)>)new[] { ("RENDA", TipoObrigatoriedade.Nunca), ("MORADORES", TipoObrigatoriedade.Nunca) }),
            ("DOMICILIO", TipoObrigatoriedade.Nunca, (IEnumerable<(string, TipoObrigatoriedade)>)new[] { ("DESPESA", TipoObrigatoriedade.Nunca) }),
        };
        HashSet<string> dados = ["RENDA", "MORADORES", "DESPESA"];

        IReadOnlyList<DomainError> recusas = CampoQueAlimentaRegra.GruposOpcionais(grupos, dados);

        recusas.Select(static recusa => recusa.Message).Should().SatisfyRespectively(
            mensagem => mensagem.Should().Contain("campo 'RENDA'"), mensagem => mensagem.Should().Contain("campo 'MORADORES'"),
            mensagem => mensagem.Should().Contain("grupo 'FAMILIA'"), mensagem => mensagem.Should().Contain("campo 'DESPESA'"),
            mensagem => mensagem.Should().Contain("grupo 'DOMICILIO'"));
    }
}
