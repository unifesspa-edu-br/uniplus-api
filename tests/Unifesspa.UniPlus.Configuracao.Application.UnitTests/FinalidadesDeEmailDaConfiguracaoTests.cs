namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;

public sealed class FinalidadesDeEmailDaConfiguracaoTests
{
    [Fact]
    public void Finalidades_DefinicoesDosEmissores_ContemTodasSemBrancosOuRepeticoes()
    {
        IReadOnlyCollection<string> finalidades = new FinalidadesDeEmailDaConfiguracao().Finalidades;
        string[] esperadas =
        [
            AvisosDaProtecaoDoCatalogo.FinalidadeDaSolicitacao,
            AvisosDaProtecaoDoCatalogo.FinalidadeDaManifestacao,
            AvisosDaProtecaoDoCatalogo.FinalidadeDoAceite,
            AvisosDoConviteDeAssinante.FinalidadeDoConvite,
        ];

        finalidades.Should().BeEquivalentTo(esperadas);
        finalidades.Should().OnlyContain(finalidade => !string.IsNullOrWhiteSpace(finalidade));
        finalidades.Should().OnlyHaveUniqueItems();
    }
}
