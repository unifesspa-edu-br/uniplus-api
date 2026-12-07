namespace Unifesspa.UniPlus.ArchTests.SolutionRules;

using ArchUnitNET.Domain;
using ArchUnitNET.xUnit;

using Unifesspa.UniPlus.ArchTests.TestSupport;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class AcervoPublicoCaminhoUnicoDeEscritaTests
{
    [Fact(DisplayName = "O serviço do acervo acessa o bucket definitivo dos arquivos verificados")]
    public void AcervoPublicoService_AcessaBucketDefinitivo_DosArquivosVerificados()
    {
        Types().That().HaveFullName("Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices.AcervoPublicoService")
            .Should().CallAny(MethodMembers().That().AreDeclaredIn(typeof(ArquivosVerificadosOptions))
                .And().HaveNameStartingWith("get_BucketDefinitivo("))
            .Check(ArquiteturaDasTravas.Produto);
    }

    [Fact(DisplayName = "O serviço do acervo não acessa o bucket de envio dos arquivos verificados")]
    public void AcervoPublicoService_NaoAcessaBucketDeEnvio_DosArquivosVerificados()
    {
        Types().That().HaveFullName("Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices.AcervoPublicoService")
            .Should().NotCallAny(MethodMembers().That().AreDeclaredIn(typeof(ArquivosVerificadosOptions))
                .And().HaveNameStartingWith("get_BucketDeEnvio("))
            .Check(ArquiteturaDasTravas.Produto);
    }

    [Fact(DisplayName = "Só os serviços autorizados copiam para o bucket público")]
    public void SomenteServicosAutorizadosUsamACopiaPublica()
    {
        MethodMember[] copia = [.. MethodMembers().That().AreDeclaredIn(typeof(IStorageService))
            .And().HaveNameStartingWith("CopiarComoObjetoPublicoAsync(").GetObjects(ArquiteturaDasTravas.Produto)];
        const string servico = "Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices.AcervoPublicoService";
        const string modelos = "Unifesspa.UniPlus.Configuracao.Infrastructure.ExternalServices.AcervoDosModelosService";

        Types().That().HaveFullName(servico).Should().CallAny(copia).Check(ArquiteturaDasTravas.Produto);
        Types().That().HaveFullName(modelos).Should().CallAny(copia).Check(ArquiteturaDasTravas.Produto);

        ConferirDemaisTipos(copia, servico, modelos);
    }

    private static void ConferirDemaisTipos(MethodMember[] copia, string servico, string modelos)
    {
        Types().That().HaveFullNameStartingWith("Unifesspa.UniPlus.")
            .And().DoNotHaveFullName(servico)
            .And().DoNotHaveFullNameStartingWith(servico + "+")
            .And().DoNotHaveFullName(modelos)
            .And().DoNotHaveFullNameStartingWith(modelos + "+")
            .Should().NotCallAny(copia)
            .Check(ArquiteturaDasTravas.Produto);
    }
}
