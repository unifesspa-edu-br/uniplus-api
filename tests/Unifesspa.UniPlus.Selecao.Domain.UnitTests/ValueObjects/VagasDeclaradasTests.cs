namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class VagasDeclaradasTests
{
    private static readonly VagasDeclaradas Vagas = new ConfiguracaoComBancasDeTeste().ComModalidadesOfertadas("LI_PPI").Configuracao().Vagas;

    [Fact(DisplayName = "O nome da modalidade é o que a oferta do processo lhe dá")]
    public void NomeDaModalidade_Ofertada_TrazONomeDaOferta() =>
        Vagas.NomeDaModalidade("LI_PPI").Should().Be(ModalidadesNoCadastroDeTeste.NomeDe("LI_PPI"));

    [Fact(DisplayName = "A modalidade que nenhuma oferta tem é chamada pelo próprio código")]
    public void NomeDaModalidade_SemOferta_TrazOCodigo() => Vagas.NomeDaModalidade("LI_Q").Should().Be("LI_Q");
}
